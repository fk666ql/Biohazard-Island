using System;
using UnityEngine;

namespace BiohazardIsland
{
    /// <summary>运行时与 EditMode 测试共用的纯布局规则。</summary>
    public static class DeviceLayout
    {
        public static float CanvasMatch(int width, int height)
        {
            return width >= height ? 1f : 0f;
        }

        public static bool CompactMenu(int width, int height)
        {
            return height > 0 && width >= height && (float)width / height < 1.55f;
        }

        public static Vector2 NormalizeStick(Vector2 local, float radius)
        {
            return radius <= 0.01f ? Vector2.zero : Vector2.ClampMagnitude(local / radius, 1f);
        }
    }

    /// <summary>配置横屏、帧率、移动端质量和触控显示开关。</summary>
    public sealed class PlatformAdaptation : MonoBehaviour
    {
        public static bool TouchControls { get; private set; }

        public void Configure(bool dedicatedServer)
        {
            TouchControls = Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "--touch-controls") >= 0;
            Application.runInBackground = true;
            Application.targetFrameRate = dedicatedServer ? 30 : 60;
            if (Application.isMobilePlatform)
            {
                Screen.autorotateToPortrait = false;
                Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.AutoRotation;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
                QualitySettings.SetQualityLevel(0, true);
                QualitySettings.vSyncCount = 0;
            }
            Debug.Log("BIOHAZARD_PLATFORM: " + Application.platform + " screen=" + Screen.width + "x" + Screen.height +
                " touch=" + TouchControls + " safeArea=" + Screen.safeArea + " targetFps=" + Application.targetFrameRate);
        }
    }

    /// <summary>把 Screen.safeArea 转换为 Canvas 锚点，适配刘海、圆角和系统手势区域。</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaView : MonoBehaviour
    {
        private RectTransform rectTransform;
        private Rect lastSafeArea;
        private Vector2Int lastScreen;

        private void Awake()
        {
            rectTransform = GetComponent<RectTransform>();
            Apply();
        }

        private void Update()
        {
            if (lastSafeArea != Screen.safeArea || lastScreen.x != Screen.width || lastScreen.y != Screen.height) Apply();
        }

        private void Apply()
        {
            if (rectTransform == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = Screen.safeArea;
            rectTransform.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            rectTransform.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            lastSafeArea = safe;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
        }
    }
}
