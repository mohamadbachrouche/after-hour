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
        public static void BuildMac() => BuildStandalone("Builds/Mac/AfterHour.app", BuildTarget.StandaloneOSX, UnityEditor.Build.OSArchitecture.ARM64);

        /// <summary>Apple Silicon + Intel in one .app (for teammates on Intel Macs). → Builds/MacUniversal/AfterHour.app</summary>
        [MenuItem("Tools/AfterHour/Build macOS Universal App")]
        public static void BuildMacUniversal() => BuildStandalone("Builds/MacUniversal/AfterHour.app", BuildTarget.StandaloneOSX, UnityEditor.Build.OSArchitecture.x64ARM64);

        /// <summary>Windows 64-bit. Needs the "Windows Build Support (Mono)" module in Unity Hub. → Builds/Windows/AfterHour.exe</summary>
        [MenuItem("Tools/AfterHour/Build Windows")]
        public static void BuildWindows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                Debug.LogError("[AfterHour] Windows build support is not installed. In Unity Hub: Installs > 6000.0.66f1 > Add modules > 'Windows Build Support (Mono)', then retry.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            BuildStandalone("Builds/Windows/AfterHour.exe", BuildTarget.StandaloneWindows64, null);
        }

        /// <summary>Browser build. → Builds/WebGL/ (index.html + Build/). Gzip + JS decompression fallback so it works on any
        /// static server (also python -m http.server, which sends no Content-Encoding header); single-threaded (no COOP/COEP headers needed).</summary>
        [MenuItem("Tools/AfterHour/Build WebGL")]
        public static void BuildWebGL()
        {
            PrepareContent(BuildTarget.WebGL);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.defaultWebScreenWidth = 960; PlayerSettings.defaultWebScreenHeight = 540;   // 16:9 like the original's 640x360 canvas
            Run("Builds/WebGL", BuildTarget.WebGL);
        }

        static void BuildStandalone(string path, BuildTarget target, UnityEditor.Build.OSArchitecture? arch)
        {
            PrepareContent(target);
            if (arch.HasValue) UnityEditor.OSXStandalone.UserBuildSettings.architecture = arch.Value;
            Run(path, target);
        }

        // Rebuilds the scene + audio index + Addressables so the build always matches the code/config.
        static void PrepareContent(BuildTarget target)
        {
            // Addressables (localization tables) are built for the ACTIVE target: switch first, or a Mac build
            // ships the bundles of the last WebGL build and logs "missing …/aa/WebGL/localization-*.bundle"
            if (EditorUserBuildSettings.activeBuildTarget != target)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(target), target);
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
        }

        static void Run(string path, BuildTarget target)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = target,
                // AH_DEV=1 → development build (profiler markers for the -afterhourDiag hitch log)
                options = System.Environment.GetEnvironmentVariable("AH_DEV") == "1" ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[AfterHour] Build {report.summary.result}: {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors, {report.summary.totalTime}");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
