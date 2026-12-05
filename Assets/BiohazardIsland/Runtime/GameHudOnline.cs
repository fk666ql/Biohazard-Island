using UnityEngine;
using UnityEngine.UI;

namespace BiohazardIsland
{
    public sealed partial class GameHud
    {
        [SerializeField] private GameObject onlineRoot;
        private bool onlineMenuVisible;
        [SerializeField] private InputField apiInput;
        [SerializeField] private InputField usernameInput;
        [SerializeField] private InputField passwordInput;
        [SerializeField] private InputField displayNameInput;
        [SerializeField] private InputField lobbyNameInput;
        [SerializeField] private InputField publicAddressInput;
        [SerializeField] private InputField lobbyCodeInput;
        [SerializeField] private Text onlineStatus;
        [SerializeField] private Text onlineAccount;
        [SerializeField] private Text transportWarning;
        [SerializeField] private Button[] lobbyButtons = new Button[5];
        [SerializeField] private Text[] lobbyLabels = new Text[5];
        private LobbyData[] currentLobbies = new LobbyData[0];
        [SerializeField] private Button reconnectButton;
        [SerializeField] private Button setApiButton;
        [SerializeField] private Button loginButton;
        [SerializeField] private Button registerButton;
        [SerializeField] private Button logoutButton;
        [SerializeField] private Button createLobbyButton;
        [SerializeField] private Button refreshButton;
        [SerializeField] private Button joinCodeButton;
        [SerializeField] private Button backOnlineButton;

