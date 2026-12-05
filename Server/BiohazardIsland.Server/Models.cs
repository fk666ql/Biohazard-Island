namespace BiohazardIsland.Server;

/// <summary>账号实体；密码字段只保存 PBKDF2 哈希、盐和迭代次数。</summary>
public sealed class User
{
    public string Id { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string PasswordSalt { get; set; } = string.Empty;
    public int PasswordIterations { get; set; } = 120_000;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Bearer 令牌与账号的关联及过期时间。</summary>
public sealed class AuthSession
{
    public string Token { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
}

/// <summary>公共大厅的连接信息和心跳状态；Secret 不下发到公共列表。</summary>
public sealed class Lobby
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Secret { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public int Port { get; set; } = 7777;
    public int Players { get; set; }
    public int MaxPlayers { get; set; } = 4;
    public int Wave { get; set; }
    public string State { get; set; } = "DEPLOYMENT";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>与账号关联的累计合作档案，不作为权威战斗反作弊证明。</summary>
public sealed class CloudProfile
{
    public int TotalKills { get; set; }
    public int TotalSamples { get; set; }
    public int BestWave { get; set; }
    public int Runs { get; set; }
    public int Victories { get; set; }
    public long AccountXp { get; set; }
    public int LastWeapon { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>JSON 文件的完整持久化结构，所有集合在同一存储锁下维护。</summary>
public sealed class ServerState
{
    public List<User> Users { get; set; } = new();
    public List<AuthSession> Sessions { get; set; } = new();
    public List<Lobby> Lobbies { get; set; } = new();
    public Dictionary<string, CloudProfile> Profiles { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>登录或注册请求；显示名称仅在注册时使用。</summary>
public sealed class AuthRequest
{
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? DisplayName { get; set; }
}

/// <summary>创建大厅请求，地址和端口指向真实 UDP 游戏主机。</summary>
public sealed class CreateLobbyRequest
{
    public string? Name { get; set; }
    public string? Address { get; set; }
    public int Port { get; set; } = 7777;
    public int MaxPlayers { get; set; } = 4;
}

/// <summary>通过大厅 ID 或六位房间码请求加入。</summary>
public sealed class JoinLobbyRequest
{
    public string? LobbyIdOrCode { get; set; }
}

/// <summary>主机续期大厅并同步公开的波次与人数状态。</summary>
public sealed class HeartbeatRequest
{
    public string? LobbyId { get; set; }
    public string? Secret { get; set; }
    public int Players { get; set; }
    public int Wave { get; set; }
    public string? State { get; set; }
}

/// <summary>大厅所有者关闭房间时使用的凭证。</summary>
public sealed class CloseLobbyRequest
{
    public string? LobbyId { get; set; }
    public string? Secret { get; set; }
}

/// <summary>一局结束后由客户端提交的云档案增量。</summary>
public sealed class RunResultRequest
{
    public int Wave { get; set; }
    public int Kills { get; set; }
    public int Samples { get; set; }
    public bool Victory { get; set; }
    public int Weapon { get; set; }
}

/// <summary>需要跨设备保存的非战斗设置。</summary>
public sealed class SettingsRequest
{
    public int LastWeapon { get; set; }
}
