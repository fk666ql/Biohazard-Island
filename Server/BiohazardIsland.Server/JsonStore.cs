using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BiohazardIsland.Server;

/// <summary>
/// 自托管服务的 JSON 状态存储。公开方法的 Locked 后缀表示调用方必须持有 Sync 锁，
/// 从而保证会话、大厅和云档案在同一临界区内读写。
/// </summary>
public sealed class JsonStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public object Sync { get; } = new();
    public ServerState State { get; private set; } = new();
    public string DataFile { get; }

    public JsonStore(string dataFile)
    {
        DataFile = dataFile;
        Directory.CreateDirectory(Path.GetDirectoryName(dataFile) ?? ".");
        Load();
    }

    private void Load()
    {
        if (!File.Exists(DataFile)) return;
        try
        {
            var json = File.ReadAllText(DataFile, Encoding.UTF8);
            State = JsonSerializer.Deserialize<ServerState>(json, JsonOptions) ?? new ServerState();
        }
        catch (Exception error)
        {
            var backup = DataFile + ".broken-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            File.Copy(DataFile, backup, true);
            Console.WriteLine($"STATE_LOAD_ERROR: {error.Message}. Previous data copied to {backup}");
            State = new ServerState();
        }
    }

    /// <summary>通过临时文件替换保存完整状态，避免写入中断留下半个 JSON 文档。</summary>
    public void SaveLocked()
    {
        var temp = DataFile + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(State, JsonOptions), new UTF8Encoding(false));
        File.Copy(temp, DataFile, true);
        File.Delete(temp);
    }

    public int PruneLocked(TimeSpan lobbyLifetime)
    {
        var now = DateTime.UtcNow;
        int removed = State.Sessions.RemoveAll(session => session.ExpiresAtUtc <= now);
        removed += State.Lobbies.RemoveAll(lobby => now - lobby.UpdatedAtUtc > lobbyLifetime);
        return removed;
    }

    public User? FindUserLocked(string token)
    {
        var session = State.Sessions.FirstOrDefault(item =>
            item.ExpiresAtUtc > DateTime.UtcNow &&
            CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(item.Token),
                Encoding.ASCII.GetBytes(token)));
        return session == null ? null : State.Users.FirstOrDefault(user => user.Id == session.UserId);
    }

    public CloudProfile ProfileForLocked(string userId)
    {
        if (!State.Profiles.TryGetValue(userId, out var profile))
        {
            profile = new CloudProfile();
            State.Profiles[userId] = profile;
        }
        return profile;
    }

    public static string NewId() => Guid.NewGuid().ToString("N");
    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    public static string NewLobbySecret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(18)).ToLowerInvariant();

    public static string NewLobbyCode(IEnumerable<Lobby> lobbies)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var existing = new HashSet<string>(lobbies.Select(item => item.Code), StringComparer.OrdinalIgnoreCase);
        for (int attempt = 0; attempt < 30; attempt++)
        {
            var bytes = RandomNumberGenerator.GetBytes(6);
            var code = new string(bytes.Select(value => alphabet[value % alphabet.Length]).ToArray());
            if (existing.Add(code)) return code;
        }
        return Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }

    /// <summary>使用独立随机盐和 PBKDF2-SHA256 生成密码记录，不保存明文密码。</summary>
    public static (string Hash, string Salt, int Iterations) HashPassword(string password)
    {
        const int iterations = 120_000;
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt), iterations);
    }

    public static bool VerifyPassword(User user, string password)
    {
        try
        {
            var salt = Convert.FromBase64String(user.PasswordSalt);
            var expected = Convert.FromBase64String(user.PasswordHash);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, user.PasswordIterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch
        {
            return false;
        }
    }
}
