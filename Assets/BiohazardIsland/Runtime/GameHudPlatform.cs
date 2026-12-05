using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BiohazardIsland
{
    public sealed partial class GameHud
    {
        [SerializeField] private CanvasScaler canvasScaler;
        [SerializeField] private GameObject touchControlsRoot;
        [SerializeField] private Image joystickBaseImage;
        [SerializeField] private Image joystickKnobImage;
        private Vector2Int lastLayoutScreen;
        private RectTransform menuCardRect;
        private Vector2 menuCardBasePosition;
        private readonly List<KeyValuePair<RectTransform, Vector2>> responsiveMenuElements = new List<KeyValuePair<RectTransform, Vector2>>();

        private void CaptureResponsiveMenu()
        {
            responsiveMenuElements.Clear();
            foreach (Transform child in menuRoot.transform)
            {
                RectTransform rect = child as RectTransform;
                if (rect == null) continue;
                if (child.name == "Card")
                {
                    menuCardRect = rect;
                    menuCardBasePosition = rect.anchoredPosition;
                }
                else if (rect.anchorMin == new Vector2(0.5f, 0.5f) && rect.anchoredPosition.x < -20f)
                {
                    responsiveMenuElements.Add(new KeyValuePair<RectTransform, Vector2>(rect, rect.anchoredPosition));
                }
            }
        }

        private void UpdateDeviceLayout()
        {
            if (Screen.width <= 0 || Screen.height <= 0 || lastLayoutScreen.x == Screen.width && lastLayoutScreen.y == Screen.height) return;
            lastLayoutScreen = new Vector2Int(Screen.width, Screen.height);
            if (canvasScaler != null) canvasScaler.matchWidthOrHeight = DeviceLayout.CanvasMatch(Screen.width, Screen.height);
            bool compact = DeviceLayout.CompactMenu(Screen.width, Screen.height);
            if (menuCardRect != null) menuCardRect.anchoredPosition = menuCardBasePosition + (compact ? new Vector2(-110f, 0f) : Vector2.zero);
            for (int i = 0; i < responsiveMenuElements.Count; i++)
            {
                RectTransform rect = responsiveMenuElements[i].Key;
                Vector2 basePosition = responsiveMenuElements[i].Value;
                if (rect == null) continue;
                rect.anchoredPosition = basePosition + (compact ? new Vector2(110f, 0f) : Vector2.zero);
                rect.gameObject.SetActive(!(compact && basePosition.x < -700f));
            }
        }

        /// <summary>根据实际平台恢复编辑器保存的桌面布局，并重新绑定程序生成的 UI 精灵。</summary>
        private void RestorePlatformControls()
        {
            if (touchControlsRoot != null) touchControlsRoot.SetActive(PlatformAdaptation.TouchControls);
            if (statusRoot != null) statusRoot.anchoredPosition = PlatformAdaptation.TouchControls ? new Vector2(285f, 0f) : Vector2.zero;
            if (menuControlsText != null)
            {
                menuControlsText.text = PlatformAdaptation.TouchControls
                    ? "左侧虚拟摇杆  移动\n武器自动射击  ·  靠近倒地队友即可救援"
                    : "WASD / 方向键  移动\n武器自动射击  ·  靠近倒地队友即可救援";
            }
            if (hudControlsText != null)
            {
                hudControlsText.text = PlatformAdaptation.TouchControls
                    ? "左侧虚拟摇杆  移动\n靠近倒地队友即可救援"
                    : "WASD / 方向键  移动\n靠近倒地队友即可救援";
            }
            if (healthFill != null) healthFill.sprite = ArtFactory.White;
            if (xpFill != null) xpFill.sprite = ArtFactory.White;
            if (joystickBaseImage != null) joystickBaseImage.sprite = ArtFactory.JoystickBase;
            if (joystickKnobImage != null)
            {
                joystickKnobImage.sprite = ArtFactory.JoystickKnob;
                TouchJoystick joystick = joystickKnobImage.GetComponentInParent<TouchJoystick>();
                if (joystick != null) joystick.Initialize((RectTransform)joystickKnobImage.transform);
            }
            for (int i = 0; i < upgradeIcons.Length; i++)
            {
                if (upgradeIcons[i] != null) upgradeIcons[i].sprite = ArtFactory.UpgradeIcon(UpgradeId.Damage);
            }
        }

        private void BuildTouchControls(Transform parent)
        {
            touchControlsRoot = FixedPanel("TouchMovement", parent, Vector2.zero, new Vector2(30f, 30f), new Vector2(250f, 250f), Color.white);
            joystickBaseImage = touchControlsRoot.GetComponent<Image>();
            joystickBaseImage.sprite = ArtFactory.JoystickBase;
            joystickBaseImage.preserveAspect = true;
            joystickBaseImage.raycastTarget = true;
            GameObject knob = FixedPanel("Knob", touchControlsRoot.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f), Color.white);
            joystickKnobImage = knob.GetComponent<Image>();
            joystickKnobImage.sprite = ArtFactory.JoystickKnob;
            joystickKnobImage.preserveAspect = true;
            joystickKnobImage.raycastTarget = false;
            MakeText("MoveHint", touchControlsRoot.transform, "MOVE", 13, Muted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -82f), new Vector2(100f, 24f));
            TouchJoystick joystick = touchControlsRoot.AddComponent<TouchJoystick>();
            joystick.Initialize((RectTransform)knob.transform);
            touchControlsRoot.SetActive(PlatformAdaptation.TouchControls);
        }
    }
}
