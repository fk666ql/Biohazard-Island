using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace BiohazardIsland
{
    /// <summary>
    /// 服务器权威弹丸。客户端只显示同步后的方向和武器外观；
    /// 移动、命中、穿透次数和伤害均在服务器结算。
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class Projectile : NetworkBehaviour
    {
        public static readonly List<Projectile> All = new List<Projectile>();

        public readonly NetworkVariable<int> TeamNet = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> WeaponNet = new NetworkVariable<int>(0);
        public readonly NetworkVariable<Vector2> DirectionNet = new NetworkVariable<Vector2>(Vector2.right);

        private float speed;
        private float damage;
        private int pierce;
        private float lifetime;
        private ulong attackerClientId;
        // 记录已经命中的网络对象，穿透弹在同一生命周期内不会对同一目标重复结算。
        private readonly HashSet<ulong> hitTargets = new HashSet<ulong>();

        public void Configure(int team, Vector2 direction, float projectileSpeed, float hitDamage, int piercing, ulong ownerClientId, int weaponId)
        {
            hitTargets.Clear();
            WeaponNet.Value = weaponId;
            TeamNet.Value = team;
            DirectionNet.Value = direction.normalized;
            speed = projectileSpeed;
            damage = hitDamage;
            pierce = piercing;
            attackerClientId = ownerClientId;
            lifetime = team == 0 ? 1.8f : 3.2f;
        }

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) All.Add(this);
            TeamNet.OnValueChanged += OnTeamChanged;
            WeaponNet.OnValueChanged += OnWeaponChanged;
            DirectionNet.OnValueChanged += OnDirectionChanged;
            ApplyVisual();
            if (TeamNet.Value == 0)
            {
                PlayShotFeedback();
            }
        }

        public override void OnNetworkDespawn()
        {
            TeamNet.OnValueChanged -= OnTeamChanged;
            WeaponNet.OnValueChanged -= OnWeaponChanged;
            DirectionNet.OnValueChanged -= OnDirectionChanged;
            All.Remove(this);
        }

        private void OnTeamChanged(int previous, int current)
        {
            ApplyVisual();
            if (current == 0)
            {
                PlayShotFeedback();
            }
        }

        private void OnWeaponChanged(int previous, int current)
        {
            ApplyVisual();
        }

        private void OnDirectionChanged(Vector2 previous, Vector2 current)
        {
            ApplyVisual();
        }

        private void PlayShotFeedback()
        {
            if (TeamNet.Value != 0)
            {
                return;
            }
            WeaponDefinition weapon = Balance.Weapon(WeaponNet.Value);
            SoundFx.Play(weapon.ShotSound, weapon.Id == WeaponId.Scattergun ? 0.075f : 0.06f);
            CombatFx.MuzzleFlash(transform.position, DirectionNet.Value, weapon.ProjectileTint, weapon.ProjectileScale);
        }

        private void ApplyVisual()
        {
            var body = GetComponent<SpriteRenderer>();
            body.sprite = ArtFactory.Projectile(TeamNet.Value, WeaponNet.Value);
            float scale = TeamNet.Value == 0 ? Balance.Weapon(WeaponNet.Value).ProjectileScale : 1f;
            body.transform.localScale = Vector3.one * scale;
            float angle = Mathf.Atan2(DirectionNet.Value.y, DirectionNet.Value.x) * Mathf.Rad2Deg;
            body.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            lifetime -= deltaTime;
            if (lifetime <= 0f)
            {
                NetworkObject.Despawn(true);
                return;
            }

            Vector2 next = (Vector2)transform.position + DirectionNet.Value * speed * deltaTime;
            transform.position = next;
            if (Mathf.Abs(next.x) > Balance.ArenaHalfExtents.x + 1f || Mathf.Abs(next.y) > Balance.ArenaHalfExtents.y + 1f)
            {
                NetworkObject.Despawn(true);
                return;
            }

            if (TeamNet.Value == 0)
            {
                for (int i = 0; i < Enemy.All.Count; i++)
                {
                    Enemy enemy = Enemy.All[i];
                    if (enemy == null || !enemy.IsSpawned || enemy.Health.Value <= 0f || hitTargets.Contains(enemy.NetworkObjectId))
                    {
                        continue;
                    }
                    float radius = enemy.Kind == EnemyKind.Boss ? 1.1f : enemy.Kind == EnemyKind.Brute ? 0.72f : 0.5f;
                    if (Vector2.Distance(next, enemy.transform.position) <= radius)
                    {
                        hitTargets.Add(enemy.NetworkObjectId);
                        enemy.TakeDamage(damage, attackerClientId, DirectionNet.Value);
                        if (pierce > 0)
                        {
                            pierce--;
                        }
                        else
                        {
                            if (IsSpawned) NetworkObject.Despawn(true);
                            return;
                        }
                    }
                }
            }
            else
            {
                for (int i = 0; i < Survivor.Players.Count; i++)
                {
                    Survivor player = Survivor.Players[i];
                    if (player != null && player.IsSpawned && player.AliveNet.Value && Vector2.Distance(next, player.transform.position) <= 0.52f)
                    {
                        player.TakeDamage(damage);
                        if (IsSpawned) NetworkObject.Despawn(true);
                        return;
                    }
                }
            }
        }
    }
}
