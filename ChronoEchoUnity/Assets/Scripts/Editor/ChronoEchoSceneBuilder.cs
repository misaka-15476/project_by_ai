using System.Collections.Generic;
using System.IO;
using ChronoEcho.Presentation;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChronoEcho.Editor
{
    /// <summary>
    /// One-click scene generator and Windows standalone builder for 《CHRONO-ECHO // 时序回响》.
    /// Creates Assets/Scenes/Main.unity with Main Camera, CameraRig2D,
    /// WorldPresenter, ParallaxBackground2D, AudioSynthUnity, and GameBootstrap fully wired.
    /// </summary>
    public static class ChronoEchoSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string DefaultWindowsBuildExe = "../CHRONO-ECHO_Unity版/CHRONO-ECHO.exe";

        [MenuItem("CHRONO-ECHO/1. Build Playable Main Scene", false, 10)]
        public static void BuildPlayableMainScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            ConfigurePlayerSettings();
            EnsureFolderExists("Assets", "Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera + CameraRig2D
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(12f, 8f, -10f);

            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            Color bgColor;
            cam.backgroundColor = ColorUtility.TryParseHtmlString("#0F131D", out bgColor)
                ? bgColor
                : new Color(0.059f, 0.075f, 0.114f, 1f);
            cam.nearClipPlane = -20f;
            cam.farClipPlane = 50f;

            camGo.AddComponent<AudioListener>();
            CameraRig2D cameraRig = camGo.AddComponent<CameraRig2D>();
            cameraRig.TargetCamera = cam;

            // 2. Game Root (WorldPresenter + ParallaxBackground2D + AudioSynthUnity + GameBootstrap)
            GameObject rootGo = new GameObject("ChronoEchoGame");
            WorldPresenter presenter = rootGo.AddComponent<WorldPresenter>();
            ParallaxBackground2D parallax = rootGo.AddComponent<ParallaxBackground2D>();
            parallax.Bind(cameraRig, presenter);
            AudioSynthUnity audio = rootGo.AddComponent<AudioSynthUnity>();
            GameBootstrap bootstrap = rootGo.AddComponent<GameBootstrap>();

            // Wire serialized fields cleanly so references persist in the saved scene
            SerializedObject camRigSo = new SerializedObject(cameraRig);
            SerializedProperty targetCamProp = camRigSo.FindProperty("_targetCamera");
            if (targetCamProp != null) targetCamProp.objectReferenceValue = cam;
            camRigSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject parallaxSo = new SerializedObject(parallax);
            SerializedProperty pRig = parallaxSo.FindProperty("_rig");
            SerializedProperty pPres = parallaxSo.FindProperty("_presenter");
            if (pRig != null) pRig.objectReferenceValue = cameraRig;
            if (pPres != null) pPres.objectReferenceValue = presenter;
            parallaxSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject bootSo = new SerializedObject(bootstrap);
            SerializedProperty presenterProp = bootSo.FindProperty("_presenter");
            SerializedProperty camRigProp = bootSo.FindProperty("_cameraRig");
            SerializedProperty audioProp = bootSo.FindProperty("_audio");
            if (presenterProp != null) presenterProp.objectReferenceValue = presenter;
            if (camRigProp != null) camRigProp.objectReferenceValue = cameraRig;
            if (audioProp != null) audioProp.objectReferenceValue = audio;
            bootSo.ApplyModifiedPropertiesWithoutUndo();

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                Debug.LogError("[CHRONO-ECHO] Failed to save Main scene to " + ScenePath);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = rootGo;
            Debug.Log("[CHRONO-ECHO] Playable Main Scene built and added to Build Settings: " + ScenePath + " — Press Play to start!");
        }

        [MenuItem("CHRONO-ECHO/4. Build Windows Standalone (.exe)", false, 40)]
        public static void BuildWindowsStandalone()
        {
            BuildPlayableMainScene();

            string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", System.Environment.GetEnvironmentVariable("CHRONO_BUILD_PATH") ?? DefaultWindowsBuildExe));
            string outDir = Path.GetDirectoryName(exePath);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
            {
                Directory.CreateDirectory(outDir);
            }

            BuildPlayerOptions opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = System.Environment.GetEnvironmentVariable("CHRONO_V052_TEST") == "1"
                    ? new[] { "CE_V052_TEST" } : System.Array.Empty<string>(),
                options = BuildOptions.None
            };

            Debug.Log("[CHRONO-ECHO] Building Windows Standalone x64 to: " + exePath);
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[CHRONO-ECHO] Build SUCCEEDED! Output: " + exePath + " (" + summary.totalSize + " bytes, " + summary.totalTime.TotalSeconds.ToString("F1") + "s)");
            }
            else
            {
                Debug.LogError("[CHRONO-ECHO] Build FAILED: " + summary.result + " (errors: " + summary.totalErrors + ")");
                if (Application.isBatchMode) EditorApplication.Exit(2);
            }
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "CHRONO-ECHO Studio";
            PlayerSettings.productName = "CHRONO-ECHO";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
        }

        private static void EnsureFolderExists(string parent, string folderName)
        {
            string full = parent + "/" + folderName;
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].path == scenePath)
                {
                    list[i].enabled = true;
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                list.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
