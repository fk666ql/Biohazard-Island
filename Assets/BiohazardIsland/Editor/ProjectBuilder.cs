using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BiohazardIsland.Editor
{
    /// <summary>
    /// 编辑器构建入口：生成可手动编辑的场景/预制体，并负责 Windows、Android 发布构建和许可复制。
    /// 菜单中的场景生成只应在编辑器使用，不属于游戏运行时。
    /// </summary>
    public static class ProjectBuilder
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string PrefabFolder = "Assets/Prefabs/";

        [MenuItem("Biohazard Island/Generate Game Scene")]
        public static void GenerateGameScene()
        {
            EnsureFolders();
            GameObject survivor = CreatePrefab("Survivor", 10);
            survivor.AddComponent<Survivor>();
            GameObject enemy = CreatePrefab("Enemy", 10);
            enemy.AddComponent<Enemy>();
            GameObject projectile = CreatePrefab("Projectile", 12);
            projectile.AddComponent<Projectile>();
            GameObject pickup = CreatePrefab("Pickup", 8);
            pickup.AddComponent<Pickup>();

            var prefabList = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            prefabList.name = "BiohazardNetworkPrefabs";
            AssetDatabase.CreateAsset(prefabList, PrefabFolder + "NetworkPrefabs.asset");
            prefabList.Add(new NetworkPrefab { Prefab = enemy });
            prefabList.Add(new NetworkPrefab { Prefab = projectile });
            prefabList.Add(new NetworkPrefab { Prefab = pickup });
            EditorUtility.SetDirty(prefabList);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 8.2f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.018f, 0.055f, 0.075f);
            camera.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.AddComponent<CameraRig>();
            cameraObject.AddComponent<AudioListener>();

            var networkObject = new GameObject("Network & Application");
            var networkManager = networkObject.AddComponent<NetworkManager>();
            var transport = networkObject.AddComponent<UnityTransport>();
            networkManager.NetworkConfig.NetworkTransport = transport;
            networkManager.NetworkConfig.PlayerPrefab = survivor;
            networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);
            networkManager.NetworkConfig.ConnectionApproval = true;
            transport.SetConnectionData("0.0.0.0", 7777);

            var directorObject = new GameObject("Run Director");
            directorObject.AddComponent<NetworkObject>();
            var director = directorObject.AddComponent<GameDirector>();
            director.enemyPrefab = enemy;
            director.projectilePrefab = projectile;
            director.pickupPrefab = pickup;

            var bootstrap = networkObject.AddComponent<GameBootstrap>();
            bootstrap.networkManager = networkManager;
            bootstrap.transport = transport;
            bootstrap.director = director;
            // 静态世界与 UI 在编辑器内生成并保存，Hierarchy 可直接查看和手动调整。
            var world = new GameObject("Procedural Island").AddComponent<WorldView>();
            world.BuildStaticWorld();

            networkObject.AddComponent<PlatformAdaptation>();
            var onlineServices = networkObject.AddComponent<OnlineServices>();
            bootstrap.onlineServices = onlineServices;
            onlineServices.Initialize(bootstrap);

            var interfaceObject = new GameObject("Interface");
            var hud = interfaceObject.AddComponent<GameHud>();
            bootstrap.hud = hud;
            hud.Initialize(bootstrap, director);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.productName = "Biohazard Island";
            PlayerSettings.companyName = "Quarantine Works";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            ConfigureCrossPlatformSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("BIOHAZARD_BUILD: Main scene and network prefabs generated successfully.");
        }

        [MenuItem("Biohazard Island/Build Windows Player")]
        public static void BuildWindowsPlayer()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            ConfigureCrossPlatformSettings();
            if (!File.Exists(ScenePath))
            {
                GenerateGameScene();
            }
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string buildFolder = Path.Combine(projectRoot, "Builds");
            Directory.CreateDirectory(buildFolder);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(buildFolder, "BiohazardIsland.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception("BIOHAZARD_BUILD_FAILED: " + report.summary.result + " — " + report.summary.totalErrors + " errors");
            }
            Debug.Log("BIOHAZARD_BUILD: Windows player built at " + options.locationPathName);
            CopyRuntimeLicenses(projectRoot, buildFolder);
        }

        [MenuItem("Biohazard Island/Configure Cross-Platform Settings")]
        public static void ConfigureCrossPlatformSettings()
        {
            PlayerSettings.bundleVersion = "2.0.0";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.quarantineworks.biohazardisland");
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.bundleVersionCode = 2;
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;
            AssetDatabase.SaveAssets();
            Debug.Log("BIOHAZARD_PLATFORM_SETTINGS: Android ARM64+ARMv7 / IL2CPP / OpenGLES3 / landscape configured.");
        }

        [MenuItem("Biohazard Island/Build Android Player")]
        public static void BuildAndroidPlayer()
        {
            ConfigureCrossPlatformSettings();
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                throw new System.Exception("BIOHAZARD_BUILD_ANDROID_UNAVAILABLE: Install Android Build Support with SDK/NDK and OpenJDK.");
            }
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string buildFolder = Path.Combine(projectRoot, "Builds", "Android");
            Directory.CreateDirectory(buildFolder);
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(buildFolder, "BiohazardIsland.apk"),
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception("BIOHAZARD_BUILD_ANDROID_FAILED: " + report.summary.result + " — " + report.summary.totalErrors + " errors");
            }
            Debug.Log("BIOHAZARD_BUILD_ANDROID: APK built at " + options.locationPathName);
            CopyRuntimeLicenses(projectRoot, buildFolder);
        }

        private static void CopyRuntimeLicenses(string projectRoot, string buildFolder)
        {
            string source = Path.Combine(projectRoot, "Assets", "BiohazardIsland", "Fonts");
            string target = Path.Combine(buildFolder, "Licenses", "MaokenHeavyLabourerSC");
            Directory.CreateDirectory(target);
            foreach (string name in new[] { "LICENSE.txt", "LICENSE_SC.txt", "README.md" })
            {
                File.Copy(Path.Combine(source, name), Path.Combine(target, name), true);
            }
        }

        private static GameObject CreatePrefab(string name, int sortingOrder)
        {
            var instance = new GameObject(name);
            var renderer = instance.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
            instance.AddComponent<NetworkObject>();
            instance.AddComponent<NetworkTransform>();
            string path = PrefabFolder + name + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        }
    }
}
