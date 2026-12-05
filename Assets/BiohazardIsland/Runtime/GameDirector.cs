using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace BiohazardIsland
{
    /// <summary>
    /// 服务器权威的波次导演：推进整备/战斗/胜负状态，调度刷怪与首领，
    /// 并维护账号座位、断线快照和重连窗口。
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class GameDirector : NetworkBehaviour
    {
        public static GameDirector Instance { get; private set; }
        public GameBootstrap Bootstrap => bootstrap;

        public static readonly Vector2[] HazardCenters =
        {
            new Vector2(-7.2f, 4.1f), new Vector2(6.4f, -3.7f), new Vector2(9.1f, 5.4f)
        };
        public const float HazardRadius = 1.45f;

        public GameObject enemyPrefab;
        public GameObject projectilePrefab;
        public GameObject pickupPrefab;

        public readonly NetworkVariable<int> WaveNet = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> PhaseNet = new NetworkVariable<int>((int)RunPhase.Intermission);
        public readonly NetworkVariable<float> RemainingNet = new NetworkVariable<float>(Balance.IntermissionDuration);

        private float spawnTimer;
        private GameBootstrap bootstrap;
        private float hazardTimer;
        private bool bossAlive;
        private float remaining;
        private float remainingSyncTimer;
        private float lobbyHeartbeatTimer;
        private float dedicatedRestartTimer;
        private readonly HashSet<string> pendingConnections = new HashSet<string>(System.StringComparer.Ordinal);
        private readonly Dictionary<string, ReconnectSeat> reconnectSeats = new Dictionary<string, ReconnectSeat>(System.StringComparer.Ordinal);
        private const float ReconnectWindowSeconds = 120f;

        /// <summary>记录账号对应的原玩家、恢复快照、在线状态和座位过期时间。</summary>
        private sealed class ReconnectSeat
        {
            public Survivor Player;
            public SurvivorSnapshot Snapshot;
            public bool Connected;
            public float ExpiresAt;
        }

        public RunPhase CurrentPhase => (RunPhase)PhaseNet.Value;
        public int CurrentWave => WaveNet.Value;

        private void Awake()
        {
            bootstrap = FindObjectOfType<GameBootstrap>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                BeginIntermission();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>在连接审批阶段预留账号座位，防止同一账号重复接入或超过四人上限。</summary>
        public bool TryReserveConnection(string accountId, out bool reconnect, out string reason)
        {
            PruneReconnectSeats();
            reconnect = false;
            reason = string.Empty;
            if (string.IsNullOrEmpty(accountId) || pendingConnections.Contains(accountId))
            {
                reason = "该账号已有正在处理的连接。";
                return false;
            }
            if (reconnectSeats.TryGetValue(accountId, out ReconnectSeat seat))
            {
                if (seat.Connected)
                {
                    reason = "该账号已在当前远征中。";
                    return false;
                }
                if (Time.realtimeSinceStartup <= seat.ExpiresAt)
                {
                    pendingConnections.Add(accountId);
                    reconnect = true;
                    return true;
                }
                reconnectSeats.Remove(accountId);
            }
            if (Survivor.Players.Count + pendingConnections.Count >= 4)
            {
                reason = "孤岛小队已满员（4 名玩家）。";
                return false;
            }
            pendingConnections.Add(accountId);
            return true;
        }

        public void ReleasePendingConnection(string accountId)
        {
            if (!string.IsNullOrEmpty(accountId)) pendingConnections.Remove(accountId);
        }

        public void RegisterPlayer(Survivor player)
        {
            if (!IsServer || player == null) return;
            string accountId = player.AccountIdNet.Value.ToString();
            pendingConnections.Remove(accountId);
            if (reconnectSeats.TryGetValue(accountId, out ReconnectSeat seat) && !seat.Connected && Time.realtimeSinceStartup <= seat.ExpiresAt)
            {
                seat.Player = player;
                seat.Connected = true;
                player.RestoreSnapshot(seat.Snapshot);
                UnityEngine.Debug.Log("BIOHAZARD_RECONNECT: restored " + player.DisplayNameNet.Value + " wave=" + CurrentWave + " kills=" + player.KillsNet.Value);
            }
            else
            {
                reconnectSeats[accountId] = new ReconnectSeat { Player = player, Connected = true, ExpiresAt = 0f };
            }
        }

        public void PlayerDisconnected(Survivor player)
        {
            if (!IsServer || player == null) return;
            string accountId = player.AccountIdNet.Value.ToString();
            pendingConnections.Remove(accountId);
            if (reconnectSeats.TryGetValue(accountId, out ReconnectSeat seat) && seat.Player == player)
            {
                seat.Snapshot = player.CaptureSnapshot();
                seat.Player = null;
                seat.Connected = false;
                seat.ExpiresAt = Time.realtimeSinceStartup + ReconnectWindowSeconds;
                UnityEngine.Debug.Log("BIOHAZARD_RECONNECT: seat retained for " + player.DisplayNameNet.Value + " seconds=120");
            }
        }

        private void PruneReconnectSeats()
        {
            var expired = new List<string>();
            foreach (var pair in reconnectSeats)
            {
                if (!pair.Value.Connected && Time.realtimeSinceStartup > pair.Value.ExpiresAt) expired.Add(pair.Key);
            }
            for (int i = 0; i < expired.Count; i++) reconnectSeats.Remove(expired[i]);
        }

        private void SetRemaining(float value)
        {
            remaining = Mathf.Max(0f, value);
            RemainingNet.Value = remaining;
            remainingSyncTimer = 0.12f;
        }

        private void Update()
        {
            if (!IsServer) return;
            float deltaTime = Time.deltaTime;
            PruneReconnectSeats();

            if (bootstrap != null && bootstrap.OnlineSession && bootstrap.onlineServices != null)
            {
                lobbyHeartbeatTimer -= deltaTime;
                if (lobbyHeartbeatTimer <= 0f)
                {
                    lobbyHeartbeatTimer = 10f;
                    bootstrap.onlineServices.Heartbeat(Survivor.Players.Count, CurrentWave, CurrentPhase.ToString());
                }
            }

            if (CurrentPhase == RunPhase.Intermission)
            {
                if (Survivor.Players.Count == 0)
                {
                    if (remaining < 2f) SetRemaining(2f);
                    return;
                }
                remaining = Mathf.Max(0f, remaining - deltaTime);
                if (remaining <= 0f) BeginWave(WaveNet.Value + 1);
            }
            else if (CurrentPhase == RunPhase.Combat)
            {
                remaining = Mathf.Max(0f, remaining - deltaTime);
                TickSpawning(deltaTime);
                TickHazards(deltaTime);

                if (Survivor.Players.Count > 0)
                {
                    bool anyAlive = false;
                    for (int i = 0; i < Survivor.Players.Count; i++)
                    {
                        if (Survivor.Players[i] != null && Survivor.Players[i].IsSpawned && Survivor.Players[i].AliveNet.Value)
                        {
                            anyAlive = true;
                            break;
                        }
                    }
                    if (!anyAlive)
                    {
                        EndRun(false);
                        return;
                    }
                }

                if (remaining <= 0f)
                {
                    if (WaveNet.Value >= Balance.FinalWave)
                    {
                        if (!bossAlive) EndRun(true);
                    }
                    else
                    {
                        BeginIntermission();
                    }
                }
            }
            else if (bootstrap != null && bootstrap.IsDedicatedServer)
            {
                dedicatedRestartTimer += deltaTime;
                if (dedicatedRestartTimer >= 20f)
                {
                    dedicatedRestartTimer = 0f;
                    RestartRun();
                }
            }

            remainingSyncTimer -= deltaTime;
            if (remainingSyncTimer <= 0f)
            {
                remainingSyncTimer = 0.12f;
                if (Mathf.Abs(RemainingNet.Value - remaining) > 0.001f) RemainingNet.Value = remaining;
            }
        }

        private void TickSpawning(float deltaTime)
        {
            spawnTimer -= deltaTime;
            if (spawnTimer > 0f || Enemy.All.Count >= Balance.MaxEnemies(WaveNet.Value, Survivor.Players.Count))
            {
                return;
            }

            spawnTimer = Balance.SpawnInterval(WaveNet.Value, Survivor.Players.Count);
            SpawnEnemy(ChooseEnemyKind());
        }

        private EnemyKind ChooseEnemyKind()
        {
            float roll = UnityEngine.Random.value;
            if (WaveNet.Value >= 4 && roll < Mathf.Min(0.16f, 0.045f + WaveNet.Value * 0.012f))
            {
                return EnemyKind.Brute;
            }
            if (WaveNet.Value >= 3 && roll < 0.30f)
            {
                return EnemyKind.Spitter;
            }
            if (WaveNet.Value >= 2 && roll < 0.58f)
            {
                return EnemyKind.Runner;
            }
            return EnemyKind.Shambler;
        }

        private void SpawnEnemy(EnemyKind kind)
        {
            if (enemyPrefab == null)
            {
                return;
            }

            Vector2 center = Vector2.zero;
            var living = new List<Survivor>();
            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                if (Survivor.Players[i] != null && Survivor.Players[i].IsSpawned && Survivor.Players[i].AliveNet.Value)
                {
                    living.Add(Survivor.Players[i]);
                }
            }
            if (living.Count > 0)
            {
                center = living[UnityEngine.Random.Range(0, living.Count)].transform.position;
            }

            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float distance = UnityEngine.Random.Range(8.5f, 12.5f);
            Vector2 position = Balance.ClampToArena(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance, 1f);
            var instance = Instantiate(enemyPrefab, position, Quaternion.identity);
            var enemy = instance.GetComponent<Enemy>();
            instance.GetComponent<NetworkObject>().Spawn(true);
            enemy.Configure(kind, Mathf.Max(1, WaveNet.Value), Mathf.Max(1, Survivor.Players.Count));
            if (kind == EnemyKind.Boss)
            {
                bossAlive = true;
            }
        }

        public void SpawnProjectile(int team, Vector2 position, Vector2 direction, float speed, float damage, int pierce, ulong ownerClientId, int weaponId)
        {
            if (!IsServer || projectilePrefab == null)
            {
                return;
            }
            var instance = Instantiate(projectilePrefab, position, Quaternion.identity);
            instance.GetComponent<NetworkObject>().Spawn(true);
            instance.GetComponent<Projectile>().Configure(team, direction, speed, damage, pierce, ownerClientId, weaponId);
        }

        private void SpawnPickup(PickupKind kind, int value, Vector2 position)
        {
            if (pickupPrefab == null)
            {
                return;
            }
            var instance = Instantiate(pickupPrefab, Balance.ClampToArena(position), Quaternion.identity);
            instance.GetComponent<NetworkObject>().Spawn(true);
            instance.GetComponent<Pickup>().Configure(kind, value);
        }

        public void OnEnemyKilled(Enemy enemy, ulong attackerClientId)
        {
            if (!IsServer || enemy == null)
            {
                return;
            }

            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                if (Survivor.Players[i] != null && Survivor.Players[i].OwnerClientId == attackerClientId)
                {
                    Survivor.Players[i].AddKill();
                    break;
                }
            }

            Vector2 position = enemy.transform.position;
            if (enemy.Kind == EnemyKind.Boss)
            {
                bossAlive = false;
                for (int i = 0; i < 12; i++)
                {
                    Vector2 offset = UnityEngine.Random.insideUnitCircle * 1.6f;
                    SpawnPickup(PickupKind.Xp, 4, position + offset);
                }
                SpawnPickup(PickupKind.Medkit, 45, position + Vector2.up);
                for (int i = 0; i < 5; i++)
                {
                    SpawnPickup(PickupKind.Sample, 5, position + UnityEngine.Random.insideUnitCircle * 1.4f);
                }
                return;
            }

            int xp = enemy.Kind == EnemyKind.Brute ? 4 : enemy.Kind == EnemyKind.Spitter ? 3 : enemy.Kind == EnemyKind.Shambler ? 2 : 1;
            SpawnPickup(PickupKind.Xp, xp, position);
            if (UnityEngine.Random.value < 0.18f)
            {
                SpawnPickup(PickupKind.Sample, 2, position + UnityEngine.Random.insideUnitCircle * 0.35f);
            }
            if (UnityEngine.Random.value < 0.035f)
            {
                SpawnPickup(PickupKind.Medkit, 22, position + UnityEngine.Random.insideUnitCircle * 0.35f);
            }
        }

        private void TickHazards(float deltaTime)
        {
            hazardTimer -= deltaTime;
            if (hazardTimer > 0f)
            {
                return;
            }
            hazardTimer = 0.8f;
            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                Survivor player = Survivor.Players[i];
                if (player == null || !player.IsSpawned || !player.AliveNet.Value) continue;
                for (int h = 0; h < HazardCenters.Length; h++)
                {
                    if (Vector2.Distance(player.transform.position, HazardCenters[h]) < HazardRadius)
                    {
                        player.TakeDamage(5f + WaveNet.Value * 0.3f);
                        break;
                    }
                }
            }
        }

        private void BeginWave(int wave)
        {
            WaveNet.Value = Mathf.Clamp(wave, 1, Balance.FinalWave);
            PhaseNet.Value = (int)RunPhase.Combat;
            SetRemaining(Balance.WaveDuration + (WaveNet.Value == Balance.FinalWave ? 15f : 0f));
            spawnTimer = 0.45f;
            hazardTimer = 1f;
            bossAlive = false;
            if (WaveNet.Value == 5 || WaveNet.Value == Balance.FinalWave)
            {
                SpawnEnemy(EnemyKind.Boss);
            }
        }

        private void BeginIntermission()
        {
            ClearCombatObjects();
            PhaseNet.Value = (int)RunPhase.Intermission;
            SetRemaining(Balance.IntermissionDuration);
            bossAlive = false;
            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                if (Survivor.Players[i] != null && Survivor.Players[i].IsSpawned)
                {
                    Survivor.Players[i].ReviveBetweenWaves();
                    Survivor.Players[i].PrepareUpgradeOffer();
                }
            }
        }

        private void EndRun(bool victory)
        {
            ClearCombatObjects();
            PhaseNet.Value = victory ? (int)RunPhase.Victory : (int)RunPhase.Defeat;
            SetRemaining(0f);
            bossAlive = false;
        }

        public void RestartRun()
        {
            if (!IsServer)
            {
                return;
            }
            ClearCombatObjects();
            for (int i = Pickup.All.Count - 1; i >= 0; i--)
            {
                if (Pickup.All[i] != null && Pickup.All[i].IsSpawned) Pickup.All[i].NetworkObject.Despawn(true);
            }
            WaveNet.Value = 0;
            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                Survivor player = Survivor.Players[i];
                if (player != null && player.IsSpawned)
                {
                    player.ResetRun();
                    int slot = Mathf.Abs((int)player.OwnerClientId) % 4;
                    Vector2[] points = { new Vector2(-2f, 0f), new Vector2(2f, 0f), new Vector2(0f, 2f), new Vector2(0f, -2f) };
                    player.transform.position = points[slot];
                }
            }
            var disconnected = new List<string>();
            foreach (var pair in reconnectSeats) if (!pair.Value.Connected) disconnected.Add(pair.Key);
            for (int i = 0; i < disconnected.Count; i++) reconnectSeats.Remove(disconnected[i]);
            pendingConnections.Clear();
            BeginIntermission();
        }

        private void ClearCombatObjects()
        {
            for (int i = Enemy.All.Count - 1; i >= 0; i--)
            {
                if (Enemy.All[i] != null && Enemy.All[i].IsSpawned) Enemy.All[i].NetworkObject.Despawn(true);
            }
            for (int i = Projectile.All.Count - 1; i >= 0; i--)
            {
                if (Projectile.All[i] != null && Projectile.All[i].IsSpawned) Projectile.All[i].NetworkObject.Despawn(true);
            }
        }
    }
}
