using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARCore;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace MarbleRush.EditorTools
{
    /// <summary>
    /// One-click project setup: generates materials, the AR plane prefab, the Main scene,
    /// XR plug-in settings (ARCore on Android, XR Simulation in the editor) and player settings.
    /// Run from the menu (Marble Rush > Setup Project) or in batch mode with
    /// -executeMethod MarbleRush.EditorTools.ProjectSetup.SetupAll
    /// </summary>
    public static class ProjectSetup
    {
        const string Root = "Assets/MarbleRush";
        const string MatDir = Root + "/Materials";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        public const string ScenePath = SceneDir + "/Main.unity";

        [MenuItem("Marble Rush/Setup Project (scene, materials, XR)", priority = 0)]
        public static void SetupAll()
        {
            EnsureFolders();
            ConfigurePlayer();
            ConfigureXR();
            var mats = CreateMaterials();
            var planePrefab = CreatePlanePrefab(mats);
            CreateScene(mats, planePrefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[MarbleRush] Project setup complete: " + ScenePath);
        }

        [MenuItem("Marble Rush/Build Android APK", priority = 20)]
        public static void BuildAndroid()
        {
            if (!File.Exists(ScenePath)) SetupAll();
            Directory.CreateDirectory("Builds");
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/MarbleRushAR.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[MarbleRush] Android build: " + report.summary.result + " -> " + options.locationPathName +
                      " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        [MenuItem("Marble Rush/Build and Run on Android device", priority = 21)]
        public static void BuildAndRunAndroid()
        {
            if (!File.Exists(ScenePath)) SetupAll();
            Directory.CreateDirectory("Builds");
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/MarbleRushAR.apk",
                target = BuildTarget.Android,
                options = BuildOptions.AutoRunPlayer,
            });
        }

        static void EnsureFolders()
        {
            foreach (var d in new[] { MatDir, PrefabDir, SceneDir, "Assets/XR", "Assets/XR/Settings" })
            {
                if (AssetDatabase.IsValidFolder(d)) continue;
                var parent = Path.GetDirectoryName(d).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(d));
            }
        }

        // ------------------------------------------------------------------ player / XR settings

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Bargaoanu";
            PlayerSettings.productName = "Marble Rush AR";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.bargaoanu.marblerushar");
            PlayerSettings.bundleVersion = "0.2.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.stripEngineCode = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
        }

        static void ConfigureXR()
        {
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (perTarget == null)
            {
                var guids = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget");
                if (guids.Length > 0)
                    perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            if (perTarget == null)
            {
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                AssetDatabase.SaveAssets();
            }
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);

            Assign(perTarget, BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
            Assign(perTarget, BuildTargetGroup.Standalone, "UnityEngine.XR.Simulation.SimulationLoader");

            var arcore = ARCoreSettings.currentSettings;
            if (arcore == null)
            {
                arcore = ScriptableObject.CreateInstance<ARCoreSettings>();
                AssetDatabase.CreateAsset(arcore, "Assets/XR/Settings/ARCoreSettings.asset");
                ARCoreSettings.currentSettings = arcore;
            }
            arcore.requirement = ARCoreSettings.Requirement.Optional;
            arcore.depth = ARCoreSettings.Requirement.Optional;
            EditorUtility.SetDirty(arcore);
            EditorUtility.SetDirty(perTarget);
        }

        static void Assign(XRGeneralSettingsPerBuildTarget perTarget, BuildTargetGroup group, string loader)
        {
            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            var settings = perTarget.SettingsForBuildTarget(group);
            settings.InitManagerOnStart = true;
            EditorUtility.SetDirty(settings);
            if (!XRPackageMetadataStore.IsLoaderAssigned(loader, group))
            {
                bool ok = XRPackageMetadataStore.AssignLoader(perTarget.ManagerSettingsForBuildTarget(group), loader, group);
                Debug.Log($"[MarbleRush] Assign {loader} to {group}: {ok}");
            }
        }

        // ------------------------------------------------------------------ assets

        class Mats
        {
            public Material Track, Rail, Start, Goal, GoalInner, Flag, Marble, Bumper, BumperTop, Booster, BoosterArrow,
                Coin, Gate, Switch, Fence, Ghost, ShadowCatcher, Grid, Line, Particle, ObstacleFill, PlaneGrid;
        }

        static Material Save(Material m, string name)
        {
            string path = MatDir + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = m.shader;
                existing.CopyPropertiesFromMaterial(m);
                existing.shaderKeywords = m.shaderKeywords;
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material Special(string shader, Color c)
        {
            var s = Shader.Find(shader);
            if (s == null) throw new System.Exception("Shader not found: " + shader);
            var m = new Material(s);
            m.SetColor("_Color", c);
            return m;
        }

        static Mats CreateMaterials()
        {
            var m = new Mats
            {
                Track = Save(GameAssets.Lit(GameConfig.TrackColor, 0.6f), "Track"),
                Rail = Save(GameAssets.Lit(GameConfig.RailColor, 0.5f), "Rail"),
                Start = Save(GameAssets.Lit(GameConfig.StartColor, 0.5f), "Start"),
                Goal = Save(GameAssets.Lit(GameConfig.GoalColor, 0.5f), "Goal"),
                GoalInner = Save(GameAssets.Lit(new Color(0.05f, 0.12f, 0.08f), 0.2f), "GoalInner"),
                Flag = Save(GameAssets.Lit(new Color(1f, 0.35f, 0.2f), 0.3f, 0f, new Color(0.3f, 0.06f, 0.03f)), "Flag"),
                Marble = Save(GameAssets.Lit(GameConfig.MarbleColor, 0.92f, 0.1f), "Marble"),
                Bumper = Save(GameAssets.Lit(GameConfig.BumperColor, 0.7f, 0f, GameConfig.BumperColor * 0.25f), "Bumper"),
                BumperTop = Save(GameAssets.Lit(Color.white, 0.8f), "BumperTop"),
                Booster = Save(GameAssets.Lit(new Color(0.18f, 0.18f, 0.22f), 0.6f), "BoosterPad"),
                BoosterArrow = Save(GameAssets.Lit(GameConfig.BoosterColor, 0.6f, 0f, GameConfig.BoosterColor * 0.6f), "BoosterArrow"),
                Coin = Save(GameAssets.Lit(GameConfig.CoinColor, 0.85f, 0.9f, GameConfig.CoinColor * 0.25f), "Coin"),
                Gate = Save(GameAssets.Lit(GameConfig.GateColor, 0.5f, 0f, GameConfig.GateColor * 0.15f), "Gate"),
                Switch = Save(GameAssets.Lit(GameConfig.SwitchColor, 0.5f, 0f, GameConfig.SwitchColor * 0.3f), "Switch"),
                Fence = Save(GameAssets.Lit(new Color(0.75f, 0.85f, 1f), 0.5f), "Fence"),
                Ghost = Save(Special("MarbleRush/Ghost", GameConfig.ValidColor), "Ghost"),
                ShadowCatcher = Save(Special("MarbleRush/ShadowCatcher", Color.black), "ShadowCatcher"),
                Grid = Save(Special("MarbleRush/PlaneGrid", new Color(0.55f, 0.8f, 1f, 0.35f)), "PlayfieldGrid"),
                PlaneGrid = Save(Special("MarbleRush/PlaneGrid", new Color(0.45f, 0.78f, 1f, 0.75f)), "ARPlaneGrid"),
                Line = Save(Special("MarbleRush/Particle", Color.white), "Line"),
                Particle = Save(Special("MarbleRush/Particle", Color.white), "Particle"),
                ObstacleFill = Save(Special("MarbleRush/Ghost", new Color(1f, 0.55f, 0.15f, 0.18f)), "ObstacleFill"),
            };
            m.ObstacleFill.SetFloat("_Rim", 0.6f);
            m.PlaneGrid.SetFloat("_FillAlpha", 0.18f);
            return m;
        }

        static GameObject CreatePlanePrefab(Mats m)
        {
            var go = new GameObject("ARPlane (grid)");
            go.AddComponent<ARPlane>();
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m.PlaneGrid;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = m.Line;
            lr.widthMultiplier = 0.004f;
            lr.loop = true;
            lr.useWorldSpace = false;
            lr.startColor = lr.endColor = new Color(0.6f, 0.85f, 1f, 0.9f);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<ARPlaneMeshVisualizer>();
            go.AddComponent<PlaneVisual>();
            var path = PrefabDir + "/ARPlaneGrid.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ------------------------------------------------------------------ scene

        static void CreateScene(Mats m, GameObject planePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.78f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.55f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.26f);
            RenderSettings.skybox = null;

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.75f;
            light.shadowBias = 0.02f;
            light.shadowNormalBias = 0.1f;
            lightGo.transform.rotation = Quaternion.Euler(62f, -35f, 0f);

            // AR Session
            var sessionGo = new GameObject("AR Session");
            var session = sessionGo.AddComponent<ARSession>();
            sessionGo.AddComponent<ARInputManager>();

            // XR Origin (Mobile AR)
            var originGo = new GameObject("XR Origin (Mobile AR)");
            var origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 20f;
            camGo.AddComponent<AudioListener>();
            var camMgr = camGo.AddComponent<ARCameraManager>();
            camMgr.autoFocusRequested = true;
            camGo.AddComponent<ARCameraBackground>();
            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            var pos = new InputAction("Position", binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3");
            pos.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rot = new InputAction("Rotation", binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion");
            rot.AddBinding("<HandheldARInputDevice>/deviceRotation");
            tpd.positionInput = new InputActionProperty(pos);
            tpd.rotationInput = new InputActionProperty(rot);
            var occ = camGo.AddComponent<AROcclusionManager>();
            occ.requestedEnvironmentDepthMode = EnvironmentDepthMode.Medium;
            occ.environmentDepthTemporalSmoothingRequested = true;
            occ.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.PreferEnvironmentOcclusion;

            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            var raycaster = originGo.AddComponent<ARRaycastManager>();
            var planes = originGo.AddComponent<ARPlaneManager>();
            planes.planePrefab = planePrefab;
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            var anchors = originGo.AddComponent<ARAnchorManager>();

            // UI event system (Input System)
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            // Game root
            var game = new GameObject("Marble Rush");
            game.SetActive(false);
            var assets = game.AddComponent<GameAssets>();
            assets.Track = m.Track; assets.Rail = m.Rail; assets.Start = m.Start; assets.Goal = m.Goal;
            assets.GoalInner = m.GoalInner; assets.Flag = m.Flag; assets.Marble = m.Marble; assets.Bumper = m.Bumper;
            assets.BumperTop = m.BumperTop; assets.Booster = m.Booster; assets.BoosterArrow = m.BoosterArrow;
            assets.Coin = m.Coin; assets.Gate = m.Gate; assets.Switch = m.Switch; assets.Fence = m.Fence;
            assets.Ghost = m.Ghost; assets.ShadowCatcher = m.ShadowCatcher; assets.Grid = m.Grid; assets.Line = m.Line;
            assets.Particle = m.Particle; assets.ObstacleFill = m.ObstacleFill;
            game.AddComponent<AudioManager>();
            var gestures = game.AddComponent<GestureInput>();
            var ar = game.AddComponent<ARServices>();
            ar.Session = session; ar.Origin = origin; ar.Raycaster = raycaster; ar.Planes = planes; ar.Anchors = anchors;
            ar.Occlusion = occ; ar.CameraManager = camMgr; ar.Cam = cam; ar.MainLight = light;
            var scanner = game.AddComponent<ObstacleScanner>();
            scanner.AR = ar;
            var gm = game.AddComponent<GameManager>();
            var build = game.AddComponent<BuildController>();
            build.Game = gm; build.Gestures = gestures;
            var ui = game.AddComponent<UIManager>();
            ui.Game = gm;
            gm.AR = ar; gm.Build = build; gm.Gestures = gestures; gm.UI = ui; gm.Scanner = scanner;
            game.SetActive(true);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
