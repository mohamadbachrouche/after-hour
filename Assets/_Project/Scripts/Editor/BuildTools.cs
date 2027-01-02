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
        const string FaviconPath = "tools/logo/favicon.ico";   // browser tab icon, made by tools/logo/make_icon.py

        [MenuItem("Tools/AfterHour/Build macOS App")]
        public static void BuildMac() => BuildStandalone("Builds/Mac/AfterHour.app", BuildTarget.StandaloneOSX, UnityEditor.Build.OSArchitecture.ARM64);

        /// <summary>Apple Silicon + Intel in one .app (for teammates on Intel Macs). → Builds/MacUniversal/AfterHour.app</summary>
        [MenuItem("Tools/AfterHour/Build macOS Universal App")]
        public static void BuildMacUniversal() => BuildStandalone("Builds/MacUniversal/AfterHour.app", BuildTarget.StandaloneOSX, UnityEditor.Build.OSArchitecture.x64ARM64);

        /// <summary>Windows 64-bit. Needs the "Windows Build Support (Mono)" module in Unity Hub. → Builds/Windows/AfterHour.exe.
        /// Batch mode: start Unity with <c>-buildTarget Win64</c>, so the target is active from the start.</summary>
        [MenuItem("Tools/AfterHour/Build Windows")]
        public static void BuildWindows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                Debug.LogError("[AfterHour] Windows build support is not installed. In Unity Hub: Installs > 6000.0.66f1 > Add modules > 'Windows Build Support (Mono)', then retry.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (!SetWindowsArchitectureX64()) { Fail("could not select 64-bit Intel/AMD for the Windows build."); return; }
            BuildStandalone("Builds/Windows/AfterHour.exe", BuildTarget.StandaloneWindows64, null);
        }

        // On an Apple Silicon Mac Unity defaults to ARM64 Windows, which normal PCs cannot run.
        static bool SetWindowsArchitectureX64() => SetArchitecture("UnityEditor.WindowsStandalone.UserBuildSettings", UnityEditor.Build.OSArchitecture.x64);

        /// <summary>Selects the CPU type of macOS builds. False = the "Mac Build Support" module is not installed.</summary>
        internal static bool SetMacArchitecture(UnityEditor.Build.OSArchitecture arch) => SetArchitecture("UnityEditor.OSXStandalone.UserBuildSettings", arch);

        // These settings live in the platform modules' own assemblies, so they are reached by reflection: the project
        // must compile on computers that don't have the module (Windows PCs without Mac support, the GitHub checks).
        static bool SetArchitecture(string settingsType, UnityEditor.Build.OSArchitecture arch)
        {
            var prop = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(settingsType))
                .FirstOrDefault(t => t != null)?.GetProperty("architecture");
            if (prop == null) return false;
            prop.SetValue(null, arch);
            return true;
        }

        static void Fail(string reason)
        {
            Debug.LogError("[AfterHour] Build aborted: " + reason);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }

        /// <summary>Browser build. → Builds/WebGL/ (index.html + Build/). Gzip + JS decompression fallback so it works on any
        /// static server (also python -m http.server, which sends no Content-Encoding header); single-threaded (no COOP/COEP headers needed).</summary>
        [MenuItem("Tools/AfterHour/Build WebGL")]
        public static void BuildWebGL()
        {
            if (!PrepareContent(BuildTarget.WebGL)) return;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.defaultWebScreenWidth = 960; PlayerSettings.defaultWebScreenHeight = 540;   // 16:9 like the original's 640x360 canvas
            if (!Run("Builds/WebGL", BuildTarget.WebGL)) return;
            // Unity's default web template always ships the Unity favicon: replace it with ours
            System.IO.File.Copy(FaviconPath, "Builds/WebGL/TemplateData/favicon.ico", true);
        }

        static void BuildStandalone(string path, BuildTarget target, UnityEditor.Build.OSArchitecture? arch)
        {
            if (arch.HasValue && !SetMacArchitecture(arch.Value)) { Fail("Mac build support is not installed. In Unity Hub: Installs > Add modules > 'Mac Build Support (Mono)', then retry."); return; }
            if (!PrepareContent(target)) return;
            Run(path, target);
        }

        // Rebuilds the scene + audio index + Addressables so the build always matches the code/config.
        // False = the content is incomplete and nothing may be built from it.
        static bool PrepareContent(BuildTarget target)
        {
            // Addressables (localization tables) are built for the ACTIVE target: switch first, or a Mac build
            // ships the bundles of the last WebGL build and logs "missing …/aa/WebGL/localization-*.bundle"
            if (EditorUserBuildSettings.activeBuildTarget != target)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(target), target);
            SceneBuilder.BuildAll();
            // The audio index is what puts every clip into the player; refuse to ship a silent build.
            if (!AfterHour.Audio.Editor.AudioImportPostprocessor.RebuildLibrary())
            {
                Fail("audio library is empty or incomplete."); return false;
            }
            // Unity Localization string tables live in Addressables: build that content into the player
            UnityEditor.AddressableAssets.Settings.AddressableAssetSettings.BuildPlayerContent(out var addr);
            if (!string.IsNullOrEmpty(addr.Error)) { Fail("the text tables (Addressables) failed: " + addr.Error); return false; }
            return true;
        }

        static bool Run(string path, BuildTarget target)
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
            if (report.summary.result == BuildResult.Succeeded) return true;
            Fail($"{target} build ended with \"{report.summary.result}\" ({report.summary.totalErrors} errors, see the messages above).");
            return false;
        }
    }
}
