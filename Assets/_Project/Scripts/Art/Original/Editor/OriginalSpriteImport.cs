using System.Collections.Generic;
using System.IO;
using AfterHour.Art.Original;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Art.Editor
{
    /// <summary>
    /// Import settings for the original pixel art (Assets/_Project/Art/Original/**.png): uncompressed RGBA, point
    /// filter, no mipmaps, clamp, readable off, non-power-of-two kept, 20 px per unit, alpha is transparency – so every
    /// pixel is exactly as extracted from the web game. Why a postprocessor: re-extracting never needs manual fixes.
    /// </summary>
    public sealed class OriginalSpriteImport : AssetPostprocessor
    {
        public const string Root = "Assets/_Project/Art/Original";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root) || !assetPath.EndsWith(".png")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.isReadable = assetPath.Contains("/Decor/") || assetPath.Contains("/Sprites/");   // runtime frame cuts / pixel tests
            ti.maxTextureSize = 4096;
            var ps = ti.GetDefaultPlatformTextureSettings();
            ps.format = TextureImporterFormat.RGBA32; ps.textureCompression = TextureImporterCompression.Uncompressed; ps.maxTextureSize = 4096;
            ti.SetPlatformTextureSettings(ps);
        }
    }

    /// <summary>
    /// Builds Resources/Original/SpriteLibrary.asset: every PNG under Art/Original/{Sprites,Icons,Decor,Generated}, keyed by
    /// file name (= the original texture key). Menu Tools/AfterHour/Build Original Sprite Library; batch
    /// <c>-executeMethod AfterHour.Art.Editor.OriginalSpriteLibraryBuilder.Build</c>.
    /// </summary>
    public static class OriginalSpriteLibraryBuilder
    {
        public const string LibraryPath = "Assets/_Project/Resources/Original/SpriteLibrary.asset";
        static readonly string[] Folders = { "Sprites", "Icons", "Decor", "Generated" };

        [MenuItem("Tools/AfterHour/Build Original Sprite Library")]
        public static void Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));
            AssetDatabase.Refresh();
            var keys = new List<string>(); var tex = new List<Texture2D>();
            var seen = new HashSet<string>();
            foreach (var f in Folders)
            {
                string dir = OriginalSpriteImport.Root + "/" + f;
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    string key = Path.GetFileNameWithoutExtension(path);
                    // icons keep their key; a texture key that exists twice (e.g. icon and sprite) keeps the first folder's
                    if (!seen.Add(key)) { Debug.LogWarning("[AfterHour] duplicate original texture key " + key + " (" + path + ") ignored"); continue; }
                    var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (t == null) continue;
                    keys.Add(key); tex.Add(t);
                }
            }
            var lib = AssetDatabase.LoadAssetAtPath<OriginalSpriteLibrary>(LibraryPath);
            if (lib == null) { lib = ScriptableObject.CreateInstance<OriginalSpriteLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); }
            lib.Keys = keys.ToArray(); lib.Textures = tex.ToArray();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("[AfterHour] Original sprite library: " + keys.Count + " textures");
        }
    }
}
