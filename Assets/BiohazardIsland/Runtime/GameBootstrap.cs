using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace BiohazardIsland
{
    /// <summary>整合场景引用、网络生命周期、在线会话与自动化入口，不负责创建静态场景内容。</summary>
    public sealed partial class GameBootstrap : MonoBehaviour
    {
        public NetworkManager networkManager;
        public UnityTransport transport;
        public GameDirector director;
        public OnlineServices onlineServices;
        public string ConnectionStatus { get; private set; } = "请选择部署方式，或加入已有房间";
        public bool IsDedicatedServer { get; private set; }
        public bool OnlineSession { get; private set; }
        public string ConnectionSecret { get; private set; } = string.Empty;
        public string SessionAccountId { get; private set; } = string.Empty;
        public string SessionDisplayName { get; private set; } = string.Empty;

        public struct ConnectionIdentity
        {
            public string AccountId;
            public string DisplayName;
            public bool Reconnect;
        }

        private readonly Dictionary<ulong, ConnectionIdentity> connectionIdentities = new Dictionary<ulong, ConnectionIdentity>();
        public GameHud hud;
        private ProjectilePool projectilePool;
        private bool cloudResultReported;
        private string smokeShotFolder;
        private const string SmokeShotArgument = "--smoke-shots=";

        private void Awake()
        {
            IsDedicatedServer = Array.IndexOf(Environment.GetCommandLineArgs(), "--dedicated") >= 0;
            PlatformAdaptation platform = GetComponent<PlatformAdaptation>();
            if (platform == null) platform = gameObject.AddComponent<PlatformAdaptation>();
            platform.Configure(IsDedicatedServer);
            if (networkManager == null) networkManager = FindObjectOfType<NetworkManager>();
            if (transport == null) transport = FindObjectOfType<UnityTransport>();
            if (director == null) director = FindObjectOfType<GameDirector>();
            if (networkManager != null && director != null && director.projectilePrefab != null)
            {
                projectilePool = new ProjectilePool(director.projectilePrefab, 32);
                networkManager.PrefabHandler.AddHandler(director.projectilePrefab, projectilePool);
            }
            if (onlineServices == null) onlineServices = gameObject.AddComponent<OnlineServices>();
            onlineServices.Initialize(this);

            if (networkManager != null)
            {
                networkManager.ConnectionApprovalCallback = ApproveConnection;
                networkManager.OnClientConnectedCallback += OnClientConnected;
                networkManager.OnClientDisconnectCallback += OnClientDisconnected;
            }
        }

        private void Start()
        {
            // 静态岛屿与相机已在 Main.unity 中序列化，启动时不再补建场景对象。
            if (!IsDedicatedServer)
            {
                if (hud == null) hud = FindObjectOfType<GameHud>();
                if (hud != null) hud.Initialize(this, director);
                else Debug.LogError("Main.unity 缺少 Interface/GameHud，请通过场景构建器重新生成静态场景。");
            }
            if (IsDedicatedServer)
            {
                StartCoroutine(StartDedicatedRoutine());
            }
            else
            {
                TryStartCommandLineSmokeTest();
            }
        }

        private void Update()
        {
            if (IsDedicatedServer || onlineServices == null || !onlineServices.Authenticated || director == null || !director.IsSpawned)
            {
                return;
            }
            RunPhase phase = director.CurrentPhase;
            bool ended = phase == RunPhase.Victory || phase == RunPhase.Defeat;
            if (!ended)
            {
                cloudResultReported = false;
                return;
            }
            Survivor local = Survivor.Local;
            if (!cloudResultReported && local != null)
            {
                cloudResultReported = true;
                onlineServices.SubmitRun(director.CurrentWave, local.KillsNet.Value, local.SamplesNet.Value,
                    phase == RunPhase.Victory, local.WeaponIndex);
            }
        }

        private IEnumerator StartDedicatedRoutine()
        {
            ConnectionStatus = "正在启动专用服务器";
            string externalToken = Environment.GetEnvironmentVariable("BIOHAZARD_SERVER_TOKEN");
            string username = Environment.GetEnvironmentVariable("BIOHAZARD_SERVER_USER") ?? string.Empty;
            string password = Environment.GetEnvironmentVariable("BIOHAZARD_SERVER_PASSWORD") ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrEmpty(password))
            {
                bool loginDone = false;
                onlineServices.Login(username, password, result => loginDone = true);
                float timeout = Time.realtimeSinceStartup + 20f;
                while (!loginDone && Time.realtimeSinceStartup < timeout) yield return null;
            }
            else if (!string.IsNullOrEmpty(externalToken))
            {
                onlineServices.UseExternalToken(externalToken);
                float timeout = Time.realtimeSinceStartup + 20f;
                while (onlineServices.IsBusy && Time.realtimeSinceStartup < timeout) yield return null;
            }
            if (!onlineServices.Authenticated)
            {
                ConnectionStatus = "专用服务器登录失败，请检查服务器账号或令牌";
                Debug.LogError("BIOHAZARD_DEDICATED: " + ConnectionStatus + " " + onlineServices.Status);
                yield break;
            }

            string address = ArgumentValue("public-address") ?? Environment.GetEnvironmentVariable("BIOHAZARD_PUBLIC_ADDRESS") ?? "127.0.0.1";
            string name = Environment.GetEnvironmentVariable("BIOHAZARD_LOBBY_NAME") ?? "生化孤岛专用服务器";
            ushort port = GetPort();
            string portArgument = ArgumentValue("port");
            if (portArgument != null) ushort.TryParse(portArgument, out port);
            LobbyData lobby = null;
            bool createDone = false;
            onlineServices.CreateLobby(name, address, port, result => { lobby = result; createDone = true; });
            float createTimeout = Time.realtimeSinceStartup + 20f;
            while (!createDone && Time.realtimeSinceStartup < createTimeout) yield return null;
            if (lobby == null)
            {
                ConnectionStatus = "专用服务器创建大厅失败";
                Debug.LogError("BIOHAZARD_DEDICATED: " + ConnectionStatus + " " + onlineServices.Status);
                yield break;
            }

            OnlineSession = true;
            ConnectionSecret = lobby.secret;
            SessionAccountId = onlineServices.AccountId;
            SessionDisplayName = onlineServices.DisplayName;
            onlineServices.TrackLobby(lobby);
            transport.SetConnectionData("0.0.0.0", port);
            bool started = networkManager.StartServer();
            ConnectionStatus = started ? "专用服务器已上线，房间码：" + lobby.code : "专用服务器启动失败";
            Debug.Log("BIOHAZARD_DEDICATED: " + ConnectionStatus + " port=" + port + " address=" + address);
        }

        private static string ArgumentValue(string key)
        {
            string prefix = "--" + key + "=";
            string[] arguments = Environment.GetCommandLineArgs();
            for (int i = 0; i < arguments.Length; i++) if (arguments[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return arguments[i].Substring(prefix.Length);
            return null;
        }

        private void TryStartCommandLineSmokeTest()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--stress-online-host") >= 0)
            {
                StartCoroutine(StressOnlineRoutine(true));
                return;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--stress-online-client") >= 0)
            {
                StartCoroutine(StressOnlineRoutine(false));
                return;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-online-host") >= 0)
            {
                StartCoroutine(OnlineSmokeRoutine(true));
                return;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-online-client") >= 0)
            {
                StartCoroutine(OnlineSmokeRoutine(false));
                return;
            }
            string role = null;
            string[] arguments = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < arguments.Length; i++)
            {
                if (arguments[i].StartsWith(SmokeShotArgument))
                {
                    // 可选：--smoke-shots=<目录> 在冒烟各检查点截图，并在开局波间截升级草案
                    smokeShotFolder = arguments[i].Substring(SmokeShotArgument.Length);
                }
                else if (role == null && arguments[i] == "--smoke-host")
                {
                    role = "HOST";
                }
                else if (role == null && arguments[i] == "--smoke-client")
                {
                    role = "CLIENT";
                }
            }

            if (role == "HOST")
            {
                Host();
                StartCoroutine(SmokeTestRoutine("HOST"));
            }
            else if (role == "CLIENT")
            {
                Join("127.0.0.1");
                StartCoroutine(SmokeTestRoutine("CLIENT"));
            }
        }

        private IEnumerator SmokeTestRoutine(string role)
        {
            bool host = role == "HOST";
            float started = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(4f);
            // 在真实联机会话中触发武器 RPC，并覆盖霰弹与磁轨两类特殊弹丸。
            ChooseSmokeWeapon(host ? (int)WeaponId.Lancer : (int)WeaponId.Scattergun);
            yield return new WaitForSecondsRealtime(3f);
            Debug.Log("SMOKE_" + role + "_NETWORK connected=" + networkManager.IsConnectedClient +
                " players=" + Survivor.Players.Count + " directorSpawned=" + (director != null && director.IsSpawned) +
                " weapon=" + WeaponIndexText);
            CaptureSmokeShot(role, "1_loadout");

            // 截图模式：趁开局波间（第 0 波，玩家必然存活）由主机给每名玩家灌经验并立刻发放升级草案，
            // 两端各选一张，再把本人与对端的打包层数写进日志，核对层数 NetworkVariable 双向同步。
            // 草案检查点放在 NETWORK 与 GAME 之间，GAME 日志的绝对时间点保持不变以便与基线对比。
            int chosen = -1;
            bool logged = false;
            if (!string.IsNullOrEmpty(smokeShotFolder))
            {
                if (host)
                {
                    for (int i = 0; i < Survivor.Players.Count; i++)
                    {
                        Survivor player = Survivor.Players[i];
                        if (player != null && player.IsSpawned)
                        {
                            player.AddXp(60);
                            player.PrepareUpgradeOffer();
                        }
                    }
                }
                yield return new WaitForSecondsRealtime(1.5f);
                CaptureSmokeShot(role, "2_upgrade");

                Survivor local = Survivor.Local;
                if (local != null && local.Offer0.Value >= 0)
                {
                    chosen = local.Offer0.Value;
                    local.ChooseUpgradeServerRpc(0);
                }
                // 客户端先记：主机的选择此时早已到达；主机轮询等客户端的选择到达后再记（最多 5 秒）。
                if (!host)
                {
                    yield return new WaitForSecondsRealtime(2.5f);
                    LogUpgradeSync(role, chosen);
                    logged = true;
                }
                else if (chosen >= 0)
                {
                    float waitStart = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - waitStart < 5f && PeerPacked() == 0L)
                    {
                        yield return null;
                    }
                    LogUpgradeSync(role, chosen);
                    logged = true;
                }
            }

            yield return new WaitForSecondsRealtime(Mathf.Max(0f, started + (host ? 37f : 27f) - Time.realtimeSinceStartup));
            Debug.Log("SMOKE_" + role + "_GAME players=" + Survivor.Players.Count + " enemies=" + Enemy.All.Count +
                " projectiles=" + Projectile.All.Count + " wave=" + (director != null ? director.CurrentWave : -1) +
                " localAlive=" + (Survivor.Local != null && Survivor.Local.AliveNet.Value) +
                " weapon=" + WeaponIndexText);
            CaptureSmokeShot(role, "3_combat");

            if (string.IsNullOrEmpty(smokeShotFolder))
            {
                Application.Quit();
                yield break;
            }
            if (!logged)
            {
                LogUpgradeSync(role, chosen);
            }
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        private long PeerPacked()
        {
            Survivor local = Survivor.Local;
            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                Survivor player = Survivor.Players[i];
                if (player != null && player.IsSpawned && player != local)
                {
                    return player.UpgradeLevelsNet.Value;
                }
            }
            return -1L;
        }

        private void LogUpgradeSync(string role, int chosen)
        {
            Survivor local = Survivor.Local;
            if (local == null || chosen < 0)
            {
                Debug.Log("SMOKE_" + role + "_UPGRADE chosen=" + chosen + " (no draft offered)");
                return;
            }
            Debug.Log("SMOKE_" + role + "_UPGRADE chosen=" + chosen + " level=" + local.UpgradeLevel(chosen) +
                " packed=" + local.UpgradeLevelsNet.Value + " peerPacked=" + PeerPacked() +
                " pending=" + local.PendingUpgradesNet.Value);
        }

        private void CaptureSmokeShot(string role, string name)
        {
            if (string.IsNullOrEmpty(smokeShotFolder))
            {
                return;
            }
            try
            {
                System.IO.Directory.CreateDirectory(smokeShotFolder);
                string path = System.IO.Path.Combine(smokeShotFolder, role.ToLowerInvariant() + "_" + name + ".png");
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("SMOKE_" + role + "_SHOT " + path);
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("SMOKE_" + role + "_SHOT_FAILED " + error.Message);
            }
        }

        private void ChooseSmokeWeapon(int weaponId)
        {
            Survivor local = Survivor.Local;
            if (local != null && local.IsSpawned && local.IsOwner && networkManager.IsConnectedClient)
            {
                local.ChooseWeaponServerRpc(weaponId);
            }
        }

        private string WeaponIndexText => Survivor.Local != null ? Survivor.Local.WeaponIndex.ToString() : "-1";

        public void Host()
        {
            if (networkManager == null || networkManager.IsListening) return;
            OnlineSession = false;
            ConnectionSecret = string.Empty;
            networkManager.NetworkConfig.ConnectionData = Array.Empty<byte>();
            ushort port = GetPort();
            transport.SetConnectionData("0.0.0.0", port);
            bool started = networkManager.StartHost();
            ConnectionStatus = started ? "本地房间已创建，正在等待幸存者加入" : "创建房间失败，请检查端口 " + port;
        }

        public void HostOnline(LobbyData lobby)
        {
            if (lobby == null || networkManager == null || networkManager.IsListening || lobby.port < 1 || lobby.port > 65535) return;
            OnlineSession = true;
            ConnectionSecret = lobby.secret;
            SessionAccountId = onlineServices.AccountId;
            SessionDisplayName = onlineServices.DisplayName;
            onlineServices.TrackLobby(lobby);
            transport.SetConnectionData("0.0.0.0", (ushort)lobby.port);
            bool started = networkManager.StartHost();
            ConnectionStatus = started ? "在线大厅已创建，房间码：" + lobby.code : "创建房间失败，请检查 UDP 端口 " + lobby.port;
        }

        public void Join(string address)
        {
            if (networkManager == null || networkManager.IsListening) return;
            OnlineSession = false;
            ConnectionSecret = string.Empty;
            networkManager.NetworkConfig.ConnectionData = Array.Empty<byte>();
            ushort port = GetPort();
            string ip = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            transport.SetConnectionData(ip, port);
            ConnectionStatus = "正在连接 " + ip + ":" + port + " …";
            bool started = networkManager.StartClient();
            if (!started) ConnectionStatus = "连接失败，请确认主机已启动并检查 IP 地址";
        }

        public void JoinOnline(JoinLobbyResponse join)
        {
            if (join == null || join.lobby == null || networkManager == null) return;
            if (networkManager.IsListening) networkManager.Shutdown();
            OnlineSession = true;
            ConnectionSecret = join.lobby.secret;
            SessionAccountId = join.accountId;
            SessionDisplayName = join.displayName;
            onlineServices.TrackLobby(join.lobby);
            networkManager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(ConnectionSecret + "|" + SessionAccountId + "|" + SessionDisplayName);
            transport.SetConnectionData(join.lobby.address, (ushort)join.lobby.port);
            ConnectionStatus = "正在连接 " + join.lobby.name + " — " + join.lobby.address + ":" + join.lobby.port;
            if (!networkManager.StartClient()) ConnectionStatus = "连接失败，请尝试重新连接或选择其他大厅";
        }

        public void Shutdown()
        {
            if (networkManager != null && networkManager.IsServer) onlineServices.CloseTrackedLobby();
            if (networkManager != null && networkManager.IsListening) networkManager.Shutdown();
            OnlineSession = false;
            ConnectionSecret = string.Empty;
            ConnectionStatus = "请选择部署方式，或加入已有房间";
        }

        private ushort GetPort()
        {
            return hud != null ? hud.Port : (ushort)7777;
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            if (networkManager.IsHost && request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                connectionIdentities[request.ClientNetworkId] = new ConnectionIdentity
                {
                    AccountId = OnlineSession ? SessionAccountId : "local-host",
                    DisplayName = OnlineSession ? SessionDisplayName : "主机"
                };
                response.Approved = true;
                response.CreatePlayerObject = true;
                response.PlayerPrefabHash = null;
                response.Reason = string.Empty;
                return;
            }
            ConnectionIdentity identity = new ConnectionIdentity { AccountId = "local-" + request.ClientNetworkId, DisplayName = "幸存者" };
            bool approved = true;
            string reason = string.Empty;
            if (OnlineSession)
            {
                string payload = request.Payload != null ? Encoding.UTF8.GetString(request.Payload) : string.Empty;
                string[] parts = payload.Split('|');
                if (parts.Length != 3 || parts[0] != ConnectionSecret || parts[1].Length != 32 ||
                    string.IsNullOrWhiteSpace(parts[2]) || parts[2].Length > 18)
                {
                    approved = false;
                    reason = "在线身份或大厅密钥无效。";
                }
                else
                {
                    identity.AccountId = parts[1];
                    identity.DisplayName = parts[2].Trim();
                    approved = director != null && director.TryReserveConnection(identity.AccountId, out identity.Reconnect, out reason);
                }
            }
            else
            {
                approved = networkManager.ConnectedClientsIds.Count < 4;
                if (!approved) reason = "孤岛小队已满员（4 名玩家）。";
            }

            if (approved)
            {
                connectionIdentities[request.ClientNetworkId] = identity;
            }
            response.Approved = approved;
            response.CreatePlayerObject = approved;
            response.PlayerPrefabHash = null;
            response.Reason = approved ? string.Empty : reason;
        }

        public bool IdentityForClient(ulong clientId, out ConnectionIdentity identity)
        {
            return connectionIdentities.TryGetValue(clientId, out identity);
        }

        private void OnClientConnected(ulong clientId)
        {
            if (networkManager.IsHost && clientId == networkManager.LocalClientId)
            {
                ConnectionStatus = "房间已上线，还可加入 3 名幸存者";
            }
            else if (!networkManager.IsHost && clientId == networkManager.LocalClientId)
            {
                ConnectionStatus = "已连接，隔离区链路稳定";
            }
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (networkManager.IsServer && connectionIdentities.TryGetValue(clientId, out ConnectionIdentity identity))
            {
                if (director != null) director.ReleasePendingConnection(identity.AccountId);
                connectionIdentities.Remove(clientId);
            }
            if (!networkManager.IsHost && clientId == networkManager.LocalClientId)
            {
                ConnectionStatus = OnlineSession
                    ? "连接已丢失，请在 120 秒内重新连接"
                    : "连接已断开，请返回主菜单或重试";
            }
        }

        private void OnDestroy()
        {
            if (networkManager != null)
            {
                networkManager.OnClientConnectedCallback -= OnClientConnected;
                networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            }
            if (projectilePool != null) projectilePool.Dispose();
        }
    }
}
