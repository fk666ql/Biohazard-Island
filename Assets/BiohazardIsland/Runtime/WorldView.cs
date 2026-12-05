using UnityEngine;

namespace BiohazardIsland
{
    /// <summary>
    /// 保存静态岛屿层级的场景组件。层级由编辑器生成并写入 Main.unity，
    /// 播放时只重新绑定程序生成的精灵，不创建场景对象。
    /// </summary>
    public sealed class WorldView : MonoBehaviour
    {
        private void Awake()
        {
            RefreshSerializedArt();
        }

        /// <summary>供编辑器场景构建器生成完整的静态岛屿层级。</summary>
        public void BuildStaticWorld()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }

            CreateSprite("Ocean", ArtFactory.White, Vector3.zero, new Vector3(70f, 50f, 1f), new Color(0.018f, 0.055f, 0.075f), -100);
            CreateSprite("QuarantineIsland", ArtFactory.Arena, Vector3.zero, Vector3.one, Color.white, -50);

            for (int i = 0; i < GameDirector.HazardCenters.Length; i++)
            {
                CreateSprite("AcidPool_" + i, ArtFactory.Hazard, GameDirector.HazardCenters[i],
                    Vector3.one * GameDirector.HazardRadius, Color.white, -40);
            }

            // 固定随机种子保证每次重建得到相同装饰布局，避免编辑器保存后场景发生变化。
            var random = new System.Random(4107);
            for (int i = 0; i < 85; i++)
            {
                float x = (float)random.NextDouble() * 30f - 15f;
                float y = (float)random.NextDouble() * 20f - 10f;
                bool nearHazard = false;
                for (int h = 0; h < GameDirector.HazardCenters.Length; h++)
                {
                    if (Vector2.Distance(new Vector2(x, y), GameDirector.HazardCenters[h]) < 2f) nearHazard = true;
                }
                if (nearHazard || Mathf.Abs(x) < 3f && Mathf.Abs(y) < 3f) continue;
                var color = random.Next(3) == 0 ? new Color(0.20f, 0.33f, 0.28f, 0.65f) : new Color(0.12f, 0.25f, 0.25f, 0.7f);
                var decor = CreateSprite("Debris_" + i, ArtFactory.White, new Vector3(x, y, 0f),
                    new Vector3(0.05f + (float)random.NextDouble() * 0.12f, 0.04f, 1f), color, -30);
                decor.transform.rotation = Quaternion.Euler(0f, 0f, (float)random.NextDouble() * 180f);
            }

            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI * 2f / 16f;
                Vector3 position = new Vector3(Mathf.Cos(angle) * 16.3f, Mathf.Sin(angle) * 11.3f, 0f);
                CreateSprite("PerimeterLight_" + i, ArtFactory.White, position, new Vector3(0.11f, 0.11f, 1f),
                    i % 2 == 0 ? new Color(0.69f, 0.87f, 0.27f) : new Color(0.15f, 0.27f, 0.28f), -20);
            }
            RefreshSerializedArt();
        }

        /// <summary>程序精灵不是独立资产，播放时按节点名称恢复到序列化渲染器上。</summary>
        private void RefreshSerializedArt()
        {
            SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer renderer = renderers[i];
                if (renderer.name.StartsWith("QuarantineIsland")) renderer.sprite = ArtFactory.Arena;
                else if (renderer.name.StartsWith("AcidPool")) renderer.sprite = ArtFactory.Hazard;
                else renderer.sprite = ArtFactory.White;
            }
        }

        private SpriteRenderer CreateSprite(string name, Sprite sprite, Vector3 position, Vector3 scale, Color color, int sortingOrder)
        {
            var instance = new GameObject(name);
            instance.transform.SetParent(transform, false);
            instance.transform.localPosition = position;
            instance.transform.localScale = scale;
            var renderer = instance.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }
    }

    /// <summary>以指数平滑跟随本地玩家；未生成玩家时保持岛屿全景。</summary>
    public sealed class CameraRig : MonoBehaviour
    {
        private Camera attachedCamera;

        private void Awake()
        {
            attachedCamera = GetComponent<Camera>();
            attachedCamera.orthographic = true;
            attachedCamera.orthographicSize = 8.2f;
            attachedCamera.backgroundColor = new Color(0.018f, 0.055f, 0.075f);
            transform.position = new Vector3(0f, 0f, -10f);
        }

        private void LateUpdate()
        {
            Vector3 target = Vector3.zero;
            if (Survivor.Local != null && Survivor.Local.IsSpawned)
            {
                target = Survivor.Local.transform.position;
            }
            target.z = -10f;
            float blend = 1f - Mathf.Exp(-8f * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, target, blend);
        }
    }
}
