using UnityEditor;
using UnityEngine;

namespace AfterHour.Art.Editor
{
    /// <summary>
    /// Makes the glTFast import of the character GLBs reproducible: every .glb under Art/Characters is imported
    /// with <b>Legacy</b> animation (the clips become legacy AnimationClips on an Animation component, playable at runtime
    /// without an AnimatorController). Applied in OnPreprocessAsset so a fresh clone / reimport-all gives the same result.
    /// </summary>
    public sealed class CharacterImportSettings : AssetPostprocessor
    {
        public const string Folder = "Assets/_Project/Art/Characters/";
        const int AnimationLegacy = 1;   // GLTFast.AnimationMethod.Legacy

        /// <summary>
        /// glTFast 6.13 trips the job safety system on skinned meshes with several primitives (reads a vertex buffer that a
        /// scheduled job still writes). The data is correct; switching the Jobs Debugger off for the import avoids the exception.
        /// </summary>
        public static void DisableJobDebugger() => Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobDebuggerEnabled = false;

        void OnPreprocessAsset()
        {
            if (!assetPath.StartsWith(Folder) || !assetPath.EndsWith(".glb")) return;
            DisableJobDebugger();
            var so = new SerializedObject(assetImporter);
            var prop = so.FindProperty("importSettings.animationMethod");
            if (prop == null) { Debug.LogWarning("[AfterHour] glTFast importer has no importSettings.animationMethod property: " + assetPath); return; }
            bool changed = false;
            if (prop.intValue != AnimationLegacy) { prop.intValue = AnimationLegacy; changed = true; }
            var offscreen = so.FindProperty("instantiationSettings.skinUpdateWhenOffscreen");
            if (offscreen != null && !offscreen.boolValue) { offscreen.boolValue = true; changed = true; }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
