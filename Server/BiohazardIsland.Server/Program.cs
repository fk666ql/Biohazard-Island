using System.Net;
using System.Text;
using BiohazardIsland.Server;

// 服务入口：限制请求体和请求头处理时间，避免异常客户端长时间占用连接。
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 64 * 1024;
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
});
builder.Logging.AddConsole();

var dataSetting = builder.Configuration["Server:DataFile"] ?? "../Data/server-state.json";
var dataBase = File.Exists(Path.Combine(builder.Environment.ContentRootPath, "BiohazardIsland.Server.csproj"))
    ? builder.Environment.ContentRootPath
    : AppContext.BaseDirectory;
var dataFile = Path.IsPathRooted(dataSetting)
    ? dataSetting
    : Path.GetFullPath(Path.Combine(dataBase, dataSetting));
var store = new JsonStore(dataFile);
var publicAddress = builder.Configuration["Server:PublicAddress"] ?? "127.0.0.1";
var trustProxy = builder.Configuration.GetValue("Server:TrustProxy", false);
var lobbyLifetime = TimeSpan.FromSeconds(Math.Clamp(builder.Configuration.GetValue("Server:LobbyHeartbeatSeconds", 90), 30, 600));
var authAttempts = new Dictionary<string, Queue<DateTime>>(StringComparer.OrdinalIgnoreCase);
var authAttemptsLock = new object();
var app = builder.Build();

app.Use(async (context, next) =>
{
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    context.Response.Headers.Append("Cache-Control", "no-store");
    await next();
});

// 为公开的密码接口提供轻量级暴力尝试限制；正式部署仍应在反向代理层配置限流。
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/auth/login") || context.Request.Path.StartsWithSegments("/api/auth/register"))
    {
        var key = CallerAddress(context, publicAddress, trustProxy);
        var allowed = false;
        lock (authAttemptsLock)
        {
            if (!authAttempts.TryGetValue(key, out var attempts))
            {
                attempts = new Queue<DateTime>();
                authAttempts[key] = attempts;
            }
            var cutoff = DateTime.UtcNow.AddMinutes(-5);
            while (attempts.Count > 0 && attempts.Peek() < cutoff) attempts.Dequeue();
            allowed = attempts.Count < 30;
            if (allowed) attempts.Enqueue(DateTime.UtcNow);
        }
        if (!allowed)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            await context.Response.WriteAsJsonAsync(new { error = "too_many_attempts", message = "Try again in five minutes." });
            return;
        }
    }
    await next();
});

app.MapGet("/health", () =>
{
    lock (store.Sync)
    {
        return Results.Ok(new { status = "ok", utc = DateTime.UtcNow, users = store.State.Users.Count, lobbies = store.State.Lobbies.Count });
    }
});

app.MapPost("/api/auth/register", (AuthRequest request, HttpContext context) =>
{
    var validation = ValidateCredentials(request);
    if (validation != null) return Results.BadRequest(new { error = validation });
    var username = request.Username!.Trim().ToLowerInvariant();
    var password = request.Password!;
    var displayName = string.IsNullOrWhiteSpace(request.DisplayName) ? username : request.DisplayName.Trim();
    if (displayName.Length < 2 || displayName.Length > 18) return Results.BadRequest(new { error = "Display name must be 2-18 characters." });

    lock (store.Sync)
    {
        store.PruneLocked(lobbyLifetime);
        if (store.State.Users.Any(user => user.Username == username)) return Results.Conflict(new { error = "username_taken" });
        var passwordData = JsonStore.HashPassword(password);
        var user = new User
        {
            Id = JsonStore.NewId(),
            Username = username,
            DisplayName = displayName,
            PasswordHash = passwordData.Hash,
            PasswordSalt = passwordData.Salt,
            PasswordIterations = passwordData.Iterations
        };
        store.State.Users.Add(user);
        store.ProfileForLocked(user.Id);
        var token = IssueTokenLocked(user);
        store.SaveLocked();
        return Results.Ok(AuthPayload(user, token));
    }
});

app.MapPost("/api/auth/login", (AuthRequest request, HttpContext context) =>
{
    var validation = ValidateCredentials(request);
    if (validation != null) return Results.BadRequest(new { error = validation });
    var username = request.Username!.Trim().ToLowerInvariant();
    lock (store.Sync)
    {
        store.PruneLocked(lobbyLifetime);
        var user = store.State.Users.FirstOrDefault(item => item.Username == username);
        if (user == null || !JsonStore.VerifyPassword(user, request.Password!))
        {
            return Results.Json(new { error = "invalid_credentials" }, statusCode: StatusCodes.Status401Unauthorized);
        }
        var token = IssueTokenLocked(user);
        store.SaveLocked();
        return Results.Ok(AuthPayload(user, token));
    }
});

