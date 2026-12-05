using UnityEngine;

namespace BiohazardIsland
{
    // 短时特效只负责画面表现，由各客户端本地创建且不参与网络同步，
    // 因此不会占用同步带宽，也不会造成战斗状态不一致。
    public static class CombatFx
    {
        private static float lastFlashTime = -1f;
        private static Vector3 lastFlashPosition = Vector3.positiveInfinity;

        public static void MuzzleFlash(Vector3 position, Vector2 direction, Color color, float scale)
        {
            if (!Application.isPlaying)
            {
                return;
            }
            // 霰弹或齐射会在同一帧、同一位置生成多枚弹丸，整轮射击只保留一次枪口闪光。
            if (Time.time - lastFlashTime < 0.04f && (position - lastFlashPosition).sqrMagnitude < 0.04f)
            {
                return;
            }
            lastFlashTime = Time.time;
            lastFlashPosition = position;

            var host = new GameObject("MuzzleFlash");
            host.transform.position = position;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            host.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            var sprite = host.AddComponent<SpriteRenderer>();
            sprite.sprite = ArtFactory.White;
            sprite.color = new Color(color.r, color.g, color.b, 0.95f);
            sprite.sortingOrder = 15;
            host.transform.localScale = new Vector3(0.62f * scale, 0.26f * scale, 1f);
            var fade = host.AddComponent<FlashFade>();
            fade.Lifetime = 0.09f;
            fade.Grow = 0.9f;
        }

        public static void HitFlash(Vector3 position, Color color)
        {
            if (!Application.isPlaying)
            {
                return;
            }
            var host = new GameObject("HitFlash");
            host.transform.position = position;
            var sprite = host.AddComponent<SpriteRenderer>();
            sprite.sprite = ArtFactory.White;
            sprite.color = new Color(color.r, color.g, color.b, 0.7f);
            sprite.sortingOrder = 16;
            host.transform.localScale = new Vector3(0.32f, 0.32f, 1f);
            var fade = host.AddComponent<FlashFade>();
            fade.Lifetime = 0.13f;
            fade.Grow = 2.2f;
        }
    }

    /// <summary>按归一化生命周期扩大并淡出本地闪光，结束后自动销毁。</summary>
    public sealed class FlashFade : MonoBehaviour
    {
        public float Lifetime = 0.1f;
        public float Grow = 1f;

        private SpriteRenderer sprite;
        private float elapsed;
        private Vector3 startScale;
        private Color startColor;

        private void Awake()
        {
            sprite = GetComponent<SpriteRenderer>();
            startScale = transform.localScale;
            startColor = sprite.color;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, Lifetime));
            transform.localScale = startScale * Mathf.Lerp(1f, Grow, t);
            sprite.color = new Color(startColor.r, startColor.g, startColor.b, startColor.a * (1f - t));
            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }
    }
}
