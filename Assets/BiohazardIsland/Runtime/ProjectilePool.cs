using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace BiohazardIsland
{
    /// <summary>网络弹丸对象池，通过 Netcode 预制体处理器拦截实例化与回收，降低高频创建开销。</summary>
    public sealed class ProjectilePool : INetworkPrefabInstanceHandler
    {
        private readonly GameObject prefab;
        private readonly Stack<NetworkObject> available = new Stack<NetworkObject>();
        private readonly List<NetworkObject> instances = new List<NetworkObject>();
        public int CreatedCount { get; private set; }
        public int ReusedCount { get; private set; }

        public ProjectilePool(GameObject projectilePrefab, int prewarm)
        {
            prefab = projectilePrefab;
            for (int i = 0; i < prewarm; i++) available.Push(CreateInstance());
        }

        private NetworkObject CreateInstance()
        {
            // 所有 NetworkObject 保持无父节点，避免触发 Netcode 对客户端与服务器任意重设父节点的限制。
            var instance = Object.Instantiate(prefab);
            instance.name = "Pooled Projectile";
            instance.SetActive(false);
            CreatedCount++;
            NetworkObject networkObject = instance.GetComponent<NetworkObject>();
            instances.Add(networkObject);
            return networkObject;
        }

        public NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation)
        {
            bool reused = available.Count > 0;
            NetworkObject instance = reused ? available.Pop() : CreateInstance();
            if (reused) ReusedCount++;
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.gameObject.SetActive(true);
            return instance;
        }

        public void Destroy(NetworkObject networkObject)
        {
            if (networkObject == null) return;
            networkObject.gameObject.SetActive(false);
            available.Push(networkObject);
        }

        public void Dispose()
        {
            available.Clear();
            for (int i = 0; i < instances.Count; i++) if (instances[i] != null) Object.Destroy(instances[i].gameObject);
            instances.Clear();
        }
    }
}
