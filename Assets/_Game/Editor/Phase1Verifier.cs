using System;
using System.IO;
using FpsGame.Weapons;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    public static class Phase1Verifier
    {
        private const string ScenePath = "Assets/_Game/Scenes/Phase1_Sandbox.unity";
        private const string ApkOutputPath = "Builds/Android/MobileTacticalFPS_Phase1.apk";

        public static void VerifySceneAndBuildApk()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                // 1. Verify EventSystem + InputSystemUIInputModule + CanvasScaler + SafeAreaFitter + Multi-touch
                EventSystem[] eventSystems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
                bool hasInputSystemModule = eventSystems.Length == 1 && eventSystems[0].GetComponent<InputSystemUIInputModule>() != null;
                bool hasLegacyStandalone = eventSystems.Length > 0 && eventSystems[0].GetComponent<StandaloneInputModule>() != null;

                CanvasScaler scaler = UnityEngine.Object.FindAnyObjectByType<CanvasScaler>();
                bool scalerOk = scaler
                                && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                                && Mathf.Approximately(scaler.referenceResolution.x, 1920f)
                                && Mathf.Approximately(scaler.referenceResolution.y, 1080f)
                                && Mathf.Approximately(scaler.matchWidthOrHeight, 0.5f);

                SafeAreaFitter safeArea = UnityEngine.Object.FindAnyObjectByType<SafeAreaFitter>(FindObjectsInactive.Include);
                VirtualJoystick joystick = UnityEngine.Object.FindAnyObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
                TouchLookArea lookArea = UnityEngine.Object.FindAnyObjectByType<TouchLookArea>(FindObjectsInactive.Include);
                if (!safeArea || !joystick || !lookArea)
                {
                    var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
                    if (canvas)
                    {
                        safeArea = safeArea ?? canvas.GetComponentInChildren<SafeAreaFitter>(true);
                        joystick = joystick ?? canvas.GetComponentInChildren<VirtualJoystick>(true);
                        lookArea = lookArea ?? canvas.GetComponentInChildren<TouchLookArea>(true);
                    }
                }

                // 2. Verify zero missing scripts & zero magenta materials in scene
                int missingScripts = 0;
                int magentaSlots = 0;
                foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                {
                    foreach (Component comp in go.GetComponents<Component>())
                    {
                        if (comp == null)
                            missingScripts++;
                    }

                    Renderer r = go.GetComponent<Renderer>();
                    if (r)
                    {
                        foreach (Material m in r.sharedMaterials)
                        {
                            if (!m || !m.shader || m.shader.name.Contains("InternalError"))
                                magentaSlots++;
                        }
                    }
                }

                // 3. Configure Android IL2CPP + ARM64 & Build APK
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;

                Directory.CreateDirectory(Path.GetDirectoryName(ApkOutputPath) ?? "Builds/Android");

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = ApkOutputPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;

                long apkBytes = File.Exists(ApkOutputPath) ? new FileInfo(ApkOutputPath).Length : 0;

                Debug.Log($"[Phase1Verify] SCENE EventSystemCount={eventSystems.Length} InputSystemUI={hasInputSystemModule} Standalone={hasLegacyStandalone} ScalerOK={scalerOk} SafeArea={(safeArea != null)} Joystick={(joystick != null)} LookArea={(lookArea != null)} MissingScripts={missingScripts} MagentaSlots={magentaSlots}");
                Debug.Log($"[Phase1Verify] ANDROID_BUILD Result={summary.result} Errors={summary.totalErrors} Warnings={summary.totalWarnings} Duration={summary.totalTime.TotalSeconds:F1}s SizeBytes={apkBytes} SizeMB={apkBytes / (1024f * 1024f):F2} Backend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)} Arch={PlayerSettings.Android.targetArchitectures}");

                bool ok = hasInputSystemModule && !hasLegacyStandalone && scalerOk && safeArea != null && joystick != null && lookArea != null
                          && missingScripts == 0 && magentaSlots == 0
                          && summary.result == BuildResult.Succeeded && summary.totalErrors == 0 && apkBytes > 0;

                EditorApplication.Exit(ok ? 0 : 1);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        public static void VerifySceneOnly()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            EventSystem[] eventSystems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
            bool hasInputSystemModule = eventSystems.Length == 1 && eventSystems[0].GetComponent<InputSystemUIInputModule>() != null;
            bool hasLegacyStandalone = eventSystems.Length > 0 && eventSystems[0].GetComponent<StandaloneInputModule>() != null;
            CanvasScaler scaler = UnityEngine.Object.FindAnyObjectByType<CanvasScaler>();
            bool scalerOk = scaler && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                            && Mathf.Approximately(scaler.referenceResolution.x, 1920f)
                            && Mathf.Approximately(scaler.referenceResolution.y, 1080f)
                            && Mathf.Approximately(scaler.matchWidthOrHeight, 0.5f);
            SafeAreaFitter safeArea = canvas ? canvas.GetComponentInChildren<SafeAreaFitter>(true) : null;
            VirtualJoystick joystick = canvas ? canvas.GetComponentInChildren<VirtualJoystick>(true) : null;
            TouchLookArea lookArea = canvas ? canvas.GetComponentInChildren<TouchLookArea>(true) : null;
            int missingScripts = 0;
            int magentaSlots = 0;
            foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
            {
                foreach (Component comp in go.GetComponents<Component>())
                    if (comp == null) missingScripts++;
                Renderer r = go.GetComponent<Renderer>();
                if (r)
                    foreach (Material m in r.sharedMaterials)
                        if (!m || !m.shader || m.shader.name.Contains("InternalError")) magentaSlots++;
            }
            long apkBytes = File.Exists(ApkOutputPath) ? new FileInfo(ApkOutputPath).Length : 0;
            Debug.Log($"[Phase1Verify] SCENE EventSystemCount={eventSystems.Length} InputSystemUI={hasInputSystemModule} Standalone={hasLegacyStandalone} ScalerOK={scalerOk} SafeArea={(safeArea != null)} Joystick={(joystick != null)} LookArea={(lookArea != null)} MissingScripts={missingScripts} MagentaSlots={magentaSlots} ApkBytes={apkBytes}");
            bool ok = hasInputSystemModule && !hasLegacyStandalone && scalerOk && safeArea != null && joystick != null && lookArea != null && missingScripts == 0 && magentaSlots == 0 && apkBytes > 0;
            EditorApplication.Exit(ok ? 0 : 1);
        }

        [MenuItem("Tools/MobileTacticalFPS/Run Phase 1 Smoke Test (PlayMode)")]
        public static void RunPlayModeSmokeMenu()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }
    }
}
