using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AfterHour.Editor
{
    /// <summary>
    /// One-click (and batch-mode) project configuration: URP asset + renderer, linear colour,
    /// new Input System, player/build settings for the macOS app.
    /// Why: the project must rebuild reproducibly from code (SPEC §5), not from hand-made settings.
    /// Batch: -executeMethod AfterHour.Editor.ProjectSetup.Run
    /// </summary>
    public static class ProjectSetup
    {
        public const string SettingsDir = "Assets/_Project/Settings";
        public const string UrpAssetPath = SettingsDir + "/AfterHour_URP.asset";
        public const string AppIconPath = "Assets/_Project/Art/Logo/app_icon.png";   // made by tools/logo/make_icon.py
        public const string RendererPath = SettingsDir + "/AfterHour_Renderer.asset";

        [MenuItem("Tools/AfterHour/Setup Project Settings")]
        public static void Run()
        {
            Directory.CreateDirectory(SettingsDir);
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urp == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                ResourceReloader.TryReloadAllNullIn(renderer, "Packages/com.unity.render-pipelines.universal");
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp, UrpAssetPath);
            }
            urp.supportsHDR = true;
            // performance budget for a MacBook Air M3 at 1920 px (60 fps): no MSAA (FXAA on the camera),
            // one shadow cascade, short shadow distance, max 4 additional lights per object
            urp.msaaSampleCount = 1;
            urp.renderScale = 1f;
            urp.shadowDistance = 40f;
            urp.shadowCascadeCount = 1;
            urp.maxAdditionalLightsCount = 4;
            urp.supportsCameraDepthTexture = false;   // nothing samples scene depth; saves a depth copy
            urp.supportsCameraOpaqueTexture = false;
            EditorUtility.SetDirty(urp);

            GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
                QualitySettings.vSyncCount = 1;
            }

            PlayerSettings.colorSpace = ColorSpace.Linear;
            // ~50 skinned characters on screen in late waves: skin on the GPU (compute), not the CPU
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.graphicsJobs = true;
            PlayerSettings.enableFrameTimingStats = true;   // CPU/GPU frame timings for the -afterhourDiag log
            PlayerSettings.companyName = "HTW Berlin – After Hour Team";
            PlayerSettings.productName = "After Hour";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "de.htw.afterhour");
            PlayerSettings.bundleVersion = "1.0.0";
            // Unknown = the default icon, used by every platform without its own
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            else Debug.LogError("[AfterHour] App icon missing: " + AppIconPath);
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false;
            // new Input System only (enum: 0 old, 1 new, 2 both)
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop != null) { prop.intValue = 1; so.ApplyModifiedPropertiesWithoutUndo(); }

            Time.fixedDeltaTime = 0.02f;   // 50 steps per second: networks and balance numbers were made with it
            AssetDatabase.SaveAssets();
            Debug.Log("[AfterHour] Project settings applied.");
        }
    }
}
