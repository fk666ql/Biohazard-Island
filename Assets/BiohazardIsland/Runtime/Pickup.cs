using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace BiohazardIsland
{
    /// <summary>服务器控制的掉落物，实现磁吸、经验共享、样本、治疗和到期回收。</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class Pickup : NetworkBehaviour
    {
        public static readonly List<Pickup> All = new List<Pickup>();
        public readonly NetworkVariable<int> KindNet = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> ValueNet = new NetworkVariable<int>(1);

        private float lifetime = 28f;
        private float age;

        public PickupKind Kind => (PickupKind)KindNet.Value;

        public void Configure(PickupKind kind, int value)
        {
            KindNet.Value = (int)kind;
            ValueNet.Value = value;
        }

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) All.Add(this);
            KindNet.OnValueChanged += OnKindChanged;
            ApplyVisual();
            age = 0f;
        }

        public override void OnNetworkDespawn()
        {
            KindNet.OnValueChanged -= OnKindChanged;
            All.Remove(this);
        }

        private void OnKindChanged(int previous, int current)
        {
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            GetComponent<SpriteRenderer>().sprite = ArtFactory.Pickup(Kind);
        }

        private void Update()
        {
            age += Time.deltaTime;
            var renderer = GetComponent<SpriteRenderer>();
            renderer.color = new Color(1f, 1f, 1f, lifetime < 4f ? Mathf.PingPong(Time.time * 5f, 0.7f) + 0.25f : 1f);
            renderer.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(age * 4f) * 7f);

            if (!IsServer || !IsSpawned)
            {
                return;
            }
            lifetime -= Time.deltaTime;
            if (lifetime <= 0f)
            {
                NetworkObject.Despawn(true);
                return;
            }

            Survivor nearest = null;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                Survivor player = Survivor.Players[i];
                if (player == null || !player.IsSpawned || !player.AliveNet.Value) continue;
                float distance = Vector2.Distance(transform.position, player.transform.position);
                if (distance < nearestDistance && distance <= player.MagnetRadius)
                {
                    nearest = player;
                    nearestDistance = distance;
                }
            }

            if (nearest != null)
            {
                float pullSpeed = Mathf.Lerp(4f, 14f, 1f - nearestDistance / Mathf.Max(0.1f, nearest.MagnetRadius));
                transform.position = Vector2.MoveTowards(transform.position, nearest.transform.position, pullSpeed * Time.deltaTime);
                if (nearestDistance <= 0.58f)
                {
                    Collect(nearest);
                }
            }
        }

        /// <summary>服务器执行拾取结算并立即回收对象，客户端不会自行增加经验或资源。</summary>
        private void Collect(Survivor player)
        {
            switch (Kind)
            {
                case PickupKind.Xp:
                    player.AddXp(ValueNet.Value);
                    if (Survivor.Players.Count > 1)
                    {
                        int shared = Balance.CoopSharedXp(ValueNet.Value);
                        for (int i = 0; i < Survivor.Players.Count; i++)
                        {
                            Survivor teammate = Survivor.Players[i];
                            if (teammate != null && teammate != player && teammate.IsSpawned) teammate.AddXp(shared);
                        }
                    }
                    break;
                case PickupKind.Sample:
                    player.AddSamples(ValueNet.Value);
                    break;
                case PickupKind.Medkit:
                    player.Heal(ValueNet.Value);
                    break;
            }
            PlayPickupClientRpc(new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { player.OwnerClientId } }
            });
            NetworkObject.Despawn(true);
        }

        [ClientRpc]
        private void PlayPickupClientRpc(ClientRpcParams parameters = default)
        {
            SoundFx.Play("pickup", 0.13f);
        }
    }
}
