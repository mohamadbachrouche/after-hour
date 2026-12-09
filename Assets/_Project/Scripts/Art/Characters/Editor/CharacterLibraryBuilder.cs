using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Art.Editor
{
    /// <summary>
    /// Editor menu <c>Tools/AfterHour/Build Character Library</c> (batch: <c>-executeMethod AfterHour.Art.Editor.CharacterLibraryBuilder.Build</c>):
    /// imports the character GLBs (glTFast, legacy animation), creates the three Toon material templates in
    /// Resources/Materials and writes Resources/CharacterLibrary.asset referencing the models by role key.
    /// </summary>
    public static class CharacterLibraryBuilder
    {
        const string ShaderPath = "Assets/_Project/Art/Shaders/AfterHourToon.shader";
        const string MaterialDir = "Assets/_Project/Resources/Materials";
        const string LibraryPath = "Assets/_Project/Resources/CharacterLibrary.asset";

        [MenuItem("Tools/AfterHour/Build Character Library")]
        public static void Build()
        {
            CharacterImportSettings.DisableJobDebugger();
            AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceUpdate);
            BuildMaterials();

            var lib = AssetDatabase.LoadAssetAtPath<CharacterLibrary>(LibraryPath);
            if (lib == null) { lib = ScriptableObject.CreateInstance<CharacterLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); }
            lib.Entries = new List<CharacterLibrary.Entry>();
            var report = new StringBuilder("[AfterHour] Character library:\n");
            int failed = 0;
            foreach (var role in CharacterModels.AllRoles)
            {
                string path = CharacterImportSettings.Folder + role + "/" + role + ".glb";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var anim = go != null ? go.GetComponentInChildren<Animation>(true) : null;
                if (go == null || anim == null)
                {
                    Debug.LogError("[AfterHour] character model '" + role + "' missing or has no legacy Animation (" + path + ")");
                    failed++; continue;
                }
                int clips = 0; foreach (AnimationState s in anim) clips++;
                lib.Entries.Add(new CharacterLibrary.Entry { Key = role, Model = go });
                report.AppendLine("  " + role + ": " + clips + " clips");
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log(report.ToString() + (failed == 0 ? "[AfterHour] CHARACTER LIBRARY: OK" : "[AfterHour] CHARACTER LIBRARY: FAILED"));
            if (failed > 0 && Application.isBatchMode) EditorApplication.Exit(1);
        }

        static void BuildMaterials()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) { Debug.LogError("[AfterHour] toon shader not found: " + ShaderPath); return; }
            Directory.CreateDirectory(MaterialDir);
            MakeMat("ToonChar", shader, m => { });
            MakeMat("ToonCharEmissive", shader, m =>
            {
                m.SetFloat("_RimStrength", 0.9f); m.SetFloat("_OutlineWidth", 0f); m.SetColor("_EmissionColor", Color.black);
            });
            MakeMat("ToonProp", shader, m =>
            {
                m.SetFloat("_Bands", 2f); m.SetFloat("_RimStrength", 0.3f); m.SetFloat("_OutlineWidth", 1.6f);
                m.SetColor("_RimColor", new Color(0.6f, 0.7f, 1.2f));
            });
        }

        static void MakeMat(string name, Shader shader, System.Action<Material> tweak)
        {
            string path = MaterialDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetColor("_BaseColor", Color.white);
            tweak(m);
            EditorUtility.SetDirty(m);
        }
    }
}
