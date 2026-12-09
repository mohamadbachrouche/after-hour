using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace AfterHour.UI.Editor
{
    /// <summary>
    /// Builds the chunky display font asset (Lilita One, OFL) as a dynamic-atlas TMP font in
    /// Resources/UI, with a thick dark outline and a drop shadow baked into its material. Run through
    /// the menu or <c>-executeMethod AfterHour.UI.Editor.UiFontBuilder.Build</c>. Why: UiTheme loads it
    /// from Resources so the whole UI shares one look without any scene wiring.
    /// </summary>
    public static class UiFontBuilder
    {
        const string Ttf = "Assets/_Project/Art/UI/Fonts/LilitaOne-Regular.ttf";
        const string Out = "Assets/_Project/Resources/UI/LilitaOneSDF.asset";

        [MenuItem("After Hour/Build UI font")]
        public static void Build()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(Ttf);
            if (font == null) { Debug.LogError("UiFontBuilder: missing " + Ttf); return; }
            if (File.Exists(Out)) AssetDatabase.DeleteAsset(Out);
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = "LilitaOneSDF";
            AssetDatabase.CreateAsset(fa, Out);
            fa.material.name = "LilitaOneSDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            if (fa.atlasTextures != null)
                for (int i = 0; i < fa.atlasTextures.Length; i++)
                {
                    fa.atlasTextures[i].name = "LilitaOneSDF Atlas " + i;
                    AssetDatabase.AddObjectToAsset(fa.atlasTextures[i], fa);
                }
            var m = fa.material;
            m.EnableKeyword("OUTLINE_ON"); m.EnableKeyword("UNDERLAY_ON");
            m.SetFloat("_OutlineWidth", 0.22f);
            m.SetColor("_OutlineColor", new Color(0.07f, 0.04f, 0.16f, 1f));
            m.SetFloat("_OutlineSoftness", 0.02f);
            m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.65f));
            m.SetFloat("_UnderlayOffsetX", 0.55f); m.SetFloat("_UnderlayOffsetY", -0.65f);
            m.SetFloat("_UnderlayDilate", 0.35f); m.SetFloat("_UnderlaySoftness", 0.3f);
            // Pre-populate common glyphs so the first frame does not stall; the atlas stays dynamic.
            var sb = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) sb.Append(c);
            sb.Append("äöüßÄÖÜ×–—…·•");
            fa.TryAddCharacters(sb.ToString(), out _);
            EditorUtility.SetDirty(fa); EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("UiFontBuilder: created " + Out);
        }
    }
}
