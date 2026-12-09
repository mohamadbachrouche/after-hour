using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace AfterHour.UI.Editor
{
    /// <summary>
    /// Builds the two TMP font assets of the HTML-style UI (Cascadia Mono regular + bold, SIL OFL) under
    /// Resources/Original: "CascadiaMono-UI SDF" and "CascadiaMono-UI-Bold SDF". Each carries material variants
    /// for the CSS text-shadow of the original (black glow for the HUD, red glow for the banner). Regular and
    /// bold are linked so that rich-text &lt;b&gt; switches weight. Menu: Tools > AfterHour > Build UI Fonts;
    /// batch: -executeMethod AfterHour.UI.Editor.OriginalUiFontBuilder.Build. Why: the original's font stack
    /// resolves to Cascadia Mono; the world texts use their own asset, so ours has a distinct name.
    /// </summary>
    public static class OriginalUiFontBuilder
    {
        const string Dir = "Assets/_Project/Resources/Original/";
        const string FontDir = "Assets/_Project/Art/Original/Fonts/";

        [MenuItem("Tools/AfterHour/Build UI Fonts")]
        public static void Build()
        {
            var reg = Make("CascadiaMono-UI SDF", FontDir + "CascadiaMono-Regular.ttf");
            var bold = Make("CascadiaMono-UI-Bold SDF", FontDir + "CascadiaMono-Bold.ttf");
            if (reg == null || bold == null) { Debug.LogError("OriginalUiFontBuilder: missing Cascadia Mono TTF"); return; }
            // <b> in rich text: weight table slot 7 (700) -> the bold asset, slot 4 (400) -> itself
            var wt = reg.fontWeightTable;
            wt[4].regularTypeface = reg; wt[7].regularTypeface = bold;
            var wb = bold.fontWeightTable;
            wb[4].regularTypeface = bold; wb[7].regularTypeface = bold;
            EditorUtility.SetDirty(reg); EditorUtility.SetDirty(bold);
            AssetDatabase.SaveAssets();
            Debug.Log("OriginalUiFontBuilder: created " + Dir + "CascadiaMono-UI SDF.asset and CascadiaMono-UI-Bold SDF.asset");
        }

        static TMP_FontAsset Make(string name, string ttf)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
            if (font == null) return null;
            var path = Dir + name + ".asset";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            Directory.CreateDirectory(Dir);
            var fa = TMP_FontAsset.CreateFontAsset(font, 56, 20, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = name;
            AssetDatabase.CreateAsset(fa, path);
            fa.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            if (fa.atlasTextures != null)
                for (int i = 0; i < fa.atlasTextures.Length; i++) { fa.atlasTextures[i].name = name + " Atlas " + i; AssetDatabase.AddObjectToAsset(fa.atlasTextures[i], fa); }
            // text-shadow: 0 0 0.3cqw #000, 0 0 0.3cqw #000 (HUD) and 0 0 1cqw #e61e30, 0 0 0.3cqw #000 (banner)
            AddVariant(fa, name + " Shadow", new Color(0, 0, 0, 1f), 0.55f, 0.6f);
            AddVariant(fa, name + " Glow", new Color(0.902f, 0.118f, 0.188f, 1f), 0.6f, 1f);
            // pre-populate the characters the UI uses so the first frame does not stall; the atlas stays dynamic
            var sb = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) sb.Append(c);
            sb.Append("äöüßÄÖÜ×÷−–—…·•■✓→←↑↓");
            fa.TryAddCharacters(sb.ToString(), out _);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        static void AddVariant(TMP_FontAsset fa, string name, Color underlay, float dilate, float softness)
        {
            var m = new Material(fa.material) { name = name };
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", underlay);
            m.SetFloat("_UnderlayOffsetX", 0f); m.SetFloat("_UnderlayOffsetY", 0f);
            m.SetFloat("_UnderlayDilate", dilate); m.SetFloat("_UnderlaySoftness", softness);
            AssetDatabase.AddObjectToAsset(m, fa);
        }
    }
}
