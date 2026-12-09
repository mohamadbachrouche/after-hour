using System.IO;
using UnityEditor;
using UnityEngine;

namespace AfterHour.ML.Editor
{
    /// <summary>
    /// Editor helper (only compiled with AFTERHOUR_ML): creates the <see cref="MLModels"/> asset at the
    /// path the runtime loads (Resources/ML/MLModels) and selects it, so trained .onnx models can be
    /// dropped into its fields. See docs/ML_CONTRACT.md.
    /// </summary>
    public static class MLModelsMenu
    {
        const string Path_ = "Assets/_Project/Resources/ML/MLModels.asset";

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
