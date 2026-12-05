using System;
using System.Collections;
using System.Net;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace BiohazardIsland
{
    [Serializable] public sealed class OnlineUser { public string id; public string username; public string displayName; }
    [Serializable] public sealed class CloudProfileData
    {
        public int totalKills; public int totalSamples; public int bestWave; public int runs; public int victories;
        public long accountXp; public int lastWeapon; public string updatedAtUtc;
    }
    [Serializable] public sealed class AuthResponse { public string token; public OnlineUser user; public CloudProfileData profile; }
    [Serializable] public sealed class LobbyData
    {
        public string id; public string name; public string code; public string secret; public string address;
        public int port; public int players; public int maxPlayers; public int wave; public string state; public string updatedAtUtc;
    }
    [Serializable] public sealed class LobbyListResponse { public LobbyData[] lobbies; }
    [Serializable] public sealed class JoinLobbyResponse { public LobbyData lobby; public string accountId; public string displayName; }
    [Serializable] public sealed class ApiError { public string error; public string message; }
    [Serializable] public sealed class ApiAck { public bool updated; public bool closed; public bool revoked; }

    /// <summary>
    /// 账号与大厅 API 客户端，管理令牌、云档案、心跳和重连凭证；
    /// 实时战斗仍由 Netcode 主机或专用服务器负责。
    /// </summary>
    public sealed class OnlineServices : MonoBehaviour
    {
        private GameBootstrap app;
        private string baseUrl;
        private string token;
        private int requests;

        public bool Authenticated => !string.IsNullOrEmpty(token) && !string.IsNullOrEmpty(AccountId);
        public bool IsBusy => requests > 0;
        public string AccountId { get; private set; } = string.Empty;
        public string DisplayName { get; private set; } = string.Empty;
        public string LastUsername { get; private set; } = string.Empty;
        public CloudProfileData Profile { get; private set; } = new CloudProfileData();
        public LobbyData ActiveLobby { get; private set; }
        public string Status { get; private set; } = "在线服务已就绪";
        public string BaseUrl => baseUrl;

        public void Initialize(GameBootstrap bootstrap)
        {
            app = bootstrap;
            baseUrl = ArgumentValue("api-url") ?? PlayerPrefs.GetString("BioApiUrl", "http://127.0.0.1:8080");
            baseUrl = baseUrl.Trim().TrimEnd('/');
            LastUsername = PlayerPrefs.GetString("BioUsername", string.Empty);
            token = PlayerPrefs.GetString("BioAuthToken", string.Empty);
            AccountId = PlayerPrefs.GetString("BioAccountId", string.Empty);
            DisplayName = PlayerPrefs.GetString("BioDisplayName", string.Empty);
            if (Authenticated && !AutomationSession() && Application.isPlaying)
            {
                ValidateSession();
            }
        }

        public bool TransportIsSecureEnough()
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri uri)) return false;
            if (uri.Scheme == Uri.UriSchemeHttps) return true;
            if (uri.Scheme != Uri.UriSchemeHttp) return false;
            if (uri.IsLoopback) return true;
            if (!IPAddress.TryParse(uri.Host, out IPAddress address)) return false;
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            byte[] bytes = address.GetAddressBytes();
            if (bytes.Length != 4) return false;
            return bytes[0] == 10 || bytes[0] == 127 || (bytes[0] == 192 && bytes[1] == 168) ||
                (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31);
        }

        public void UseExternalToken(string value)
        {
            token = (value ?? string.Empty).Trim();
            if (token.Length == 64) ValidateSession();
        }

        public void SetBaseUrl(string value)
        {
            if (IsBusy) return;
            if (Authenticated) Logout();
            baseUrl = (value ?? string.Empty).Trim().TrimEnd('/');
            PlayerPrefs.SetString("BioApiUrl", baseUrl);
            PlayerPrefs.Save();
            Status = TransportIsSecureEnough() ? "服务地址已更新" : "公网登录需要使用 HTTPS";
        }

        public void Login(string username, string password, Action<bool> completed = null)
        {
            if (!BeginCredentials(username, password)) return;
            StartCoroutine(SendAuth("/api/auth/login", new AuthRequestDto { username = username.Trim(), password = password }, completed));
        }

        public void Register(string username, string password, string displayName, Action<bool> completed = null)
        {
            if (!BeginCredentials(username, password)) return;
            StartCoroutine(SendAuth("/api/auth/register", new AuthRequestDto
            {
                username = username.Trim(), password = password, displayName = string.IsNullOrWhiteSpace(displayName) ? username.Trim() : displayName.Trim()
            }, completed));
        }

        private bool BeginCredentials(string username, string password)
        {
            if (IsBusy) return false;
            if (!TransportIsSecureEnough())
            {
                Status = "公网登录需要 HTTPS，请配置证书或反向代理";
                return false;
            }
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            {
                Status = "请输入用户名和密码";
                return false;
            }
            return true;
        }

        private IEnumerator SendAuth(string path, AuthRequestDto body, Action<bool> completed)
        {
            AuthResponse response = null;
            yield return Request<AuthResponse>("POST", path, JsonUtility.ToJson(body), false, result => response = result);
            if (response != null && !string.IsNullOrEmpty(response.token) && response.user != null)
            {
                token = response.token;
                AccountId = response.user.id;
                DisplayName = response.user.displayName;
                LastUsername = response.user.username;
                Profile = response.profile ?? new CloudProfileData();
                PlayerPrefs.SetString("BioAuthToken", token);
                PlayerPrefs.SetString("BioAccountId", AccountId);
                PlayerPrefs.SetString("BioDisplayName", DisplayName);
                PlayerPrefs.SetString("BioUsername", LastUsername);
                PlayerPrefs.Save();
                Status = "登录成功，云档案已关联";
                completed?.Invoke(true);
            }
            else
            {
                completed?.Invoke(false);
            }
        }

        public void ValidateSession()
        {
            if (string.IsNullOrEmpty(token)) return;
            StartCoroutine(ValidateRoutine());
        }

        private IEnumerator ValidateRoutine()
        {
            AuthResponse response = null;
            yield return Request<AuthResponse>("GET", "/api/auth/me", null, true, result => response = result);
            if (response != null && response.user != null)
            {
                AccountId = response.user.id;
                DisplayName = response.user.displayName;
                Profile = response.profile ?? Profile;
                Status = "会话已恢复，云档案已关联";
            }
            else if (!IsBusy)
            {
                ClearIdentity();
                Status = "会话已过期，请重新登录";
            }
        }

        public void Logout()
        {
            if (!string.IsNullOrEmpty(token)) StartCoroutine(SendLogout());
            ClearIdentity();
            Status = "已退出登录";
        }

        private IEnumerator SendLogout()
        {
            object ignored = null;
            yield return Request<ApiAck>("POST", "/api/auth/logout", "{}", true, result => ignored = result);
        }

        private void ClearIdentity()
        {
            token = string.Empty;
            AccountId = string.Empty;
            DisplayName = string.Empty;
            Profile = new CloudProfileData();
            ActiveLobby = null;
            PlayerPrefs.DeleteKey("BioAuthToken");
            PlayerPrefs.DeleteKey("BioAccountId");
            PlayerPrefs.DeleteKey("BioDisplayName");
            PlayerPrefs.Save();
        }

        public void RefreshLobbies(Action<LobbyData[]> completed)
        {
            if (!Authenticated || IsBusy) return;
            StartCoroutine(RefreshRoutine(completed));
        }

        private IEnumerator RefreshRoutine(Action<LobbyData[]> completed)
        {
            LobbyListResponse response = null;
            yield return Request<LobbyListResponse>("GET", "/api/lobby/list", null, true, result => response = result);
            completed?.Invoke(response?.lobbies ?? Array.Empty<LobbyData>());
        }

        public void CreateLobby(string name, string address, int port, Action<LobbyData> completed)
        {
            if (!Authenticated || IsBusy) return;
            StartCoroutine(CreateLobbyRoutine(name, address, port, completed));
        }

        private IEnumerator CreateLobbyRoutine(string name, string address, int port, Action<LobbyData> completed)
        {
            LobbyData response = null;
            var body = new CreateLobbyDto { name = name, address = address, port = port, maxPlayers = 4 };
            yield return Request<LobbyData>("POST", "/api/lobby/create", JsonUtility.ToJson(body), true, result => response = result);
            if (response != null) ActiveLobby = response;
            completed?.Invoke(response);
        }

        public void JoinLobby(string idOrCode, Action<JoinLobbyResponse> completed)
        {
            if (!Authenticated || IsBusy) return;
            StartCoroutine(JoinLobbyRoutine(idOrCode, completed));
        }

        private IEnumerator JoinLobbyRoutine(string idOrCode, Action<JoinLobbyResponse> completed)
        {
            JoinLobbyResponse response = null;
            var body = new JoinLobbyDto { lobbyIdOrCode = idOrCode };
            yield return Request<JoinLobbyResponse>("POST", "/api/lobby/join", JsonUtility.ToJson(body), true, result => response = result);
            completed?.Invoke(response);
        }

        public void TrackLobby(LobbyData lobby)
        {
            ActiveLobby = lobby;
            if (lobby != null)
            {
                PlayerPrefs.SetString("BioLastLobbyId", lobby.id);
                PlayerPrefs.SetString("BioLastLobbyCode", lobby.code);
                PlayerPrefs.SetString("BioReconnectUtc", DateTime.UtcNow.ToBinary().ToString());
                PlayerPrefs.Save();
            }
        }

        public void Heartbeat(int players, int wave, string state)
        {
            if (!Authenticated || ActiveLobby == null || IsBusy) return;
            StartCoroutine(HeartbeatRoutine(players, wave, state));
        }

        private IEnumerator HeartbeatRoutine(int players, int wave, string state)
        {
            object response = null;
            var body = new HeartbeatDto { lobbyId = ActiveLobby.id, secret = ActiveLobby.secret, players = players, wave = wave, state = state };
            yield return Request<ApiAck>("POST", "/api/lobby/heartbeat", JsonUtility.ToJson(body), true, result => response = result);
        }

        public void CloseTrackedLobby()
        {
            if (ActiveLobby == null || !Authenticated) return;
            StartCoroutine(CloseRoutine(ActiveLobby.id, ActiveLobby.secret));
            ActiveLobby = null;
        }

        private IEnumerator CloseRoutine(string id, string secret)
        {
            object response = null;
            var body = new CloseLobbyDto { lobbyId = id, secret = secret };
            yield return Request<ApiAck>("POST", "/api/lobby/close", JsonUtility.ToJson(body), true, result => response = result);
        }

        public void SubmitRun(int wave, int kills, int samples, bool victory, int weapon)
        {
            if (!Authenticated) return;
            StartCoroutine(RunRoutine(wave, kills, samples, victory, weapon));
        }

        private IEnumerator RunRoutine(int wave, int kills, int samples, bool victory, int weapon)
        {
            CloudProfileData response = null;
            var body = new RunResultDto { wave = wave, kills = kills, samples = samples, victory = victory, weapon = weapon };
            yield return Request<CloudProfileData>("POST", "/api/profile/run", JsonUtility.ToJson(body), true, result => response = result);
            if (response != null)
            {
                Profile = response;
                Status = "本局记录已保存到云档案";
            }
        }

        public void SaveWeapon(int weapon)
        {
            if (!Authenticated || IsBusy) return;
            StartCoroutine(SaveWeaponRoutine(weapon));
        }

        private IEnumerator SaveWeaponRoutine(int weapon)
        {
            CloudProfileData response = null;
            yield return Request<CloudProfileData>("POST", "/api/profile/settings", JsonUtility.ToJson(new SettingsDto { lastWeapon = weapon }), true, result => response = result);
            if (response != null) Profile = response;
        }

        public string ReconnectLobbyId()
        {
            string binary = PlayerPrefs.GetString("BioReconnectUtc", string.Empty);
            if (!long.TryParse(binary, out long value)) return string.Empty;
            try
            {
                if (DateTime.UtcNow - DateTime.FromBinary(value) > TimeSpan.FromMinutes(10)) return string.Empty;
            }
            catch { return string.Empty; }
            return PlayerPrefs.GetString("BioLastLobbyId", string.Empty);
        }

        private IEnumerator Request<T>(string method, string path, string json, bool authorized, Action<T> completed)
        {
            requests++;
            Status = "正在连接在线服务…";
            T result = default;
            using (var request = new UnityWebRequest(baseUrl + path, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 15;
                request.SetRequestHeader("Accept", "application/json");
                if (!string.IsNullOrEmpty(json))
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                if (authorized && !string.IsNullOrEmpty(token)) request.SetRequestHeader("Authorization", "Bearer " + token);
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        result = JsonUtility.FromJson<T>(request.downloadHandler.text);
                        if (result == null) throw new Exception("Empty server response");
                        Status = "在线服务已就绪";
                    }
                    catch (Exception error)
                    {
                        result = default;
                        Status = "服务器响应无效：" + error.Message;
                    }
                }
                else
                {
                    string detail = request.error;
                    ApiError apiError = null;
                    try
                    {
                        apiError = JsonUtility.FromJson<ApiError>(request.downloadHandler.text);
                        if (apiError != null && !string.IsNullOrEmpty(apiError.error)) detail = apiError.message ?? apiError.error;
                    }
                    catch { }
                    Status = "服务错误：" + LocalizeApiError(apiError);
                    Debug.LogWarning("BIOHAZARD_ONLINE: " + method + " " + path + " — " + detail);
                }
            }
            requests = Mathf.Max(0, requests - 1);
            completed?.Invoke(result);
        }

        private static string LocalizeApiError(ApiError error)
        {
            if (error == null || string.IsNullOrEmpty(error.error)) return "无法连接在线服务，请检查服务地址和网络";
            switch (error.error)
            {
                case "too_many_attempts": return "尝试次数过多，请五分钟后再试";
                case "username_taken": return "用户名已被注册";
                case "invalid_credentials": return "用户名或密码错误";
                case "unauthorized": return "登录已过期，请重新登录";
                case "lobby_not_found": return "房间不存在或已关闭";
                case "lobby_full": return "房间已满员";
                case "Username and password are required.": return "请输入用户名和密码";
                case "Username must be 3-16 letters, digits or underscores.": return "用户名需为 3–16 位字母、数字或下划线";
                case "Password must be 8-64 characters.": return "密码需为 8–64 个字符";
                case "Display name must be 2-18 characters.": return "显示名称需为 2–18 个字符";
                case "Lobby name must be 3-32 characters.": return "大厅名称需为 3–32 个字符";
                case "Invalid port or player limit.": return "端口或玩家人数无效";
                case "Invalid advertise address.": return "公开连接地址无效";
                case "Lobby id or code is required.": return "请输入有效的房间标识或房间码";
                case "Run result is outside accepted limits.": return "本局结算数据未通过服务器校验";
                case "Invalid weapon.": return "武器选择无效";
                default: return "在线服务请求失败，请稍后重试";
            }
        }

        private static bool AutomationSession()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--dedicated" || args[i].StartsWith("--smoke-", StringComparison.OrdinalIgnoreCase) ||
                    args[i].StartsWith("--stress-", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static string ArgumentValue(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            string prefix = "--" + key + "=";
            for (int i = 0; i < args.Length; i++) if (args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return args[i].Substring(prefix.Length);
            return null;
        }

        [Serializable] private sealed class AuthRequestDto { public string username; public string password; public string displayName; }
        [Serializable] private sealed class CreateLobbyDto { public string name; public string address; public int port; public int maxPlayers; }
        [Serializable] private sealed class JoinLobbyDto { public string lobbyIdOrCode; }
        [Serializable] private sealed class HeartbeatDto { public string lobbyId; public string secret; public int players; public int wave; public string state; }
        [Serializable] private sealed class CloseLobbyDto { public string lobbyId; public string secret; }
        [Serializable] private sealed class RunResultDto { public int wave; public int kills; public int samples; public bool victory; public int weapon; }
        [Serializable] private sealed class SettingsDto { public int lastWeapon; }
    }
}
