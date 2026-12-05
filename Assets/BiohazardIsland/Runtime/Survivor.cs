using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace BiohazardIsland
{
    /// <summary>
    /// 玩家战斗实体。所有者客户端提交移动输入，服务器负责伤害、成长、武器和救援结算；
    /// 网络变量同步给其他客户端用于画面与 HUD。
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed partial class Survivor : NetworkBehaviour
    {
        public static readonly List<Survivor> Players = new List<Survivor>();
        public static Survivor Local { get; private set; }

        public readonly NetworkVariable<float> Health = new NetworkVariable<float>(100f);
        public readonly NetworkVariable<float> MaxHealth = new NetworkVariable<float>(100f);
        public readonly NetworkVariable<int> LevelNet = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> XpNet = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> NextXpNet = new NetworkVariable<int>(10);
        public readonly NetworkVariable<int> SamplesNet = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> KillsNet = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> PendingUpgradesNet = new NetworkVariable<int>(0);
        public readonly NetworkVariable<bool> AliveNet = new NetworkVariable<bool>(true);
        public readonly NetworkVariable<float> DownedRemaining = new NetworkVariable<float>(0f);
        public readonly NetworkVariable<float> ReviveProgress = new NetworkVariable<float>(0f);
        public readonly NetworkVariable<int> Offer0 = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<int> Offer1 = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<int> Offer2 = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<bool> FlipX = new NetworkVariable<bool>(false);
        public readonly NetworkVariable<int> WeaponNet = new NetworkVariable<int>((int)WeaponId.Rifle);
        /// <summary>每个升级的当前层数打包成一个值（4 bit / 项），供 HUD 显示「层数 / 上限」。</summary>
        public readonly NetworkVariable<long> UpgradeLevelsNet = new NetworkVariable<long>(0L);
        public readonly NetworkVariable<FixedString64Bytes> AccountIdNet = new NetworkVariable<FixedString64Bytes>(new FixedString64Bytes(string.Empty));
        public readonly NetworkVariable<FixedString64Bytes> DisplayNameNet = new NetworkVariable<FixedString64Bytes>(new FixedString64Bytes("幸存者"));

        // 移动输入采用所有者写、所有人读；服务器只使用输入结果，不写远程玩家的该字段。
        private readonly NetworkVariable<Vector2> moveInput = new NetworkVariable<Vector2>(
            Vector2.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private SpriteRenderer body;
        private Vector2 lastSentInput;
        private float fireTimer;
        private float downedRemaining;
        private float downedSyncTimer;
        private float invulnerableTimer;
        private int[] stacks = new int[Balance.Upgrades.Length];

        private float weaponDamage;
        private float fireInterval;
        private float moveSpeed;
        private float targetingRange;
        private float projectileVelocity;
        private float regeneration;
        private float criticalChance;
        private int projectileCount;
        private int pierce;
        private int armor;
        private float magnetRadius;

        public float MagnetRadius => magnetRadius;
        public bool IsAlive => AliveNet.Value;
        public int OfferCount => PendingUpgradesNet.Value;
        public int WeaponIndex => WeaponNet.Value;
        public int UpgradeLevel(int upgradeId) => Balance.UnpackStack(UpgradeLevelsNet.Value, upgradeId);

        public override void OnNetworkSpawn()
        {
            body = GetComponent<SpriteRenderer>();
            body.sprite = ArtFactory.Survivor((int)OwnerClientId);
            if (!Players.Contains(this))
            {
                Players.Add(this);
            }
            if (IsOwner)
            {
                Local = this;
                InitializeBot();
            }

            if (IsServer)
            {
                int slot = Mathf.Abs((int)OwnerClientId) % 4;
                Vector2[] spawnPoints = { new Vector2(-2f, 0f), new Vector2(2f, 0f), new Vector2(0f, 2f), new Vector2(0f, -2f) };
                transform.position = spawnPoints[slot];
                ResetRun();
                GameBootstrap app = GameDirector.Instance != null ? GameDirector.Instance.Bootstrap : FindObjectOfType<GameBootstrap>();
                if (app != null)
                {
                    GameBootstrap.ConnectionIdentity identity;
                    if (!app.IdentityForClient(OwnerClientId, out identity))
                    {
                        identity = new GameBootstrap.ConnectionIdentity
                        {
                            AccountId = app.OnlineSession ? app.SessionAccountId : "local-" + OwnerClientId,
                            DisplayName = app.OnlineSession ? app.SessionDisplayName : "幸存者"
                        };
                    }
                    AccountIdNet.Value = new FixedString64Bytes(identity.AccountId ?? string.Empty);
                    DisplayNameNet.Value = new FixedString64Bytes(string.IsNullOrWhiteSpace(identity.DisplayName) ? "幸存者" : identity.DisplayName);
                }
                if (GameDirector.Instance != null) GameDirector.Instance.RegisterPlayer(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && GameDirector.Instance != null) GameDirector.Instance.PlayerDisconnected(this);
            Players.Remove(this);
            if (Local == this)
            {
                Local = null;
            }
        }

        private void Update()
        {
            if (body == null)
            {
                return;
            }

            if (IsOwner && NetworkManager != null && NetworkManager.IsConnectedClient)
            {
                Vector2 keyboard = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                Vector2 touch = TouchJoystick.Value;
                Vector2 input = !AliveNet.Value ? Vector2.zero : botMode ? BotMovement() : touch.sqrMagnitude > 0.001f ? touch : keyboard;
                input = Vector2.ClampMagnitude(input, 1f);
                if (botMode) TickBotActions();
                if ((input - lastSentInput).sqrMagnitude > 0.001f)
                {
                    moveInput.Value = input;
                    lastSentInput = input;
                }
            }

            if (IsServer)
            {
                ServerTick(Time.deltaTime);
            }

            float alpha = AliveNet.Value ? 1f : 0.38f;
            if (invulnerableTimer > 0f && Mathf.Repeat(Time.time, 0.12f) < 0.05f)
            {
                alpha *= 0.45f;
            }
            body.color = new Color(1f, 1f, 1f, alpha);
            body.flipX = FlipX.Value;
        }

        private void ServerTick(float deltaTime)
        {
            invulnerableTimer = Mathf.Max(0f, invulnerableTimer - deltaTime);
            var director = GameDirector.Instance;
            bool canMove = director == null || director.CurrentPhase == RunPhase.Intermission || director.CurrentPhase == RunPhase.Combat;

            if (AliveNet.Value)
            {
                if (canMove)
                {
                    Vector2 next = (Vector2)transform.position + moveInput.Value * moveSpeed * deltaTime;
                    transform.position = Balance.ClampToArena(next);
                    if (Mathf.Abs(moveInput.Value.x) > 0.05f)
                    {
                        FlipX.Value = moveInput.Value.x < 0f;
                    }
                }

                if (director != null && director.CurrentPhase == RunPhase.Combat)
                {
                    if (regeneration > 0f && Health.Value > 0f)
                    {
                        Health.Value = Mathf.Min(MaxHealth.Value, Health.Value + regeneration * deltaTime);
                    }
                    fireTimer -= deltaTime;
                    if (fireTimer <= 0f)
                    {
                        TryFire();
                    }
                }
            }
            else if (director != null && director.CurrentPhase == RunPhase.Combat)
            {
                TickDowned(deltaTime);
            }
        }

        private void SetDownedRemaining(float value)
        {
            downedRemaining = Mathf.Max(0f, value);
            downedSyncTimer = 0.12f;
            DownedRemaining.Value = downedRemaining;
        }

        private void TickDowned(float deltaTime)
        {
            if (downedRemaining > 0f)
            {
                downedRemaining = Mathf.Max(0f, downedRemaining - deltaTime);
                downedSyncTimer -= deltaTime;
                if (downedSyncTimer <= 0f)
                {
                    downedSyncTimer = 0.12f;
                    DownedRemaining.Value = downedRemaining;
                }
            }

            if (downedRemaining <= 0f)
            {
                ReviveProgress.Value = 0f;
                return;
            }

            float reviveRate = 0f;
            for (int i = 0; i < Players.Count; i++)
            {
                Survivor other = Players[i];
                if (other != null && other != this && other.IsSpawned && other.AliveNet.Value &&
                    Vector2.Distance(other.transform.position, transform.position) <= 1.55f)
                {
                    reviveRate = Mathf.Max(reviveRate, Balance.ReviveSpeedMultiplier(other.stacks[(int)UpgradeId.FieldMedic]));
                }
            }

            ReviveProgress.Value = reviveRate > 0f
                ? Mathf.Min(2f, ReviveProgress.Value + deltaTime * reviveRate)
                : Mathf.Max(0f, ReviveProgress.Value - deltaTime * 0.6f);

            if (ReviveProgress.Value >= 2f)
            {
                Revive(0.4f);
            }
        }

        private void TryFire()
        {
            var director = GameDirector.Instance;
            if (director == null)
            {
                fireTimer = 0.2f;
                return;
            }

            Enemy target = null;
            float bestDistance = targetingRange * targetingRange;
            int bestPriority = -1;
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy candidate = Enemy.All[i];
                if (candidate == null || !candidate.IsSpawned || candidate.Health.Value <= 0f)
                {
                    continue;
                }
                float distance = ((Vector2)candidate.transform.position - (Vector2)transform.position).sqrMagnitude;
                int priority = Balance.AutoTargetPriority(candidate.Kind);
                if (distance <= targetingRange * targetingRange &&
                    (priority > bestPriority || priority == bestPriority && distance < bestDistance))
                {
                    bestDistance = distance;
                    bestPriority = priority;
                    target = candidate;
                }
            }

            if (target == null)
            {
                fireTimer = 0.12f;
                return;
            }

            Vector2 offset = (Vector2)target.transform.position - (Vector2)transform.position;
            Vector2 direction = offset.normalized;
            // 按到目标的距离结算伤害倍率（霰弹枪远距衰减 / 长枪贴脸略降）
            float falloff = Balance.WeaponDamageScaleAtDistance(WeaponNet.Value, offset.magnitude, targetingRange);
            int count = Mathf.Max(1, projectileCount);
            float spreadStep = Balance.Weapon(WeaponNet.Value).Spread;
            for (int i = 0; i < count; i++)
            {
                float spread = (i - (count - 1) * 0.5f) * spreadStep;
                Vector2 shotDirection = Quaternion.Euler(0f, 0f, spread) * direction;
                bool critical = UnityEngine.Random.value < criticalChance;
                float damage = weaponDamage * falloff * (critical ? 2f : 1f) * Balance.EliteDamageMultiplier(stacks[(int)UpgradeId.EliteHunter], target.Kind);
                director.SpawnProjectile(0, (Vector2)transform.position + shotDirection * 0.58f, shotDirection,
                    projectileVelocity, damage, pierce, OwnerClientId, WeaponNet.Value);
            }
            fireTimer = fireInterval * Balance.AdrenalineIntervalMultiplier(stacks[(int)UpgradeId.Adrenaline], Health.Value / Mathf.Max(1f, MaxHealth.Value));
        }

        public void TakeDamage(float rawDamage)
        {
            if (!IsServer || !AliveNet.Value || invulnerableTimer > 0f || Health.Value <= 0f)
            {
                return;
            }
            if (GameDirector.Instance != null && GameDirector.Instance.CurrentPhase != RunPhase.Combat)
            {
                return;
            }

            float damage = rawDamage * (100f / (100f + armor * 8f));
            Health.Value = Mathf.Max(0f, Health.Value - damage);
            invulnerableTimer = 0.32f;
            if (Health.Value <= 0f)
            {
                AliveNet.Value = false;
                SetDownedRemaining(12f);
                ReviveProgress.Value = 0f;
                // moveInput 只允许所有者客户端写入；倒地后由所有者自行提交零输入，
                // 服务器不得写入远程客户端的输入变量。
            }
        }

        public void Heal(float amount)
        {
            if (IsServer && AliveNet.Value)
            {
                Health.Value = Mathf.Min(MaxHealth.Value, Health.Value + amount * Balance.HealingMultiplier(stacks[(int)UpgradeId.FieldMedic]));
            }
        }

        public void AddXp(int amount)
        {
            if (!IsServer || amount <= 0)
            {
                return;
            }
            XpNet.Value += amount;
            while (XpNet.Value >= NextXpNet.Value)
            {
                XpNet.Value -= NextXpNet.Value;
                LevelNet.Value++;
                PendingUpgradesNet.Value++;
                NextXpNet.Value = Balance.XpForLevel(LevelNet.Value);
            }
        }

        public void AddKill()
        {
            if (IsServer)
            {
                KillsNet.Value++;
                SamplesNet.Value += Balance.SamplesPerKill(stacks[(int)UpgradeId.Scavenger]);
            }
        }

        public void AddSamples(int amount)
        {
            if (IsServer)
            {
                SamplesNet.Value += Mathf.Max(0, amount);
            }
        }

        public void ReviveBetweenWaves()
        {
            if (!IsServer)
            {
                return;
            }
            if (!AliveNet.Value)
            {
                Revive(0.55f);
            }
            else
            {
                Health.Value = Mathf.Min(MaxHealth.Value, Health.Value + MaxHealth.Value * 0.2f * Balance.HealingMultiplier(stacks[(int)UpgradeId.FieldMedic]));
            }
            SetDownedRemaining(0f);
            ReviveProgress.Value = 0f;
            invulnerableTimer = 1f;
        }

        private void Revive(float healthFraction)
        {
            AliveNet.Value = true;
            Health.Value = Mathf.Max(1f, MaxHealth.Value * healthFraction);
            SetDownedRemaining(0f);
            ReviveProgress.Value = 0f;
            invulnerableTimer = 1.25f;
        }

        public void PrepareUpgradeOffer()
        {
            if (!IsServer)
            {
                return;
            }
            ClearOffers();
            if (PendingUpgradesNet.Value <= 0)
            {
                return;
            }

            int seed = unchecked(Environment.TickCount * 397 ^ (int)OwnerClientId * 7919 ^ LevelNet.Value * 104729 ^ PendingUpgradesNet.Value);
            int[] choices = Balance.RollChoices(new System.Random(seed), stacks);
            if (choices.Length == 0)
            {
                PendingUpgradesNet.Value = 0;
                return;
            }
            Offer0.Value = choices[0];
            if (choices.Length > 1) Offer1.Value = choices[1];
            if (choices.Length > 2) Offer2.Value = choices[2];
        }

        [ServerRpc]
        public void ChooseUpgradeServerRpc(int slot)
        {
            if (GameDirector.Instance == null || GameDirector.Instance.CurrentPhase != RunPhase.Intermission)
            {
                return;
            }

            int id = slot == 0 ? Offer0.Value : slot == 1 ? Offer1.Value : slot == 2 ? Offer2.Value : -1;
            if (id < 0 || id >= Balance.Upgrades.Length || PendingUpgradesNet.Value <= 0)
            {
                return;
            }

            float oldMax = MaxHealth.Value;
            stacks[id]++;
            RecalculateStats();
            UpgradeLevelsNet.Value = Balance.PackStacks(stacks);
            if (id == (int)UpgradeId.MaxHealth)
            {
                Health.Value = Mathf.Min(MaxHealth.Value, Health.Value + (MaxHealth.Value - oldMax));
            }
            PendingUpgradesNet.Value--;
            ClearOffers();
            PlayUpgradeClientRpc(new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } }
            });
            if (PendingUpgradesNet.Value > 0)
            {
                PrepareUpgradeOffer();
            }
        }

        [ServerRpc]
        public void ChooseWeaponServerRpc(int weaponId)
        {
            var director = GameDirector.Instance;
            if (director == null || director.CurrentPhase != RunPhase.Intermission || director.CurrentWave != 0)
            {
                return;
            }
            if (weaponId < 0 || weaponId >= Balance.Weapons.Length)
            {
                return;
            }

            WeaponNet.Value = weaponId;
            RecalculateStats();
            PlayUpgradeClientRpc(new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } }
            });
        }

        [ClientRpc]
        private void PlayUpgradeClientRpc(ClientRpcParams parameters = default)
        {
            SoundFx.Play("level", 0.22f);
        }

        private void ClearOffers()
        {
            Offer0.Value = -1;
            Offer1.Value = -1;
            Offer2.Value = -1;
        }

        private void RecalculateStats()
        {
            int weapon = WeaponNet.Value;
            weaponDamage = Balance.WeaponDamage(weapon, stacks[(int)UpgradeId.Damage]);
            fireInterval = Balance.WeaponInterval(weapon, stacks[(int)UpgradeId.FireRate]);
            moveSpeed = 5.2f * (1f + 0.10f * stacks[(int)UpgradeId.MoveSpeed]);
            targetingRange = Balance.WeaponRange(weapon, stacks[(int)UpgradeId.Range]);
            projectileVelocity = Balance.WeaponVelocity(weapon, stacks[(int)UpgradeId.ProjectileSpeed]);
            projectileCount = Balance.WeaponProjectileCount(weapon, stacks[(int)UpgradeId.Multishot]);
            pierce = Balance.WeaponPierce(weapon, stacks[(int)UpgradeId.Pierce]);
            armor = 3 * stacks[(int)UpgradeId.Armor];
            regeneration = 0.8f * stacks[(int)UpgradeId.Regeneration];
            magnetRadius = 2.4f + 1.2f * stacks[(int)UpgradeId.Magnet];
            criticalChance = 0.05f + 0.10f * stacks[(int)UpgradeId.Crit];
            MaxHealth.Value = 100f + 20f * stacks[(int)UpgradeId.MaxHealth];
        }

        public SurvivorSnapshot CaptureSnapshot()
        {
            return new SurvivorSnapshot
            {
                Health = Health.Value, MaxHealth = MaxHealth.Value, Level = LevelNet.Value, Xp = XpNet.Value,
                NextXp = NextXpNet.Value, Samples = SamplesNet.Value, Kills = KillsNet.Value,
                PendingUpgrades = PendingUpgradesNet.Value, Alive = AliveNet.Value, DownedRemaining = downedRemaining,
                Offer0 = Offer0.Value, Offer1 = Offer1.Value, Offer2 = Offer2.Value, Weapon = WeaponNet.Value,
                UpgradeLevels = UpgradeLevelsNet.Value, Position = transform.position, FireTimer = fireTimer
            };
        }

        public void RestoreSnapshot(SurvivorSnapshot snapshot)
        {
            if (!IsServer) return;
            WeaponNet.Value = Mathf.Clamp(snapshot.Weapon, 0, Balance.Weapons.Length - 1);
            UpgradeLevelsNet.Value = snapshot.UpgradeLevels;
            stacks = new int[Balance.Upgrades.Length];
            for (int i = 0; i < stacks.Length; i++) stacks[i] = Balance.UnpackStack(snapshot.UpgradeLevels, i);
            RecalculateStats();
            MaxHealth.Value = snapshot.MaxHealth;
            Health.Value = Mathf.Clamp(snapshot.Health, 0f, MaxHealth.Value);
            LevelNet.Value = Mathf.Max(1, snapshot.Level);
            XpNet.Value = Mathf.Max(0, snapshot.Xp);
            NextXpNet.Value = Mathf.Max(1, snapshot.NextXp);
            SamplesNet.Value = Mathf.Max(0, snapshot.Samples);
            KillsNet.Value = Mathf.Max(0, snapshot.Kills);
            PendingUpgradesNet.Value = Mathf.Max(0, snapshot.PendingUpgrades);
            AliveNet.Value = snapshot.Alive;
            SetDownedRemaining(snapshot.DownedRemaining);
            ReviveProgress.Value = 0f;
            Offer0.Value = snapshot.Offer0;
            Offer1.Value = snapshot.Offer1;
            Offer2.Value = snapshot.Offer2;
            transform.position = Balance.ClampToArena(snapshot.Position);
            fireTimer = Mathf.Max(0.05f, snapshot.FireTimer);
            invulnerableTimer = 2f;
            // 重连所有者从零输入开始，此处不得写入仅允许所有者修改的输入变量。
        }

        public void ResetRun()
        {
            if (!IsServer)
            {
                return;
            }
            stacks = new int[Balance.Upgrades.Length];
            UpgradeLevelsNet.Value = 0L;
            RecalculateStats();
            Health.Value = MaxHealth.Value;
            AliveNet.Value = true;
            LevelNet.Value = 1;
            XpNet.Value = 0;
            NextXpNet.Value = Balance.XpForLevel(1);
            SamplesNet.Value = 0;
            KillsNet.Value = 0;
            PendingUpgradesNet.Value = 0;
            SetDownedRemaining(0f);
            ReviveProgress.Value = 0f;
            fireTimer = 0.45f;
            invulnerableTimer = 1f;
            ClearOffers();
        }
    }
}
