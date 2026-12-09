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
        /// Materials of the Original (Phaser) presentation in Resources/Original: normal alpha and additive blending of
        /// the AfterHour/OriginalSprite shader. Runtime code loads them, which keeps the shader in player builds.
        /// Also switches the project to Gamma colour space so blending matches the browser (sRGB maths, like Phaser).
        /// </summary>
        public static void EnsureMaterialTemplates()
        {
            const string dir = "Assets/_Project/Resources/Original";
            Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
            var sh = Shader.Find("AfterHour/OriginalSprite");
            if (sh == null) { Debug.LogError("[AfterHour] shader AfterHour/OriginalSprite not found"); return; }
            foreach (var (name, src, dst) in new[] { ("SpriteNormal", 5, 10), ("SpriteAdd", 5, 1) })
            {
                var path = dir + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
                m.shader = sh;
                m.SetFloat("_SrcBlend", src); m.SetFloat("_DstBlend", dst);
                m.renderQueue = 3000;
                EditorUtility.SetDirty(m);
            }
            if (PlayerSettings.colorSpace != ColorSpace.Gamma) PlayerSettings.colorSpace = ColorSpace.Gamma;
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

        public static void BuildScene(GameConfigAsset cfg)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            cam.AddComponent<Camera>();
            cam.AddComponent<AudioListener>();
            cam.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            cam.transform.position = new Vector3(16f, 50f, -9f); cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // CameraRig places it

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
