using System.IO;
using UnityEditor;
using UnityEngine;

namespace AfterHour.ML.Editor
{
    /// <summary>
    /// Editor helper (only compiled with AFTERHOUR_ML): creates the <see cref="MLModels"/> asset at the
    /// path the runtime loads (Resources/ML/MLModels) and selects it, so trained .onnx models can be
    /// dropped into its fields. See docs/ML_CONTRACT.md. <see cref="AssignModels"/> fills it from the trained
    /// models in Assets/_Project/ML/Models (AfterHourPartner.onnx, AfterHourVampire.onnx, ...); the training app
    /// build calls it, so a trained role can play while another role trains (-afterhourInfer).
    /// </summary>
    public static class MLModelsMenu
    {
        const string Path_ = "Assets/_Project/Resources/ML/MLModels.asset";

        const string ModelDir = "Assets/_Project/ML/Models";

        /// <summary>Puts every Models/AfterHour&lt;Role&gt;.onnx into the MLModels asset (creates it if needed).</summary>
        [MenuItem("Tools/AfterHour/ML/Assign trained models")]
        public static void AssignModels()
        {
            AssetDatabase.Refresh();
            var asset = AssetDatabase.LoadAssetAtPath<MLModels>(Path_);
            if (asset == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path_));
                asset = ScriptableObject.CreateInstance<MLModels>();
                AssetDatabase.CreateAsset(asset, Path_);
            }
            asset.Partner = Load(AgentRole.Partner);
            asset.Vampire = Load(AgentRole.Vampire);
            asset.Boss = Load(AgentRole.Boss);
            asset.Player = Load(AgentRole.Player);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AfterHour] ML models: partner={(asset.Partner != null)} vampire={(asset.Vampire != null)} boss={(asset.Boss != null)} player={(asset.Player != null)}");
        }

        static Unity.InferenceEngine.ModelAsset Load(AgentRole role) =>
            AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>(ModelDir + "/" + MLContract.BehaviorName(role) + ".onnx");

        [MenuItem("Tools/AfterHour/ML/Create or select ML Models asset")]
        public static void CreateOrSelect()
        {
            var asset = AssetDatabase.LoadAssetAtPath<MLModels>(Path_);
            if (asset == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path_));
                asset = ScriptableObject.CreateInstance<MLModels>();
                AssetDatabase.CreateAsset(asset, Path_);
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }
    }
}
