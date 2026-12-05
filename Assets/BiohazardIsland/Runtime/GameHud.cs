using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BiohazardIsland
{
    /// <summary>
    /// 序列化界面层级的运行时绑定器。静态 Canvas 与面板由编辑器写入场景，
    /// 此处只恢复交互事件，并按网络状态更新文字、条图和面板可见性。
    /// </summary>
    public sealed partial class GameHud : MonoBehaviour
    {
        private static readonly Color Deep = new Color(0.018f, 0.045f, 0.063f, 0.97f);
        private static readonly Color Panel = new Color(0.035f, 0.085f, 0.105f, 0.96f);
        private static readonly Color Mint = new Color(0.36f, 0.94f, 0.80f);
        private static readonly Color Acid = new Color(0.76f, 0.93f, 0.32f);
        private static readonly Color Muted = new Color(0.55f, 0.68f, 0.70f);
        private static readonly Color Warning = new Color(1f, 0.34f, 0.37f);

        private GameBootstrap app;
        private GameDirector director;
        private Font font;
        [SerializeField] private GameObject menuRoot;
        [SerializeField] private GameObject joinPanel;
        [SerializeField] private GameObject exitConfirmation;
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private GameObject weaponRoot;
        [SerializeField] private GameObject upgradeRoot;
        [SerializeField] private GameObject endRoot;
        [SerializeField] private InputField addressInput;
        [SerializeField] private InputField portInput;
        [SerializeField] private Text connectionText;
        [SerializeField] private Text joinStatusText;
        [SerializeField] private Text menuControlsText;
        [SerializeField] private Text hudControlsText;
        [SerializeField] private RectTransform statusRoot;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinModeButton;
        [SerializeField] private Button onlineButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button cancelConnectionButton;
        [SerializeField] private Button backJoinButton;
        [SerializeField] private Button confirmQuitButton;
        [SerializeField] private Button cancelQuitButton;
        [SerializeField] private Button leaveButton;
        [SerializeField] private Text waveText;
        [SerializeField] private Text timerText;
        [SerializeField] private Text phaseText;
        [SerializeField] private Text healthText;
        [SerializeField] private Text xpText;
        [SerializeField] private Text statsText;
        [SerializeField] private Text playersText;
        [SerializeField] private Text bossText;
        [SerializeField] private Text downedText;
        [SerializeField] private Image healthFill;
        [SerializeField] private Image xpFill;
        [SerializeField] private Button[] upgradeButtons = new Button[3];
        [SerializeField] private Text[] upgradeTitles = new Text[3];
        [SerializeField] private Text[] upgradeDescriptions = new Text[3];
        [SerializeField] private Image[] upgradeAccents = new Image[3];
        [SerializeField] private Text[] upgradeRarities = new Text[3];
        [SerializeField] private Image[] upgradeIcons = new Image[3];
        [SerializeField] private Text[] upgradeStacks = new Text[3];
        [SerializeField] private Button[] weaponButtons = new Button[3];
        [SerializeField] private Text[] weaponTitles = new Text[3];
        [SerializeField] private Text[] weaponDescriptions = new Text[3];
        [SerializeField] private Text[] weaponStates = new Text[3];
        [SerializeField] private Text endTitle;
        [SerializeField] private Text endSummary;
        [SerializeField] private Button restartButton;

        public ushort Port
        {
            get
            {
                ushort value;
                return portInput != null && ushort.TryParse(portInput.text, out value) && value > 0 ? value : (ushort)7777;
            }
        }

        /// <summary>首次由编辑器构建完整层级；播放时绑定已保存层级，避免重复创建 UI。</summary>
        public void Initialize(GameBootstrap bootstrap, GameDirector gameDirector)
        {
            app = bootstrap;
            director = gameDirector;
            font = Resources.Load<Font>("Fonts/MaokenHeavyLabourerSC");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC" }, 32);
            }
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (canvasScaler == null)
            {
                var canvasObject = new GameObject("Canvas", typeof(RectTransform));
                canvasObject.transform.SetParent(transform, false);
                var canvas = canvasObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
                canvasScaler = canvasObject.AddComponent<CanvasScaler>();
                canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
                canvasScaler.matchWidthOrHeight = DeviceLayout.CanvasMatch(Screen.width, Screen.height);
                canvasObject.AddComponent<GraphicRaycaster>();
                var safeAreaObject = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaView));
                safeAreaObject.transform.SetParent(canvasObject.transform, false);

                if (FindObjectOfType<EventSystem>() == null)
                {
                    var eventSystem = new GameObject("EventSystem");
                    eventSystem.AddComponent<EventSystem>();
                    eventSystem.AddComponent<StandaloneInputModule>();
                }

                BuildMenu(safeAreaObject.transform);
                CaptureResponsiveMenu();
                BuildOnlineMenu(safeAreaObject.transform);
                BuildHud(safeAreaObject.transform);
                BuildTouchControls(hudRoot.transform);
                BuildWeaponSelect(safeAreaObject.transform);
                BuildUpgrades(safeAreaObject.transform);
                BuildEnd(safeAreaObject.transform);
            }
            else
            {
                CaptureResponsiveMenu();
            }

            BindLocalInteractions();
            BindOnlineInteractions();
            RestorePlatformControls();
        }

        private void BuildMenu(Transform parent)
        {
            menuRoot = StretchPanel("DeploymentMenu", parent, new Color(0.008f, 0.025f, 0.04f, 0.94f));
            AccentBar(menuRoot.transform, new Vector2(-866f, 0f), new Vector2(4f, 920f), Mint);
            MakeText("Protocol", menuRoot.transform, "隔离协议  //  第七区", 17, Acid, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-425f, 330f), new Vector2(650f, 34f));
            var title = MakeText("Title", menuRoot.transform, "生化孤岛", 82, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-405f, 207f), new Vector2(690f, 118f));
            title.fontStyle = FontStyle.Bold;
            title.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            MakeText("Subtitle", menuRoot.transform, "BIOHAZARD ISLAND", 22, Mint, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-425f, 125f), new Vector2(650f, 40f));
            AccentBar(menuRoot.transform, new Vector2(-555f, 86f), new Vector2(390f, 3f), new Color(0.36f, 0.94f, 0.8f, 0.35f));
            MakeText("Mission", menuRoot.transform, "在十波感染体围攻中生存，强化武器，\n与队友一起消灭零号病人。", 21, Color.white,
                TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(-410f, 23f), new Vector2(680f, 86f));

            MakeFeatureTag(menuRoot.transform, "1–4 人合作", new Vector2(-645f, -78f));
            MakeFeatureTag(menuRoot.transform, "10 波生存", new Vector2(-425f, -78f));
            MakeFeatureTag(menuRoot.transform, "自动射击", new Vector2(-205f, -78f));
            menuControlsText = MakeText("Controls", menuRoot.transform, PlatformAdaptation.TouchControls ? "左侧虚拟摇杆  移动\n武器自动射击  ·  靠近倒地队友即可救援" : "WASD / 方向键  移动\n武器自动射击  ·  靠近倒地队友即可救援", 16, Muted, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-410f, -245f), new Vector2(680f, 76f));
            MakeText("Footer", menuRoot.transform, "隔离区终端  //  等待部署指令", 14, Muted, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-410f, -382f), new Vector2(680f, 30f));

            var card = FixedPanel("Card", menuRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(440f, 5f), new Vector2(550f, 740f), Panel);
            AccentBar(card.transform, new Vector2(-254f, 0f), new Vector2(5f, 696f), Mint);
            MakeText("MenuEyebrow", card.transform, "幸存者部署终端", 16, Acid, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 302f), new Vector2(450f, 30f));
            MakeText("MenuTitle", card.transform, "准备进入隔离区", 30, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 254f), new Vector2(460f, 50f));
            hostButton = MakeButton("Start", card.transform, "开始游戏", new Vector2(0f, 157f), new Vector2(430f, 72f), () => app.Host(), false, 25);
            joinModeButton = MakeButton("Join", card.transform, "加入房间", new Vector2(0f, 65f), new Vector2(430f, 60f), () => ShowJoinPanel(true));
            onlineButton = MakeButton("Online", card.transform, "在线大厅", new Vector2(0f, -15f), new Vector2(430f, 60f), () => ShowOnlineMenu(true));
            connectionText = MakeText("Connection", card.transform, app.ConnectionStatus, 15, Mint, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(440f, 62f));
            quitButton = MakeButton("Quit", card.transform, "退出游戏", new Vector2(0f, -205f), new Vector2(250f, 48f), () => exitConfirmation.SetActive(true), true);
            MakeText("NetworkHint", card.transform, "开始游戏将创建本地房间，其他玩家可通过 IP 加入", 13, Muted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -306f), new Vector2(450f, 48f));

            BuildJoinPanel();
            BuildExitConfirmation();
        }

        private void BuildJoinPanel()
        {
            joinPanel = StretchPanel("JoinPanel", menuRoot.transform, new Color(0.008f, 0.025f, 0.04f, 0.985f));
            var card = FixedPanel("JoinCard", joinPanel.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 620f), Panel);
            AccentBar(card.transform, new Vector2(-328f, 0f), new Vector2(5f, 580f), Mint);
            MakeText("JoinEyebrow", card.transform, "局域网 / 直连", 15, Acid, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 258f), new Vector2(580f, 28f));
            MakeText("JoinTitle", card.transform, "加入幸存者房间", 32, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 207f), new Vector2(600f, 52f));
            MakeText("JoinHint", card.transform, "输入主机显示的地址与端口。同一电脑测试可使用 127.0.0.1。", 16, Muted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 156f), new Vector2(600f, 34f));
            MakeText("IpLabel", card.transform, "主机 IP 地址", 14, Muted, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-280f, 101f), new Vector2(370f, 26f));
            addressInput = MakeInput("Address", card.transform, "127.0.0.1", new Vector2(-85f, 55f), new Vector2(390f, 54f));
            MakeText("PortLabel", card.transform, "端口", 14, Muted, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(150f, 101f), new Vector2(130f, 26f));
            portInput = MakeInput("Port", card.transform, "7777", new Vector2(215f, 55f), new Vector2(130f, 54f));
            portInput.contentType = InputField.ContentType.IntegerNumber;
            joinButton = MakeButton("Connect", card.transform, "连接主机", new Vector2(0f, -30f), new Vector2(560f, 62f), () => app.Join(addressInput.text), false, 22);
            joinStatusText = MakeText("JoinStatus", card.transform, app.ConnectionStatus, 15, Mint, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -108f), new Vector2(580f, 58f));
            cancelConnectionButton = MakeButton("Cancel", card.transform, "取消 / 重置连接", new Vector2(-145f, -190f), new Vector2(260f, 46f), () => app.Shutdown(), true);
            backJoinButton = MakeButton("Back", card.transform, "返回主菜单", new Vector2(145f, -190f), new Vector2(260f, 46f), () => ShowJoinPanel(false), true);
            joinPanel.SetActive(false);
        }

        private void BuildExitConfirmation()
        {
            exitConfirmation = StretchPanel("ExitConfirmation", menuRoot.transform, new Color(0.005f, 0.015f, 0.025f, 0.96f));
            var card = FixedPanel("ExitCard", exitConfirmation.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 350f), Panel);
            MakeText("ExitTitle", card.transform, "确认退出游戏？", 32, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 92f), new Vector2(540f, 54f));
            MakeText("ExitHint", card.transform, "当前尚未结束的连接将会被关闭。", 17, Muted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 35f), new Vector2(540f, 36f));
            confirmQuitButton = MakeButton("ConfirmQuit", card.transform, "确认退出", new Vector2(-140f, -78f), new Vector2(240f, 58f), QuitGame);
            cancelQuitButton = MakeButton("CancelQuit", card.transform, "继续游戏", new Vector2(140f, -78f), new Vector2(240f, 58f), () => exitConfirmation.SetActive(false), true);
            exitConfirmation.SetActive(false);
        }

        private void QuitGame()
        {
            app.Shutdown();
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private void ShowJoinPanel(bool visible)
        {
            joinPanel.SetActive(visible);
            exitConfirmation.SetActive(false);
        }

        private void MakeFeatureTag(Transform parent, string label, Vector2 position)
        {
            var tag = FixedPanel("Feature" + label, parent, new Vector2(0.5f, 0.5f), position, new Vector2(200f, 58f), new Color(0.035f, 0.12f, 0.14f, 0.9f));
            MakeText("Label", tag.transform, label, 17, Mint, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 48f));
        }

        private void BuildHud(Transform parent)
        {
            hudRoot = StretchPanel("HUD", parent, new Color(0f, 0f, 0f, 0f));
            hudRoot.GetComponent<Image>().raycastTarget = false;

            waveText = MakeText("Wave", hudRoot.transform, "第 1 / 10 波", 30, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(520f, 42f));
            waveText.fontStyle = FontStyle.Bold;
            timerText = MakeText("Timer", hudRoot.transform, "00:24", 23, Acid, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(300f, 32f));
            phaseText = MakeText("Phase", hudRoot.transform, "封锁进行中", 15, Muted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(430f, 26f));

            statusRoot = new GameObject("Status", typeof(RectTransform)).GetComponent<RectTransform>();
            statusRoot.SetParent(hudRoot.transform, false);
            statusRoot.anchorMin = Vector2.zero;
            statusRoot.anchorMax = Vector2.zero;
            statusRoot.pivot = Vector2.zero;
            statusRoot.anchoredPosition = PlatformAdaptation.TouchControls ? new Vector2(285f, 0f) : Vector2.zero;
            statusRoot.sizeDelta = Vector2.zero;

            MakeBarBackground(statusRoot, new Vector2(30f, 47f), new Vector2(350f, 22f), new Vector2(0f, 0f));
            healthFill = MakeBar(statusRoot, new Vector2(30f, 47f), new Vector2(350f, 22f), Warning, new Vector2(0f, 0f));
            healthText = MakeText("Health", statusRoot, "生命 100 / 100", 17, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(30f, 79f), new Vector2(400f, 30f));
            MakeBarBackground(statusRoot, new Vector2(30f, 121f), new Vector2(270f, 10f), new Vector2(0f, 0f));
            xpFill = MakeBar(statusRoot, new Vector2(30f, 121f), new Vector2(270f, 10f), Mint, new Vector2(0f, 0f));
            xpText = MakeText("Xp", statusRoot, "等级 1  •  经验 0 / 10", 15, Mint, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(30f, 147f), new Vector2(420f, 28f));
            statsText = MakeText("Stats", statusRoot, "0 份样本  •  0 次消灭", 14, Muted, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(30f, 17f), new Vector2(780f, 26f));

            playersText = MakeText("Crew", hudRoot.transform, "小队成员", 16, Color.white, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(-28f, -30f), new Vector2(360f, 190f));
            hudControlsText = MakeText("Controls", hudRoot.transform, PlatformAdaptation.TouchControls ? "左侧虚拟摇杆  移动\n靠近倒地队友即可救援" : "WASD / 方向键  移动\n靠近倒地队友即可救援", 14, Muted, TextAnchor.LowerRight,
                new Vector2(1f, 0f), new Vector2(-28f, 25f), new Vector2(410f, 58f));
            bossText = MakeText("Boss", hudRoot.transform, string.Empty, 19, Warning, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -148f), new Vector2(680f, 34f));
            bossText.fontStyle = FontStyle.Bold;
            downedText = MakeText("Downed", hudRoot.transform, string.Empty, 24, Warning, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(740f, 90f));
        }

        private void BuildWeaponSelect(Transform parent)
        {
            weaponRoot = StretchPanel("WeaponSelect", parent, new Color(0.01f, 0.025f, 0.04f, 0.84f));
            var card = FixedPanel("LoadoutCard", weaponRoot.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1110f, 470f), Panel);
            MakeText("LoadoutEyebrow", card.transform, "部署窗口  //  第 1 波即将开始", 16, Acid, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 183f), new Vector2(800f, 30f));
            MakeText("LoadoutTitle", card.transform, "选择作战武器", 31, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 139f), new Vector2(800f, 46f));
            MakeText("LoadoutHint", card.transform, "第 1 波开始后武器将锁定", 15, Muted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 108f), new Vector2(700f, 26f));

            for (int i = 0; i < Balance.Weapons.Length && i < weaponButtons.Length; i++)
            {
                int captured = i;
                float x = (i - 1) * 345f;
                var definition = Balance.Weapons[i];
                weaponButtons[i] = MakeButton("Weapon" + i, card.transform, string.Empty, new Vector2(x, -48f), new Vector2(315f, 300f),
                    () => ChooseWeapon(captured));
                weaponTitles[i] = MakeText("Name", weaponButtons[i].transform, definition.Name, 23, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 95f), new Vector2(280f, 58f));
                weaponDescriptions[i] = MakeText("Description", weaponButtons[i].transform, definition.Description, 17, Muted,
                    TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 15f), new Vector2(268f, 96f));
                weaponStates[i] = MakeText("State", weaponButtons[i].transform, "[ 选择 ]", 15, Acid, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(240f, 28f));
            }
        }

        private void BuildUpgrades(Transform parent)
        {
            upgradeRoot = StretchPanel("UpgradeDraft", parent, new Color(0.01f, 0.025f, 0.04f, 0.84f));
            var card = FixedPanel("DraftCard", upgradeRoot.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1110f, 470f), Panel);
            MakeText("DraftEyebrow", card.transform, "战场适应强化已就绪", 16, Acid, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 183f), new Vector2(800f, 30f));
            MakeText("DraftTitle", card.transform, "选择一项升级", 31, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 139f), new Vector2(800f, 46f));

            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                float x = (i - 1) * 345f;
                upgradeButtons[i] = MakeButton("Upgrade" + i, card.transform, string.Empty, new Vector2(x, -42f), new Vector2(315f, 300f),
                    () => ChooseUpgrade(captured));
                // 卡面自上而下：稀有度顶条 → 稀有度标签 → 图标 → 名称 → 说明 → 层数 / 上限 → 安装提示。
                upgradeAccents[i] = FixedPanel("RarityAccent", upgradeButtons[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 144f),
                    new Vector2(315f, 6f), Muted).GetComponent<Image>();
                upgradeAccents[i].raycastTarget = false;
                upgradeRarities[i] = MakeText("Rarity", upgradeButtons[i].transform, "[ 普通 ]", 14, Muted, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 123f), new Vector2(240f, 22f));
                upgradeIcons[i] = FixedPanel("Icon", upgradeButtons[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 78f),
                    new Vector2(64f, 64f), Color.white).GetComponent<Image>();
                upgradeIcons[i].sprite = ArtFactory.UpgradeIcon(UpgradeId.Damage);
                upgradeIcons[i].raycastTarget = false;
                upgradeTitles[i] = MakeText("Name", upgradeButtons[i].transform, "升级", 24, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(280f, 48f));
                upgradeDescriptions[i] = MakeText("Description", upgradeButtons[i].transform, "强化说明", 17, Muted, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(270f, 64f));
                upgradeStacks[i] = MakeText("Stacks", upgradeButtons[i].transform, "层数 0 / 8", 14, Muted, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(240f, 24f));
                MakeText("Prompt", upgradeButtons[i].transform, "[ 安装强化 ]", 14, Acid, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(240f, 22f));
            }
        }

        private void BuildEnd(Transform parent)
        {
            endRoot = StretchPanel("RunResult", parent, new Color(0.01f, 0.025f, 0.04f, 0.88f));
            var card = FixedPanel("ResultCard", endRoot.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 490f), Panel);
            endTitle = MakeText("Result", card.transform, "岛屿已净化", 43, Mint, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 137f), new Vector2(700f, 72f));
            endTitle.fontStyle = FontStyle.Bold;
            endSummary = MakeText("Summary", card.transform, string.Empty, 20, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), new Vector2(650f, 100f));
            restartButton = MakeButton("Restart", card.transform, "重新开始远征", new Vector2(0f, -74f), new Vector2(420f, 62f),
                () => { if (director != null) director.RestartRun(); });
            leaveButton = MakeButton("Leave", card.transform, "离开当前房间", new Vector2(0f, -163f), new Vector2(310f, 44f), () => app.Shutdown(), true);
        }

        private void Update()
        {
            if (app == null || menuRoot == null)
            {
                return;
            }

            UpdateDeviceLayout();
            var manager = app.networkManager;
            bool online = manager != null && (manager.IsHost || manager.IsConnectedClient) && director != null && director.IsSpawned;
            if (app.IsDedicatedServer)
            {
                menuRoot.SetActive(false);
                hudRoot.SetActive(false);
                if (onlineRoot != null) onlineRoot.SetActive(false);
                return;
            }
            menuRoot.SetActive(!online && !onlineMenuVisible);
            if (onlineRoot != null) onlineRoot.SetActive(!online && onlineMenuVisible);
            hudRoot.SetActive(online);
            if (!online)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (exitConfirmation.activeSelf) exitConfirmation.SetActive(false);
                    else if (joinPanel.activeSelf) ShowJoinPanel(false);
                    else if (onlineMenuVisible) ShowOnlineMenu(false);
                }
                upgradeRoot.SetActive(false);
                endRoot.SetActive(false);
                weaponRoot.SetActive(false);
                connectionText.text = app.ConnectionStatus;
                joinStatusText.text = app.ConnectionStatus;
                bool busy = manager != null && manager.IsListening;
                hostButton.interactable = !busy;
                joinModeButton.interactable = !busy;
                joinButton.interactable = !busy;
                if (onlineMenuVisible) UpdateOnlineMenu();
                return;
            }

            Survivor local = Survivor.Local;
            RunPhase phase = director.CurrentPhase;
            int wave = director.CurrentWave;
            if (phase == RunPhase.Combat)
            {
                waveText.text = "第 " + wave + " / " + Balance.FinalWave + " 波";
                timerText.text = wave == Balance.FinalWave && director.RemainingNet.Value <= 0f
                    ? "消灭零号病人" : "00:" + Mathf.CeilToInt(director.RemainingNet.Value).ToString("00");
            }
            else if (phase == RunPhase.Intermission)
            {
                waveText.text = wave == 0 ? "部署即将开始" : "第 " + wave + " 波已清除";
                timerText.text = "下一波  00:" + Mathf.CeilToInt(director.RemainingNet.Value).ToString("00");
            }
            else
            {
                waveText.text = phase == RunPhase.Victory ? "封锁完成" : "封锁失败";
                timerText.text = string.Empty;
            }
            phaseText.text = Balance.PhaseLabel(phase);

            if (local != null)
            {
                healthFill.fillAmount = Mathf.Clamp01(local.Health.Value / Mathf.Max(1f, local.MaxHealth.Value));
                xpFill.fillAmount = Mathf.Clamp01(local.XpNet.Value / (float)Mathf.Max(1, local.NextXpNet.Value));
                healthText.text = "生命 " + Mathf.CeilToInt(local.Health.Value) + " / " + Mathf.CeilToInt(local.MaxHealth.Value);
                xpText.text = "等级 " + local.LevelNet.Value + "  •  经验 " + local.XpNet.Value + " / " + local.NextXpNet.Value;
                statsText.text = Balance.Weapon(local.WeaponIndex).Name + "  •  " + local.SamplesNet.Value + " 份样本  •  " +
                    local.KillsNet.Value + " 次消灭" +
                    (local.PendingUpgradesNet.Value > 0 ? "  •  " + local.PendingUpgradesNet.Value + " 项升级待选择" : string.Empty);

                if (!local.AliveNet.Value && phase == RunPhase.Combat)
                {
                    downedText.text = local.DownedRemaining.Value > 0f
                        ? "防护服完整度危急 — " + Mathf.CeilToInt(local.DownedRemaining.Value) + " 秒\n队友需靠近实施救援  " + Mathf.RoundToInt(local.ReviveProgress.Value / 2f * 100f) + "%"
                        : "已无生命体征\n下次补给时自动恢复";
                }
                else
                {
                    downedText.text = string.Empty;
                }

                UpdateUpgradeDraft(local, phase);
                UpdateLoadout(local, phase, wave);
                endSummary.text = "抵达第 " + wave + " 波  •  等级 " + local.LevelNet.Value + "\n" +
                    local.KillsNet.Value + " 次消灭  •  " + local.SamplesNet.Value + " 份样本";
            }
            else
            {
                upgradeRoot.SetActive(false);
                weaponRoot.SetActive(false);
            }

            UpdateCrew();
            UpdateBoss();
            bool ended = phase == RunPhase.Victory || phase == RunPhase.Defeat;
            endRoot.SetActive(ended);
            if (ended)
            {
                upgradeRoot.SetActive(false);
                endTitle.text = phase == RunPhase.Victory ? "岛屿已净化" : "信号已中断";
                endTitle.color = phase == RunPhase.Victory ? Mint : Warning;
                restartButton.gameObject.SetActive(manager.IsHost);
            }
        }

        private void UpdateUpgradeDraft(Survivor local, RunPhase phase)
        {
            bool visible = phase == RunPhase.Intermission && local.Offer0.Value >= 0;
            upgradeRoot.SetActive(visible);
            if (!visible) return;

            int[] offers = { local.Offer0.Value, local.Offer1.Value, local.Offer2.Value };
            for (int i = 0; i < 3; i++)
            {
                int id = offers[i];
                upgradeButtons[i].gameObject.SetActive(id >= 0);
                if (id >= 0 && id < Balance.Upgrades.Length)
                {
                    UpgradeDefinition definition = Balance.Upgrades[id];
                    Color32 tint = Balance.RarityColor(definition.Rarity);
                    upgradeTitles[i].text = definition.Name;
                    upgradeDescriptions[i].text = definition.Description;
                    upgradeRarities[i].text = "[ " + Balance.RarityLabel(definition.Rarity) + " ]";
                    upgradeRarities[i].color = tint;
                    upgradeAccents[i].color = tint;
                    upgradeIcons[i].sprite = ArtFactory.UpgradeIcon(definition.Id);
                    upgradeIcons[i].color = tint;
                    upgradeStacks[i].text = "层数 " + local.UpgradeLevel(id) + " / " + definition.MaxStacks;
                }
            }
        }

        private void UpdateLoadout(Survivor local, RunPhase phase, int wave)
        {
            bool visible = phase == RunPhase.Intermission && wave == 0;
            weaponRoot.SetActive(visible);
            if (!visible) return;

            int equipped = local.WeaponIndex;
            for (int i = 0; i < Balance.Weapons.Length && i < weaponButtons.Length; i++)
            {
                bool selected = i == equipped;
                weaponButtons[i].GetComponent<Image>().color = selected
                    ? new Color(0.11f, 0.42f, 0.40f)
                    : new Color(0.08f, 0.29f, 0.29f);
                weaponStates[i].text = selected ? "[ 已装备 ]" : "[ 选择 ]";
                weaponStates[i].color = selected ? Mint : Acid;
            }
        }

        private void UpdateCrew()
        {
            var builder = new StringBuilder("小队链路\n");
            for (int i = 0; i < Survivor.Players.Count; i++)
            {
                Survivor player = Survivor.Players[i];
                if (player == null || !player.IsSpawned) continue;
                string status = player.AliveNet.Value ? "生命 " + Mathf.CeilToInt(player.Health.Value) : "倒地";
                string name = player.DisplayNameNet.Value.IsEmpty ? "玩家 " + (player.OwnerClientId + 1) : player.DisplayNameNet.Value.ToString();
                builder.Append(name).Append("  等级 ").Append(player.LevelNet.Value)
                    .Append("  ").AppendLine(status);
            }
            playersText.text = builder.ToString();
        }

        private void UpdateBoss()
        {
            bossText.text = string.Empty;
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy enemy = Enemy.All[i];
                if (enemy != null && enemy.IsSpawned && enemy.Kind == EnemyKind.Boss && enemy.Health.Value > 0f)
                {
                    int percent = Mathf.CeilToInt(enemy.Health.Value / Mathf.Max(1f, enemy.MaxHealth.Value) * 100f);
                    bossText.text = "!!  零号病人  —  " + percent + "%  !!";
                    break;
                }
            }
        }

        private void ChooseUpgrade(int slot)
        {
            if (Survivor.Local != null)
            {
                Survivor.Local.ChooseUpgradeServerRpc(slot);
            }
        }

        private void ChooseWeapon(int weaponId)
        {
            if (Survivor.Local != null)
            {
                Survivor.Local.ChooseWeaponServerRpc(weaponId);
            }
        }

        private GameObject StretchPanel(string name, Transform parent, Color color)
        {
            var instance = new GameObject(name, typeof(RectTransform));
            instance.transform.SetParent(parent, false);
            var rect = instance.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = instance.AddComponent<Image>();
            image.color = color;
            return instance;
        }

        private static GameObject FixedPanel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var instance = new GameObject(name, typeof(RectTransform));
            instance.transform.SetParent(parent, false);
            SetRect(instance.GetComponent<RectTransform>(), anchor, position, size);
            instance.AddComponent<Image>().color = color;
            return instance;
        }

        private static void AccentBar(Transform parent, Vector2 position, Vector2 size, Color color)
        {
            FixedPanel("Accent", parent, new Vector2(0.5f, 0.5f), position, size, color);
        }

        private Text MakeText(string name, Transform parent, string content, int size, Color color, TextAnchor alignment,
            Vector2 anchor, Vector2 position, Vector2 dimensions)
        {
            var instance = new GameObject(name, typeof(RectTransform));
            instance.transform.SetParent(parent, false);
            SetRect(instance.GetComponent<RectTransform>(), anchor, position, dimensions);
            var text = instance.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>
        /// 重新绑定序列化按钮。普通 C# 委托不会随场景保存，因此该步骤是静态 UI 正常运行所必需的。
        /// </summary>
        private void BindLocalInteractions()
        {
            BindButton(hostButton, () => app.Host());
            BindButton(joinModeButton, () => ShowJoinPanel(true));
            BindButton(onlineButton, () => ShowOnlineMenu(true));
            BindButton(quitButton, () => exitConfirmation.SetActive(true));
            BindButton(joinButton, () => app.Join(addressInput.text));
            BindButton(cancelConnectionButton, () => app.Shutdown());
            BindButton(backJoinButton, () => ShowJoinPanel(false));
            BindButton(confirmQuitButton, QuitGame);
            BindButton(cancelQuitButton, () => exitConfirmation.SetActive(false));
            BindButton(leaveButton, () => app.Shutdown());
            BindButton(restartButton, () => { if (director != null) director.RestartRun(); });

            for (int i = 0; i < weaponButtons.Length; i++)
            {
                int slot = i;
                BindButton(weaponButtons[i], () => ChooseWeapon(slot));
            }
            for (int i = 0; i < upgradeButtons.Length; i++)
            {
                int slot = i;
                BindButton(upgradeButtons[i], () => ChooseUpgrade(slot));
            }
        }

        private static void BindButton(Button button, UnityEngine.Events.UnityAction callback)
        {
            if (button == null) return;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(callback);
            button.onClick.AddListener(() => SoundFx.Play("pickup", 0.08f));
        }

        private Button MakeButton(string name, Transform parent, string label, Vector2 position, Vector2 size,
            UnityEngine.Events.UnityAction callback, bool subtle = false, int labelSize = 19)
        {
            var instance = new GameObject(name, typeof(RectTransform));
            instance.transform.SetParent(parent, false);
            SetRect(instance.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), position, size);
            var image = instance.AddComponent<Image>();
            image.color = subtle ? new Color(0.07f, 0.13f, 0.15f) : new Color(0.08f, 0.29f, 0.29f);
            var button = instance.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = subtle ? new Color(0.75f, 0.9f, 0.9f) : new Color(0.55f, 1f, 0.86f);
            colors.pressedColor = new Color(0.65f, 0.85f, 0.75f);
            colors.disabledColor = new Color(0.3f, 0.35f, 0.36f);
            button.colors = colors;
            button.onClick.AddListener(callback);
            button.onClick.AddListener(() => SoundFx.Play("pickup", 0.08f));
            if (!string.IsNullOrEmpty(label))
            {
                MakeText("Label", instance.transform, label, subtle ? Mathf.Min(labelSize, 16) : labelSize, subtle ? Muted : Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(20f, 8f));
            }
            return button;
        }

        private InputField MakeInput(string name, Transform parent, string value, Vector2 position, Vector2 size)
        {
            var instance = new GameObject(name, typeof(RectTransform));
            instance.transform.SetParent(parent, false);
            SetRect(instance.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), position, size);
            instance.AddComponent<Image>().color = new Color(0.018f, 0.055f, 0.07f);
            var input = instance.AddComponent<InputField>();
            var text = MakeText("Text", instance.transform, value, 20, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(5f, 0f), size - new Vector2(26f, 8f));
            text.supportRichText = false;
            input.textComponent = text;
            input.text = value;
            input.caretColor = Mint;
            input.selectionColor = new Color(0.3f, 0.8f, 0.7f, 0.35f);
            return input;
        }

        private static Image MakeBarBackground(Transform parent, Vector2 position, Vector2 size, Vector2 anchor)
        {
            var panel = FixedPanel("BarBack", parent, anchor, position, size, new Color(0.015f, 0.03f, 0.04f, 0.9f));
            return panel.GetComponent<Image>();
        }

        private Image MakeBar(Transform parent, Vector2 position, Vector2 size, Color color, Vector2 anchor)
        {
            var panel = FixedPanel("BarFill", parent, anchor, position, size, color);
            var image = panel.GetComponent<Image>();
            image.sprite = ArtFactory.White;
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = 0;
            image.fillAmount = 1f;
            panel.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);
            return image;
        }

        private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
