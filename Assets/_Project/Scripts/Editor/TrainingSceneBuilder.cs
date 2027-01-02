using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AfterHour.Core;
using AfterHour.ML;

namespace AfterHour.Editor
{
    /// <summary>
    /// Builds the ML training scene reproducibly: a TrainingArena prefab (Arena + TrainingArena +
    /// TrainingConfig, wired to GameConfig.asset) and Training.unity with N copies laid out in a grid,
    /// each with its own seed, a top-down camera and a light - no UI, no audio. Also holds the menu
    /// items that toggle the AFTERHOUR_ML scripting define and the UseMl switch of the prefab.
    /// This file must compile without the define, so it only touches the define-free Contract types.
    /// Menu: Tools/AfterHour/Build Training Scene. Batch: -executeMethod AfterHour.Editor.TrainingSceneBuilder.BuildAll
    /// </summary>
    public static class TrainingSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Training.unity";
        public const string PrefabDir = "Assets/_Project/Prefabs/Training";
        public const string PrefabPath = PrefabDir + "/TrainingArena.prefab";
        public const string MlDefine = "AFTERHOUR_ML";
        public const int DefaultArenas = 8;
        const float CellW = 18f, CellH = 11f;       // world units; an arena is 16 x 9

        [MenuItem("Tools/AfterHour/Build Training Scene")]
        public static void BuildAll() => Build(DefaultArenas);

        public static void Build(int arenas)
        {
            var cfg = SceneBuilder.BuildConfigAsset();
            var prefab = BuildPrefab(cfg);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int cols = Mathf.CeilToInt(Mathf.Sqrt(arenas)), rows = Mathf.CeilToInt(arenas / (float)cols);
            var root = new GameObject("TrainingArenas").transform;
            for (int i = 0; i < arenas; i++)
            {
                int c = i % cols, r = i / cols;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.name = "TrainingArena_" + i;
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(c * CellW, 0f, -r * CellH);
                var ta = go.GetComponent<TrainingArena>();
                ta.Seed = 1000 + i * 7919;
                EditorUtility.SetDirty(ta);
                PrefabUtility.RecordPrefabInstancePropertyModifications(ta);
            }
            BuildCameraAndLight(cols, rows);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[AfterHour] Training scene built: " + ScenePath + " (" + arenas + " arenas)");
        }

        static GameObject BuildPrefab(GameConfigAsset cfg)
        {
            Directory.CreateDirectory(PrefabDir);
            var go = new GameObject("TrainingArena");
            var arena = go.AddComponent<Arena>();
            arena.AutoTick = true;
            var ta = go.AddComponent<TrainingArena>();
            ta.ConfigAsset = cfg;
            go.AddComponent<TrainingConfig>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static void BuildCameraAndLight(int cols, int rows)
        {
            float w = (cols - 1) * CellW + 16f, h = (rows - 1) * CellH + 9f;
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(h * 0.5f, w * 0.5f / (16f / 9f)) + 1f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.08f);
            cam.transform.position = new Vector3(w * 0.5f, 50f, -h * 0.5f);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(60f, 20f, 0f);
        }

        // ------------------------------------------------------------ ML toggles (no ML-Agents types here)

        /// <summary>
        /// Builds the standalone training app (Training.unity only, Apple Silicon) that mlagents-learn starts with
        /// --env. Needs the AFTERHOUR_ML define, so run it on a project copy (tools/ml/build_training.sh does that
        /// and keeps this repo define-free). Output: AH_TRAIN_OUT or Builds/Training/AfterHourTraining.app.
        /// The app plays scripted until mlagents-learn passes -afterhourTrain (see TrainingConfig.ApplyCommandLine).
        /// </summary>
        [MenuItem("Tools/AfterHour/ML/Build Training App")]
        public static void BuildTrainingApp()
        {
            if (!PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Contains(MlDefine))
            {
                Debug.LogError("[AfterHour] Build Training App needs the " + MlDefine + " define (Tools > AfterHour > ML > Enable ML define).");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (!BuildTools.SetMacArchitecture(UnityEditor.Build.OSArchitecture.ARM64))
            {
                Debug.LogError("[AfterHour] Build Training App needs Unity's Mac build support (Unity Hub > Installs > Add modules).");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            BuildAll();
            string outPath = System.Environment.GetEnvironmentVariable("AH_TRAIN_OUT");
            if (string.IsNullOrEmpty(outPath)) outPath = "Builds/Training/AfterHourTraining.app";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            });
            Debug.Log("[AfterHour] Training app " + report.summary.result + ": " + outPath);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        [MenuItem("Tools/AfterHour/ML/Enable ML define")]
        public static void EnableMlDefine() => SetDefine(true);

        [MenuItem("Tools/AfterHour/ML/Disable ML define")]
        public static void DisableMlDefine() => SetDefine(false);

        /// <summary>Adds or removes AFTERHOUR_ML in the scripting defines of Standalone and the selected build target.</summary>
        public static void SetDefine(bool on)
        {
            var targets = new[] { NamedBuildTarget.Standalone, NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup) };
            foreach (var t in targets)
            {
                var list = new System.Collections.Generic.List<string>(PlayerSettings.GetScriptingDefineSymbols(t).Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries));
                bool has = list.Contains(MlDefine);
                if (on && !has) list.Add(MlDefine);
                if (!on && has) list.Remove(MlDefine);
                PlayerSettings.SetScriptingDefineSymbols(t, string.Join(";", list));
            }
            Debug.Log("[AfterHour] " + MlDefine + (on ? " enabled" : " disabled") + " (scripts recompile)");
        }

        [MenuItem("Tools/AfterHour/ML/Toggle UseMl in training prefab")]
        public static void ToggleUseMl()
        {
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var cfg = contents.GetComponent<TrainingConfig>();
                cfg.UseMl = !cfg.UseMl;
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                Debug.Log("[AfterHour] TrainingConfig.UseMl = " + cfg.UseMl + " in " + PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }
    }
}