        private void BuildOnlineMenu(Transform parent)
        {
            onlineRoot = StretchPanel("OnlineDeployment", parent, Deep);
            var card = FixedPanel("OnlineCard", onlineRoot.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1320f, 900f), Panel);
            AccentBar(card.transform, new Vector2(-640f, 0f), new Vector2(7f, 850f), Mint);
            MakeText("Eyebrow", card.transform, "自托管隔离区网络  //  1–4 名幸存者", 16, Acid, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 397f), new Vector2(1000f, 30f));
            var title = MakeText("Title", card.transform, "在线部署", 40, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 347f), new Vector2(1000f, 58f));
            title.fontStyle = FontStyle.Bold;

            MakeText("ApiLabel", card.transform, "账号服务地址（公网必须使用 HTTPS）", 14, Muted, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-230f, 302f), new Vector2(720f, 24f));
            apiInput = MakeInput("Api", card.transform, app.onlineServices.BaseUrl, new Vector2(-170f, 261f), new Vector2(780f, 46f));
            setApiButton = MakeButton("SetApi", card.transform, "设置", new Vector2(320f, 261f), new Vector2(160f, 46f), () => app.onlineServices.SetBaseUrl(apiInput.text), true);

            MakeText("AccountHeader", card.transform, "01  //  账号与云档案", 18, Mint, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-350f, 207f), new Vector2(520f, 30f));
            usernameInput = MakeInput("Username", card.transform, app.onlineServices.LastUsername, new Vector2(-360f, 151f), new Vector2(430f, 48f));
            MakeText("UsernameLabel", card.transform, "用户名", 12, Muted, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-555f, 178f), new Vector2(360f, 20f));
            passwordInput = MakeInput("Password", card.transform, string.Empty, new Vector2(-360f, 88f), new Vector2(430f, 48f));
            MakeText("PasswordLabel", card.transform, "密码", 12, Muted, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-555f, 115f), new Vector2(360f, 20f));
            passwordInput.contentType = InputField.ContentType.Password;
            displayNameInput = MakeInput("DisplayName", card.transform, app.onlineServices.DisplayName, new Vector2(-360f, 25f), new Vector2(430f, 48f));
            MakeText("DisplayLabel", card.transform, "显示名称（注册时使用）", 12, Muted, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-555f, 52f), new Vector2(390f, 20f));
            loginButton = MakeButton("Login", card.transform, "登录", new Vector2(-470f, -43f), new Vector2(200f, 50f), LoginOnline);
            registerButton = MakeButton("Register", card.transform, "注册", new Vector2(-250f, -43f), new Vector2(200f, 50f), RegisterOnline);
            onlineAccount = MakeText("Profile", card.transform, "尚未登录", 15, Color.white, TextAnchor.UpperLeft,
                new Vector2(0.5f, 0.5f), new Vector2(-565f, -105f), new Vector2(430f, 105f));
            logoutButton = MakeButton("Logout", card.transform, "退出登录", new Vector2(-360f, -220f), new Vector2(220f, 40f), () => app.onlineServices.Logout(), true);
            transportWarning = MakeText("Transport", card.transform, string.Empty, 13, Warning, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(-360f, -269f), new Vector2(450f, 50f));

            MakeText("LobbyHeader", card.transform, "02  //  公共大厅", 18, Mint, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(80f, 207f), new Vector2(520f, 30f));
            lobbyNameInput = MakeInput("LobbyName", card.transform, "幸存者小队", new Vector2(330f, 162f), new Vector2(500f, 44f));
            MakeText("LobbyNameLabel", card.transform, "大厅名称", 12, Muted, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(105f, 188f), new Vector2(450f, 20f));
            publicAddressInput = MakeInput("PublicAddress", card.transform, PlayerPrefs.GetString("BioPublicAddress", string.Empty),
                new Vector2(330f, 105f), new Vector2(500f, 44f));
            MakeText("AddressHint", card.transform, "公网 IP / 域名；留空将自动检测，UDP 端口使用本地连接设置", 12, Muted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(330f, 74f), new Vector2(520f, 24f));
            createLobbyButton = MakeButton("CreateLobby", card.transform, "创建并主持", new Vector2(190f, 31f), new Vector2(230f, 48f), CreateOnlineLobby);
            refreshButton = MakeButton("Refresh", card.transform, "刷新列表", new Vector2(465f, 31f), new Vector2(220f, 48f), RefreshOnlineLobbies, true);
            lobbyCodeInput = MakeInput("LobbyCode", card.transform, string.Empty, new Vector2(190f, -32f), new Vector2(230f, 44f));
            joinCodeButton = MakeButton("JoinCode", card.transform, "通过房间码加入", new Vector2(465f, -32f), new Vector2(220f, 44f), () => JoinOnlineLobby(lobbyCodeInput.text));
            reconnectButton = MakeButton("Reconnect", card.transform, "重新连接上次房间", new Vector2(330f, -91f), new Vector2(500f, 42f),
                () => JoinOnlineLobby(app.onlineServices.ReconnectLobbyId()), true);

            for (int i = 0; i < lobbyButtons.Length; i++)
            {
                int captured = i;
                float y = -148f - i * 50f;
                lobbyButtons[i] = MakeButton("Lobby" + i, card.transform, string.Empty, new Vector2(330f, y), new Vector2(500f, 43f),
                    () => { if (captured < currentLobbies.Length) JoinOnlineLobby(currentLobbies[captured].id); }, true);
                lobbyLabels[i] = MakeText("Label", lobbyButtons[i].transform, "暂无公共大厅", 14, Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0.5f, 0.5f), new Vector2(-225f, 0f), new Vector2(455f, 36f));
            }

            backOnlineButton = MakeButton("Back", card.transform, "返回本地部署", new Vector2(-410f, -383f), new Vector2(350f, 42f), () => ShowOnlineMenu(false), true);
            onlineStatus = MakeText("OnlineStatus", card.transform, app.onlineServices.Status, 14, Mint, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(160f, -383f), new Vector2(850f, 50f));
            onlineRoot.SetActive(false);
        }

        /// <summary>恢复在线面板按钮事件；大厅数据仍在每次刷新时动态更新。</summary>
        private void BindOnlineInteractions()
        {
            BindButton(setApiButton, () => app.onlineServices.SetBaseUrl(apiInput.text));
            BindButton(loginButton, LoginOnline);
            BindButton(registerButton, RegisterOnline);
            BindButton(logoutButton, () => app.onlineServices.Logout());
            BindButton(createLobbyButton, CreateOnlineLobby);
            BindButton(refreshButton, RefreshOnlineLobbies);
            BindButton(joinCodeButton, () => JoinOnlineLobby(lobbyCodeInput.text));
            BindButton(reconnectButton, () => JoinOnlineLobby(app.onlineServices.ReconnectLobbyId()));
            BindButton(backOnlineButton, () => ShowOnlineMenu(false));
            for (int i = 0; i < lobbyButtons.Length; i++)
            {
                int slot = i;
                BindButton(lobbyButtons[i], () =>
                {
                    if (slot < currentLobbies.Length) JoinOnlineLobby(currentLobbies[slot].id);
                });
            }
        }

        private void ShowOnlineMenu(bool visible)
        {
            onlineMenuVisible = visible;
            menuRoot.SetActive(!visible);
            onlineRoot.SetActive(visible);
            joinPanel.SetActive(false);
            exitConfirmation.SetActive(false);
            if (visible)
            {
                passwordInput.text = string.Empty;
                if (app.onlineServices.Authenticated) RefreshOnlineLobbies();
            }
        }

        private void UpdateOnlineMenu()
        {
            OnlineServices services = app.onlineServices;
            onlineStatus.text = services.Status + "\n" + app.ConnectionStatus;
            transportWarning.text = services.TransportIsSecureEnough() ? string.Empty : "当前公网 HTTP 地址不安全\n登录前请配置 HTTPS";
            reconnectButton.gameObject.SetActive(services.Authenticated && !string.IsNullOrEmpty(services.ReconnectLobbyId()));
            if (services.Authenticated)
            {
                CloudProfileData profile = services.Profile ?? new CloudProfileData();
                onlineAccount.text = services.DisplayName + "  //  云档案已关联\n" +
                    "最佳波次 " + profile.bestWave + "  •  远征 " + profile.runs + " 次  •  胜利 " + profile.victories + " 次\n" +
                    "累计消灭 " + profile.totalKills + "  •  账号经验 " + profile.accountXp;
            }
            else
            {
                onlineAccount.text = "尚未登录\n用户名：3–16 位字母、数字或 _\n密码：8–64 个字符";
            }
        }

        private void LoginOnline()
        {
            app.onlineServices.Login(usernameInput.text, passwordInput.text, success =>
            {
                passwordInput.text = string.Empty;
                if (success) RefreshOnlineLobbies();
            });
        }

        private void RegisterOnline()
        {
            app.onlineServices.Register(usernameInput.text, passwordInput.text, displayNameInput.text, success =>
            {
                passwordInput.text = string.Empty;
                if (success) RefreshOnlineLobbies();
            });
        }

        private void RefreshOnlineLobbies()
        {
            app.onlineServices.RefreshLobbies(lobbies =>
            {
                currentLobbies = lobbies ?? new LobbyData[0];
                for (int i = 0; i < lobbyButtons.Length; i++)
                {
                    bool available = i < currentLobbies.Length;
                    lobbyButtons[i].gameObject.SetActive(available);
                    if (available)
                    {
                        LobbyData lobby = currentLobbies[i];
                        string state = "整备中";
                        if (lobby.state == "Combat") state = "战斗中";
                        else if (lobby.state == "Victory") state = "已胜利";
                        else if (lobby.state == "Defeat") state = "已失败";
                        lobbyLabels[i].text = lobby.name + "  [" + lobby.code + "]\n" +
                            lobby.players + "/" + lobby.maxPlayers + " 名成员  •  第 " + lobby.wave + " 波  •  " + state;
                    }
                }
            });
        }

        private void CreateOnlineLobby()
        {
            PlayerPrefs.SetString("BioPublicAddress", publicAddressInput.text.Trim());
            PlayerPrefs.Save();
            app.onlineServices.CreateLobby(lobbyNameInput.text, publicAddressInput.text, Port, lobby =>
            {
                if (lobby != null) app.HostOnline(lobby);
            });
        }

        private void JoinOnlineLobby(string idOrCode)
        {
            if (string.IsNullOrWhiteSpace(idOrCode)) return;
            app.onlineServices.JoinLobby(idOrCode.Trim(), join =>
            {
                if (join != null) app.JoinOnline(join);
            });
        }
    }
}
