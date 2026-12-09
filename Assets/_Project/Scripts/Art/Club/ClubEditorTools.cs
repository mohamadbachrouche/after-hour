#if UNITY_EDITOR
using System.IO;
using AfterHour.Core;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Art.Club
{
    /// <summary>
    /// Editor menus for the club: (re)creates the material templates in <c>Art/Club/Resources/Club</c> and builds a
    /// preview of the club into the open scene. Batch: <c>-executeMethod AfterHour.Art.Club.ClubEditorTools.CreateMaterials</c>.
    /// </summary>
    public static class ClubEditorTools
    {
        const string Dir = "Assets/_Project/Art/Club/Resources/Club";

        [MenuItem("Tools/AfterHour/Club/Create Material Templates")]
        public static void CreateMaterials()
        {
            Directory.CreateDirectory(Dir);
            Make("AH_ClubLit", "Universal Render Pipeline/Lit", m => { m.SetFloat("_Smoothness", 0.25f); });
            Make("AH_ClubLitEmissive", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_Smoothness", 0.3f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
            Make("AH_ClubUnlit", "Universal Render Pipeline/Unlit", m => { m.SetFloat("_Cull", 0f); });
            Make("AH_ClubUnlitAlpha", "Universal Render Pipeline/Unlit", m => Transparent(m, 5, 10));
            Make("AH_ClubUnlitAdd", "Universal Render Pipeline/Unlit", m => Transparent(m, 5, 1));
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("[AfterHour] club material templates created in " + Dir);
        }

        static void Transparent(Material m, int src, int dst)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", dst == 1 ? 2f : 0f);
            m.SetFloat("_SrcBlend", src); m.SetFloat("_DstBlend", dst); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 10f);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
            m.SetShaderPassEnabled("ShadowCaster", false);
        }

        static void Make(string name, string shader, System.Action<Material> setup)
        {
            string path = Dir + "/" + name + ".mat";
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError("shader not found: " + shader); return; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            setup(m);
            EditorUtility.SetDirty(m);
        }

        [MenuItem("Tools/AfterHour/Preview Club")]
        public static void PreviewClub()
        {
            var old = GameObject.Find("ClubPreview"); if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("ClubPreview");
            var arena = root.AddComponent<Arena>();
            arena.AutoTick = false; arena.WorldScale = 0.05f;
            arena.Initialise(GameConfig.Defaults(), 1);
            ClubBuilder.Build(arena, root.transform, null);
            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.Frame(new Bounds(new Vector3(16, 0, -9), new Vector3(32, 3, 18)), true);
        }
    }
}
#endif
