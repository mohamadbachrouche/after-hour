using System.IO;
using AfterHour.Art.Original;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace AfterHour.Art.Editor
{
    /// <summary>
    /// Builds Resources/Original/CascadiaMonoBoldSDF.asset: the TextMeshPro font of the in-canvas texts of the original
    /// (Phaser 'monospace' bold 10 px with a 3 px black stroke; Cascadia Mono Bold, SIL OFL). The black outline is baked
    /// into the material. Menu Tools/AfterHour/Build Original Font; batch <c>-executeMethod AfterHour.Art.Editor.OriginalFontBuilder.Build</c>.
    /// </summary>
    public static class OriginalFontBuilder
    {
        const string Ttf = "Assets/_Project/Art/Original/Fonts/CascadiaMono-Bold.ttf";
        const string Out = "Assets/_Project/Resources/Original/CascadiaMonoBoldSDF.asset";

        [MenuItem("Tools/AfterHour/Build Original Font")]
        public static void Build()
        {
            var imp = AssetImporter.GetAtPath(Ttf) as TrueTypeFontImporter;
            if (imp != null && !imp.includeFontData) { imp.includeFontData = true; imp.SaveAndReimport(); }
            var font = AssetDatabase.LoadAssetAtPath<Font>(Ttf);
            if (font == null) { Debug.LogError("OriginalFontBuilder: missing " + Ttf); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Out));
            if (File.Exists(Out)) AssetDatabase.DeleteAsset(Out);
            var fa = TMP_FontAsset.CreateFontAsset(font, 32, 6, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, true);
            fa.name = "CascadiaMonoBoldSDF";
            AssetDatabase.CreateAsset(fa, Out);
            fa.material.name = "CascadiaMonoBoldSDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            if (fa.atlasTextures != null)
                for (int i = 0; i < fa.atlasTextures.Length; i++)
                {
                    fa.atlasTextures[i].name = "CascadiaMonoBoldSDF Atlas " + i;
                    AssetDatabase.AddObjectToAsset(fa.atlasTextures[i], fa);
                }
            var m = fa.material;
            m.EnableKeyword("OUTLINE_ON");
            m.SetFloat("_OutlineWidth", 0.28f);        // Phaser strokeThickness 3 on a 10 px font
            m.SetColor("_OutlineColor", Color.black);
            m.SetFloat("_OutlineSoftness", 0f);
            var sb = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) sb.Append(c);
            sb.Append("äöüßÄÖÜ×–—…·•−");
            fa.TryAddCharacters(sb.ToString(), out _);
            EditorUtility.SetDirty(fa); EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("OriginalFontBuilder: created " + Out);
        }
    }
}
