using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace BiohazardIsland.Editor
{
    public sealed class StartMenuTests
    {
        private GameObject menuObject;
        private GameObject appObject;
        private GameObject canvasObject;
        private GameHud hud;

        [SetUp]
        public void SetUp()
        {
            appObject = new GameObject("TestApp");
            GameBootstrap app = appObject.AddComponent<GameBootstrap>();
            app.onlineServices = appObject.GetComponent<OnlineServices>();
            if (app.onlineServices == null) app.onlineServices = appObject.AddComponent<OnlineServices>();
            menuObject = new GameObject("TestMenu");
            hud = menuObject.AddComponent<GameHud>();
            SetField("app", app);
            SetField("font", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            canvasObject = new GameObject("TestCanvas", typeof(RectTransform));
            canvasObject.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            typeof(GameHud).GetMethod("BuildMenu", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(hud, new object[] { canvasObject.transform });
            typeof(GameHud).GetMethod("BuildOnlineMenu", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(hud, new object[] { canvasObject.transform });
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(menuObject);
            Object.DestroyImmediate(appObject);
            Object.DestroyImmediate(canvasObject);
        }

        [Test]
        public void DefaultStatusMessagesUseSimplifiedChinese()
        {
            GameBootstrap app = appObject.GetComponent<GameBootstrap>();
            OnlineServices services = app.onlineServices;
            Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(app.ConnectionStatus, "[\u4e00-\u9fff]"));
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(app.ConnectionStatus, "[A-Za-z]"));
            Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(services.Status, "[\u4e00-\u9fff]"));
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(services.Status, "[A-Za-z]"));
        }

        [Test]
        public void MenuContentStaysInsideReferenceCanvas()
        {
            RectTransform root = Find("DeploymentMenu").GetComponent<RectTransform>();
            var rootCorners = new Vector3[4];
            root.GetWorldCorners(rootCorners);
            foreach (string name in new[] { "Protocol", "Title", "Subtitle", "Mission", "Controls", "Footer" })
            {
                var corners = new Vector3[4];
                Find(name).GetComponent<RectTransform>().GetWorldCorners(corners);
                Assert.GreaterOrEqual(corners[0].x, rootCorners[0].x, name + " crosses the left canvas edge.");
                Assert.LessOrEqual(corners[2].x, rootCorners[2].x, name + " crosses the right canvas edge.");
            }
        }

        [Test]
        public void OnlineErrorsUseSimplifiedChinese()
        {
            MethodInfo method = typeof(OnlineServices).GetMethod("LocalizeApiError", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "Online errors need a Chinese display mapping.");
            foreach (string code in new[]
            {
                "too_many_attempts", "username_taken", "invalid_credentials", "unauthorized", "lobby_not_found", "lobby_full",
                "Username and password are required.", "Username must be 3-16 letters, digits or underscores.", "Password must be 8-64 characters.",
                "Display name must be 2-18 characters.", "Lobby name must be 3-32 characters.", "Invalid port or player limit.",
                "Invalid advertise address.", "Lobby id or code is required.", "Run result is outside accepted limits.", "Invalid weapon."
            })
            {
                string text = (string)method.Invoke(null, new object[] { new ApiError { error = code } });
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(text, "[\u4e00-\u9fff]"), code);
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text, "[A-Za-z]"), code);
            }
            string unknown = (string)method.Invoke(null, new object[] { new ApiError { error = "unexpected", message = "English failure" } });
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(unknown, "[A-Za-z]"));
        }

        [Test]
        public void JoinActionRevealsConnectionPanel()
        {
            GameObject joinPanel = Find("JoinPanel");
            Assert.IsNotNull(joinPanel, "Join settings should have a dedicated panel.");
            Assert.IsFalse(joinPanel.activeSelf, "Connection fields should not crowd the initial menu.");

            Find("Join").GetComponent<Button>().onClick.Invoke();

            Assert.IsTrue(joinPanel.activeSelf, "Join should reveal connection settings before starting a client.");
        }

        [Test]
        public void QuitActionRequiresConfirmation()
        {
            GameObject confirmation = Find("ExitConfirmation");
            Assert.IsNotNull(confirmation, "Quit should have a confirmation layer.");
            Assert.IsFalse(confirmation.activeSelf);

            Find("Quit").GetComponent<Button>().onClick.Invoke();

            Assert.IsTrue(confirmation.activeSelf, "Quit should ask for confirmation before closing the game.");
        }

        [Test]
        public void JoinPanelCanBeClosedWithoutConnecting()
        {
            Find("Join").GetComponent<Button>().onClick.Invoke();
            Button back = null;
            foreach (Button button in Find("JoinPanel").GetComponentsInChildren<Button>(true))
            {
                if (button.name == "Back") back = button;
            }
            Assert.IsNotNull(back);
            back.onClick.Invoke();
            Assert.IsFalse(Find("JoinPanel").activeSelf);
        }

        [Test]
        public void QuitConfirmationCanBeCancelled()
        {
            Find("Quit").GetComponent<Button>().onClick.Invoke();
            Find("CancelQuit").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(Find("ExitConfirmation").activeSelf);
        }

        [Test]
        public void OnlineMenuOpensAndReturns()
        {
            Find("Online").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(Find("OnlineDeployment").activeSelf);
            Assert.IsFalse(Find("DeploymentMenu").activeSelf);

            Button back = null;
            foreach (Button button in Find("OnlineCard").GetComponentsInChildren<Button>(true))
            {
                if (button.name == "Back") back = button;
            }
            Assert.IsNotNull(back);
            back.onClick.Invoke();
            Assert.IsFalse(Find("OnlineDeployment").activeSelf);
            Assert.IsTrue(Find("DeploymentMenu").activeSelf);
        }

        private void SetField(string name, object value)
        {
            typeof(GameHud).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hud, value);
        }

        private static GameObject Find(string name)
        {
            foreach (GameObject root in Object.FindObjectsOfType<GameObject>())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == name) return child.gameObject;
                }
            }
            return null;
        }
    }
}
