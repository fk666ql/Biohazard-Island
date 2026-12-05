using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace BiohazardIsland
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class Enemy : NetworkBehaviour
    {
        public static readonly List<Enemy> All = new List<Enemy>();

        public readonly NetworkVariable<int> KindNet = new NetworkVariable<int>(0);
        public readonly NetworkVariable<float> Health = new NetworkVariable<float>(1f);
        public readonly NetworkVariable<float> MaxHealth = new NetworkVariable<float>(1f);

        private SpriteRenderer body;
        private SpriteRenderer healthFill;
        private GameObject healthRoot;
        private float moveSpeed;
        private float attackTimer;
        private float shotTimer;
        private int wave;
        private Vector2 knockback;
        private Vector3 lastPosition;
        private float hitFlashTimer;

        public EnemyKind Kind => (EnemyKind)KindNet.Value;

        public void Configure(EnemyKind kind, int waveNumber, int playerCount)
        {
            if (!IsServer)
            {
                return;
            }
            KindNet.Value = (int)kind;
            wave = waveNumber;
            MaxHealth.Value = Balance.EnemyHealth(kind, waveNumber, playerCount);
            Health.Value = MaxHealth.Value;
            moveSpeed = Balance.EnemySpeed(kind, waveNumber);
            attackTimer = UnityEngine.Random.Range(0.1f, 0.7f);
            shotTimer = UnityEngine.Random.Range(1f, 2f);
        }

        public override void OnNetworkSpawn()
        {
            body = GetComponent<SpriteRenderer>();
            if (!All.Contains(this))
            {
                All.Add(this);
            }
            KindNet.OnValueChanged += OnKindChanged;
            Health.OnValueChanged += OnHealthChanged;
            ApplyVisual();
            CreateHealthBar();
            lastPosition = transform.position;
        }

        public override void OnNetworkDespawn()
        {
            KindNet.OnValueChanged -= OnKindChanged;
            Health.OnValueChanged -= OnHealthChanged;
            All.Remove(this);
        }

        private void OnKindChanged(int previous, int current)
        {
            ApplyVisual();
        }

        // 生命值通过 NetworkVariable 同步，各客户端据此播放本地受击反馈。
        private void OnHealthChanged(float previous, float current)
        {
            if (current >= previous)
            {
                return;
            }
            hitFlashTimer = 0.07f;
            CombatFx.HitFlash(transform.position, ArtFactory.EnemyTint(Kind));
        }

        private void ApplyVisual()
        {
            if (body == null)
            {
                return;
            }
            body.sprite = ArtFactory.Enemy(Kind);
            float scale = Kind == EnemyKind.Boss ? 1.9f : Kind == EnemyKind.Brute ? 1.35f : Kind == EnemyKind.Runner ? 0.86f : 1f;
            transform.localScale = Vector3.one * scale;
        }

        private void CreateHealthBar()
        {
            healthRoot = new GameObject("Health");
            healthRoot.transform.SetParent(transform, false);
            healthRoot.transform.localPosition = new Vector3(0f, 0.73f, 0f);

            var backObject = new GameObject("Back");
            backObject.transform.SetParent(healthRoot.transform, false);
            var back = backObject.AddComponent<SpriteRenderer>();
            back.sprite = ArtFactory.White;
            back.color = new Color(0.03f, 0.06f, 0.08f, 0.9f);
            back.sortingOrder = 19;
            backObject.transform.localScale = new Vector3(0.94f, 0.085f, 1f);

            var fillObject = new GameObject("Fill");
            fillObject.transform.SetParent(healthRoot.transform, false);
            healthFill = fillObject.AddComponent<SpriteRenderer>();
            healthFill.sprite = ArtFactory.White;
            healthFill.color = Kind == EnemyKind.Boss ? new Color(1f, 0.24f, 0.29f) : new Color(0.64f, 0.94f, 0.35f);
            healthFill.sortingOrder = 20;
        }

        private void Update()
        {
            if (IsServer && IsSpawned && Health.Value > 0f)
            {
                ServerTick(Time.deltaTime);
            }

            Vector3 delta = transform.position - lastPosition;
            if (body != null)
            {
                if (Mathf.Abs(delta.x) > 0.0005f)
                {
                    body.flipX = delta.x < 0f;
                }
                if (hitFlashTimer > 0f)
                {
                    hitFlashTimer -= Time.deltaTime;
                    body.color = new Color(1f, 0.55f, 0.55f);
                }
                else
                {
                    body.color = Color.white;
                }
            }
            lastPosition = transform.position;

            if (healthRoot != null)
            {
                float ratio = Mathf.Clamp01(Health.Value / Mathf.Max(1f, MaxHealth.Value));
                healthRoot.SetActive(ratio < 0.999f || Kind == EnemyKind.Boss);
                healthFill.transform.localScale = new Vector3(0.9f * ratio, 0.055f, 1f);
                healthFill.transform.localPosition = new Vector3(-0.45f * (1f - ratio), 0f, 0f);
            }
        }

        private void ServerTick(float deltaTime)
        {
            var director = GameDirector.Instance;
            if (director == null || director.CurrentPhase != RunPhase.Combat)
            {
                return;
            }

            Survivor target = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                Survivor candidate = Survivor.Players[i];
                if (candidate == null || !candidate.IsSpawned || !candidate.AliveNet.Value)
                {
                    continue;
                }
                float distance = ((Vector2)candidate.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    target = candidate;
                }
            }
            if (target == null)
            {
                return;
            }

            attackTimer -= deltaTime;
            shotTimer -= deltaTime;
            Vector2 offset = (Vector2)target.transform.position - (Vector2)transform.position;
            float targetDistance = offset.magnitude;
            Vector2 direction = targetDistance > 0.001f ? offset / targetDistance : Vector2.right;
            Vector2 movement = direction;

            if (Kind == EnemyKind.Spitter)
            {
                if (targetDistance < 4.2f) movement = -direction;
                else if (targetDistance < 6.4f) movement = Vector2.zero;
                if (shotTimer <= 0f && targetDistance < 10f)
                {
                    director.SpawnProjectile(1, (Vector2)transform.position + direction * 0.55f, direction, 7.2f, 11f + wave * 0.6f, 0, 0, 0);
                    shotTimer = Mathf.Max(1.2f, 2.35f - wave * 0.05f);
                }
            }
            else if (Kind == EnemyKind.Boss && shotTimer <= 0f)
            {
                bool enraged = Health.Value <= MaxHealth.Value * 0.5f;
                int bullets = (wave >= Balance.FinalWave ? 12 : 10) + (enraged ? 4 : 0);
                for (int i = 0; i < bullets; i++)
                {
                    Vector2 radial = Quaternion.Euler(0f, 0f, i * 360f / bullets + Time.time * 17f) * Vector2.right;
                    director.SpawnProjectile(1, (Vector2)transform.position + radial * 0.85f, radial, enraged ? 6.6f : 5.8f, 15f + wave * 0.5f, 0, 0, 0);
                }
                director.SpawnProjectile(1, (Vector2)transform.position + direction, direction, 8.5f, 20f, 0, 0, 0);
                shotTimer = enraged ? 2.2f : 3.1f;
            }

            Vector2 next = (Vector2)transform.position + movement * moveSpeed * deltaTime + knockback * deltaTime;
            transform.position = Balance.ClampToArena(next, Kind == EnemyKind.Boss ? 1.1f : 0.55f);
            knockback = Vector2.Lerp(knockback, Vector2.zero, deltaTime * 9f);

            float contactRange = Kind == EnemyKind.Boss ? 1.3f : Kind == EnemyKind.Brute ? 0.88f : 0.65f;
            if (targetDistance <= contactRange && attackTimer <= 0f)
            {
                float damage = Kind == EnemyKind.Boss ? 24f : Kind == EnemyKind.Brute ? 18f : Kind == EnemyKind.Runner ? 7f : 10f;
                target.TakeDamage(damage * (1f + wave * 0.025f));
                attackTimer = Kind == EnemyKind.Runner ? 0.75f : 1.05f;
            }
        }

        public void TakeDamage(float damage, ulong attackerClientId, Vector2 direction)
        {
            if (!IsServer || Health.Value <= 0f || !IsSpawned)
            {
                return;
            }
            Health.Value = Mathf.Max(0f, Health.Value - damage);
            knockback += direction * (Kind == EnemyKind.Boss ? 0.35f : Kind == EnemyKind.Brute ? 0.8f : 1.8f);
            if (Health.Value <= 0f)
            {
                if (GameDirector.Instance != null)
                {
                    GameDirector.Instance.OnEnemyKilled(this, attackerClientId);
                }
                NetworkObject.Despawn(true);
            }
        }
    }
}