app.MapPost("/api/auth/logout", (HttpContext context) =>
{
    var token = BearerToken(context);
    lock (store.Sync)
    {
        store.State.Sessions.RemoveAll(session => session.Token == token);
        store.SaveLocked();
    }
    return Results.Ok(new { revoked = true });
});

app.MapGet("/api/auth/me", (HttpContext context) =>
{
    lock (store.Sync)
    {
        var user = AuthorizeLocked(context);
        return user == null ? Unauthorized() : Results.Ok(AuthPayload(user, BearerToken(context)));
    }
});

app.MapGet("/api/profile", (HttpContext context) =>
{
    lock (store.Sync)
    {
        var user = AuthorizeLocked(context);
        return user == null ? Unauthorized() : Results.Ok(store.ProfileForLocked(user.Id));
    }
});

app.MapPost("/api/profile/run", (RunResultRequest request, HttpContext context) =>
{
    if (request.Wave < 0 || request.Wave > 10 || request.Kills < 0 || request.Kills > 100000 ||
        request.Samples < 0 || request.Samples > 100000 || request.Weapon < 0 || request.Weapon > 16)
    {
        return Results.BadRequest(new { error = "Run result is outside accepted limits." });
    }
    lock (store.Sync)
    {
        var user = AuthorizeLocked(context);
        if (user == null) return Unauthorized();
        var profile = store.ProfileForLocked(user.Id);
        profile.Runs++;
        profile.Victories += request.Victory ? 1 : 0;
        profile.BestWave = Math.Max(profile.BestWave, request.Wave);
        profile.TotalKills += request.Kills;
        profile.TotalSamples += request.Samples;
        profile.AccountXp += request.Kills + request.Samples * 5L + request.Wave * 50L + (request.Victory ? 500L : 0L);
        profile.LastWeapon = request.Weapon;
        profile.UpdatedAtUtc = DateTime.UtcNow;
        store.SaveLocked();
        return Results.Ok(profile);
    }
});

app.MapPost("/api/profile/settings", (SettingsRequest request, HttpContext context) =>
{
    if (request.LastWeapon < 0 || request.LastWeapon > 16) return Results.BadRequest(new { error = "Invalid weapon." });
    lock (store.Sync)
    {
        var user = AuthorizeLocked(context);
        if (user == null) return Unauthorized();
        var profile = store.ProfileForLocked(user.Id);
        profile.LastWeapon = request.LastWeapon;
        profile.UpdatedAtUtc = DateTime.UtcNow;
        store.SaveLocked();
        return Results.Ok(profile);
    }
});

app.MapGet("/api/lobby/list", (HttpContext context) =>
{
    lock (store.Sync)
    {
        var user = AuthorizeLocked(context);
        if (user == null) return Unauthorized();
        if (store.PruneLocked(lobbyLifetime) > 0) store.SaveLocked();
        var lobbies = store.State.Lobbies.OrderByDescending(item => item.UpdatedAtUtc).Select(item => LobbyPayload(item, false)).ToArray();
        return Results.Ok(new { lobbies });
    }
});

app.MapPost("/api/lobby/create", (CreateLobbyRequest request, HttpContext context) =>
{
    var name = request.Name?.Trim() ?? string.Empty;
    if (name.Length < 3 || name.Length > 32) return Results.BadRequest(new { error = "Lobby name must be 3-32 characters." });
    if (request.Port is < 1 or > 65535 || request.MaxPlayers is < 1 or > 4) return Results.BadRequest(new { error = "Invalid port or player limit." });
    if (!string.IsNullOrEmpty(request.Address) && !ValidAddress(request.Address)) return Results.BadRequest(new { error = "Invalid advertise address." });

    lock (store.Sync)
    {
        var user = AuthorizeLocked(context);
        if (user == null) return Unauthorized();
        store.State.Lobbies.RemoveAll(item => item.OwnerId == user.Id || DateTime.UtcNow - item.UpdatedAtUtc > lobbyLifetime);
        var lobby = new Lobby
        {
            Id = JsonStore.NewId(),
            Name = name,
            Code = JsonStore.NewLobbyCode(store.State.Lobbies),
            Secret = JsonStore.NewLobbySecret(),
            OwnerId = user.Id,
            Address = string.IsNullOrWhiteSpace(request.Address) ? CallerAddress(context, publicAddress, trustProxy) : request.Address.Trim(),
            Port = request.Port,
            Players = 0,
            MaxPlayers = request.MaxPlayers,
            UpdatedAtUtc = DateTime.UtcNow
        };
        store.State.Lobbies.Add(lobby);
        store.SaveLocked();
        return Results.Ok(LobbyPayload(lobby, true));
    }
});

