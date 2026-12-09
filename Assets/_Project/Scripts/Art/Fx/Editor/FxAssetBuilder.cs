using System.IO;
using AfterHour.Art.Fx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AfterHour.Art.Fx.Editor
{
    /// <summary>
    /// Creates the assets the club VFX need in <c>Resources/Fx</c>: additive + alpha materials of the
    /// FxUnlit shader and the two post-processing profiles (club look, damage vignette). Run through
    /// <c>Tools/AfterHour/Build Fx Assets</c> (or <c>-executeMethod AfterHour.Art.Fx.Editor.FxAssetBuilder.Build</c>).
    /// Why assets instead of runtime Shader.Find: materials in Resources keep the shader in player builds.
    /// </summary>
    public static class FxAssetBuilder
    {
        const string Dir = "Assets/_Project/Resources/Fx";

        [MenuItem("Tools/AfterHour/Build Fx Assets")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            var sh = Shader.Find("AfterHour/FxUnlit");
            if (sh == null) { Debug.LogError("[AfterHour] FxUnlit shader not found"); return; }
            Mat("FxAdditive", sh, 5, 1);
            Mat("FxAlpha", sh, 5, 10);
            Profile("ClubVolume", AfterHour.Art.Fx.Neon.ClubPostFx.ConfigureClub);   // only the Neon theme loads this asset
            Profile("DamageVolume", AfterHour.Art.Fx.Neon.ClubPostFx.ConfigureDamage);
            AssetDatabase.SaveAssets();
            Debug.Log("[AfterHour] Fx assets built.");
        }

        static void Mat(string name, Shader sh, int src, int dst)
        {
            string path = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetFloat("_SrcBlend", src); m.SetFloat("_DstBlend", dst);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
        }

        static void Profile(string name, System.Action<VolumeProfile> configure)
        {
            string path = Dir + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);        // rebuild from scratch so sub-assets are always valid
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            configure(p);
            foreach (var c in p.components) if (c != null && !AssetDatabase.Contains(c)) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
        }
    }
}
