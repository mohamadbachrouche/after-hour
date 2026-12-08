using System.IO;
using AfterHour.Core;
using AfterHour.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AfterHour.Editor
{
    /// <summary>
    /// Builds the playable game scene reproducibly: TMP essentials, GameConfig.asset (the 8 JSON files),
    /// Game.unity (GameRoot, camera, light, global post-processing volume, EventSystem) and the build settings.
    /// Menu: Tools/AfterHour/Build Game Scene. Batch: -executeMethod AfterHour.Editor.SceneBuilder.BuildAll
    /// </summary>
    public static class SceneBuilder
    {
        public const string ConfigDir = "Assets/_Project/Config";
        public const string ConfigAssetPath = ConfigDir + "/GameConfig.asset";
        public const string ScenePath = "Assets/_Project/Scenes/Game.unity";
        public const string VolumePath = "Assets/_Project/Settings/GlobalVolume.asset";
        const string TmpSettings = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        const string TmpPackage = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        [MenuItem("Tools/AfterHour/Build Game Scene")]
        public static void BuildAll()
        {
            EnsureTmpEssentials();
            EnsureMaterialTemplates();
            var cfg = BuildConfigAsset();
            BuildScene(cfg);
            Debug.Log("[AfterHour] Game scene built: " + ScenePath);
        }

        /// <summary>
        /// URP Lit material templates in Resources (plain + emissive). Runtime materials are cloned
        /// from them, which keeps the shader and its emission variant in player builds.
        /// </summary>
        public static void EnsureMaterialTemplates()
        {
            const string dir = "Assets/_Project/Resources/Materials";
            Directory.CreateDirectory(dir);
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var emissive in new[] { false, true })
            {
                var path = dir + (emissive ? "/AH_LitEmissive.mat" : "/AH_Lit.mat");
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
                m.shader = sh;
                m.SetFloat("_Smoothness", 0.15f);
                if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.white); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Imports the TMP essential resources (default font, shaders, settings) if they are missing.</summary>
        public static void EnsureTmpEssentials()
        {
            if (File.Exists(TmpSettings)) return;
            if (!File.Exists(Path.GetFullPath(TmpPackage))) { Debug.LogError("[AfterHour] TMP essentials package not found: " + TmpPackage); return; }
            // ImportPackage is asynchronous in batch mode (the editor would quit first), so unpack the .unitypackage ourselves.
            UnpackUnityPackage(Path.GetFullPath(TmpPackage));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[AfterHour] TMP essential resources imported.");
        }


        /// <summary>Minimal .unitypackage (tar.gz of GUID folders with asset / pathname / asset.meta) extractor.</summary>
        static void UnpackUnityPackage(string packagePath)
        {
            var assets = new System.Collections.Generic.Dictionary<string, byte[]>();
            using (var fs = File.OpenRead(packagePath))
            using (var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionMode.Decompress))
            {
                var header = new byte[512];
                while (ReadFully(gz, header, 512) == 512)
                {
                    string name = System.Text.Encoding.ASCII.GetString(header, 0, 100).TrimEnd('\0');
                    if (name.Length == 0) break;
                    string sizeStr = System.Text.Encoding.ASCII.GetString(header, 124, 11).Trim('\0', ' ');
                    long size = sizeStr.Length > 0 ? System.Convert.ToInt64(sizeStr, 8) : 0;
                    var data = new byte[size];
                    ReadFully(gz, data, (int)size);
                    long pad = (512 - size % 512) % 512;
                    if (pad > 0) ReadFully(gz, new byte[pad], (int)pad);
                    if (header[156] == (byte)'5' || size == 0 && !name.EndsWith("asset")) { if (size == 0) continue; }
                    assets[name.TrimStart('.', '/')] = data;
                }
            }
            foreach (var kv in assets)
            {
                if (!kv.Key.EndsWith("/pathname")) continue;
                string dir = kv.Key.Substring(0, kv.Key.Length - "pathname".Length);
                string path = System.Text.Encoding.UTF8.GetString(kv.Value).Split('\n')[0].Trim();
                if (!assets.TryGetValue(dir + "asset", out var body)) continue;     // folder entry
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, body);
                if (assets.TryGetValue(dir + "asset.meta", out var meta)) File.WriteAllBytes(path + ".meta", meta);
            }
        }

        static int ReadFully(Stream s, byte[] buf, int count)
        {
            int total = 0;
            while (total < count) { int n = s.Read(buf, total, count - total); if (n <= 0) break; total += n; }
            return total;
        }

        public static GameConfigAsset BuildConfigAsset()
        {
            AssetDatabase.Refresh();
            var asset = AssetDatabase.LoadAssetAtPath<GameConfigAsset>(ConfigAssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<GameConfigAsset>();
                AssetDatabase.CreateAsset(asset, ConfigAssetPath);
            }
            var files = new TextAsset[GameConfig.Files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                files[i] = AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigDir + "/" + GameConfig.Files[i]);
                if (files[i] == null) Debug.LogWarning("[AfterHour] config file missing: " + GameConfig.Files[i]);
            }
            asset.files = files;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static VolumeProfile BuildVolumeProfile()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (p == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(VolumePath));
                p = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(p, VolumePath);
            }
            if (!p.TryGet(out Bloom bloom)) bloom = p.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.0f); bloom.intensity.Override(0.6f); bloom.scatter.Override(0.6f);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        public static void BuildScene(GameConfigAsset cfg)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            cam.AddComponent<Camera>();
            cam.AddComponent<AudioListener>();
            cam.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            cam.transform.position = new Vector3(16f, 28f, -30f); cam.transform.rotation = Quaternion.Euler(55f, 0f, 0f);

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.1f; light.color = new Color(1f, 0.95f, 0.9f); light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(55f, -25f, 0f);

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = BuildVolumeProfile();

            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>();

            var rootGo = new GameObject("GameRoot");
            var root = rootGo.AddComponent<GameRoot>();
            root.Config = cfg;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }
    }
}