app.MapPost("/api/lobby/join", (JoinLobbyRequest request, HttpContext context) =>
{
    var key = request.LobbyIdOrCode?.Trim() ?? string.Empty;
    if (key.Length < 4 || key.Length > 40) return Results.BadRequest(new { error = "Lobby id or code is required." });
    lock (store.Sync)
    {
        var user = AuthorizeLocked(context);
        if (user == null) return Unauthorized();
        store.PruneLocked(lobbyLifetime);
        var lobby = store.State.Lobbies.FirstOrDefault(item => item.Id == key || item.Code.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (lobby == null) return Results.NotFound(new { error = "lobby_not_found" });
        if (lobby.Players >= lobby.MaxPlayers) return Results.Conflict(new { error = "lobby_full" });
        return Results.Ok(new
        {
            lobby = LobbyPayload(lobby, true),
            accountId = user.Id,
            displayName = user.DisplayName
        });
    }
});

app.MapPost("/api/lobby/heartbeat", (HeartbeatRequest request, HttpContext context) =>
{
    lock (store.Sync)
    {
        var user = AuthorizeLocked(context);
        if (user == null) return Unauthorized();
        var lobby = store.State.Lobbies.FirstOrDefault(item => item.Id == request.LobbyId && item.OwnerId == user.Id && item.Secret == request.Secret);
        if (lobby == null) return Results.NotFound(new { error = "lobby_not_found" });
        lobby.Players = Math.Clamp(request.Players, 0, lobby.MaxPlayers);
        lobby.Wave = Math.Clamp(request.Wave, 0, 10);
        lobby.State = (request.State ?? "COMBAT").Trim().ToUpperInvariant();
        if (lobby.State.Length > 24) lobby.State = lobby.State[..24];
        lobby.UpdatedAtUtc = DateTime.UtcNow;
        store.SaveLocked();
        return Results.Ok(new { updated = true });
    }
});

app.MapPost("/api/lobby/close", (CloseLobbyRequest request, HttpContext context) =>
{
    lock (store.Sync)
    {
        var user = AuthorizeLocked(context);
        if (user == null) return Unauthorized();
        store.State.Lobbies.RemoveAll(item => item.Id == request.LobbyId && item.OwnerId == user.Id && item.Secret == request.Secret);
        store.SaveLocked();
        return Results.Ok(new { closed = true });
    }
});

app.Lifetime.ApplicationStopped.Register(() =>
{
    lock (store.Sync) store.SaveLocked();
});
app.Run();

string IssueTokenLocked(User user)
{
    var token = JsonStore.NewToken();
    store.State.Sessions.Add(new AuthSession { Token = token, UserId = user.Id, ExpiresAtUtc = DateTime.UtcNow.AddDays(14) });
    return token;
}

User? AuthorizeLocked(HttpContext context)
{
    store.PruneLocked(lobbyLifetime);
    var token = BearerToken(context);
    return token.Length == 64 ? store.FindUserLocked(token) : null;
}

static string BearerToken(HttpContext context)
{
    var header = context.Request.Headers.Authorization.ToString();
    return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : string.Empty;
}

static IResult Unauthorized() => Results.Json(new { error = "unauthorized" }, statusCode: StatusCodes.Status401Unauthorized);

object AuthPayload(User user, string token) => new
{
    token,
    user = new { id = user.Id, username = user.Username, displayName = user.DisplayName },
    profile = store.ProfileForLocked(user.Id)
};

static object LobbyPayload(Lobby lobby, bool includeSecret) => new
{
    id = lobby.Id,
    name = lobby.Name,
    code = lobby.Code,
    secret = includeSecret ? lobby.Secret : null,
    address = lobby.Address,
    port = lobby.Port,
    players = lobby.Players,
    maxPlayers = lobby.MaxPlayers,
    wave = lobby.Wave,
    state = lobby.State,
    updatedAtUtc = lobby.UpdatedAtUtc
};

static string? ValidateCredentials(AuthRequest request)
{
    if (request.Username == null || request.Password == null) return "Username and password are required.";
    var username = request.Username.Trim();
    if (username.Length is < 3 or > 16 || username.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_'))
        return "Username must be 3-16 letters, digits or underscores.";
    if (request.Password.Length is < 8 or > 64) return "Password must be 8-64 characters.";
    return null;
}

static bool ValidAddress(string address)
{
    var value = address.Trim();
    return value.Length is > 0 and <= 255 && !value.Any(char.IsWhiteSpace) && Uri.CheckHostName(value) != UriHostNameType.Unknown;
}

static string CallerAddress(HttpContext context, string fallback, bool trustProxy)
{
    if (trustProxy && context.Request.Headers.TryGetValue("X-Forwarded-For", out var forwarded))
    {
        var candidate = forwarded.ToString().Split(',')[0].Trim();
        if (ValidAddress(candidate)) return candidate;
    }
    var address = context.Connection.RemoteIpAddress;
    if (address == null || IPAddress.IsLoopback(address)) return fallback;
    if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
    return address.ToString();
}
