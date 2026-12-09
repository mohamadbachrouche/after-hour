using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AfterHour.Editor
{
    /// <summary>
    /// Reproducible player builds. Batch: -executeMethod AfterHour.Editor.BuildTools.BuildMac
    /// → Builds/Mac/AfterHour.app (Apple Silicon). Rebuilds the scene first so the build always
    /// matches the code/config.
    /// </summary>
    public static class BuildTools
    {
        [MenuItem("Tools/AfterHour/Build macOS App")]
        public static void BuildMac()
        {
            SceneBuilder.BuildAll();
            // The audio index is what puts every clip into the player; refuse to ship a silent build.
            if (!AfterHour.Audio.Editor.AudioImportPostprocessor.RebuildLibrary())
            {
                Debug.LogError("[AfterHour] Build aborted: audio library is empty or incomplete.");
                EditorApplication.Exit(1); return;
            }
            // Unity Localization string tables live in Addressables: build that content into the player
            UnityEditor.AddressableAssets.Settings.AddressableAssetSettings.BuildPlayerContent(out var addr);
            if (!string.IsNullOrEmpty(addr.Error)) Debug.LogError("[AfterHour] Addressables build failed: " + addr.Error);
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = "Builds/Mac/AfterHour.app",
                target = BuildTarget.StandaloneOSX,
                // AH_DEV=1 → development build (profiler markers for the -afterhourDiag hitch log)
                options = System.Environment.GetEnvironmentVariable("AH_DEV") == "1" ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[AfterHour] Build {report.summary.result}: {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors, {report.summary.totalTime}");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
