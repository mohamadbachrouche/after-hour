using System.IO;
using AfterHour.Core;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Editor
{
    /// <summary>
    /// Editor tools for the shared JSON config: add new fields to the files and validate that the JSON loads.
    /// Batch: -executeMethod AfterHour.Editor.ConfigTools.ExportDefaults
    /// </summary>
    public static class ConfigTools
    {
        public const string ConfigDir = "Assets/_Project/Config";

        /// <summary>
        /// Writes the files again so that fields that are new in GameConfig.cs appear in them. Every number already in a file stays:
        /// the JSON files are the only place for the balance (ConfigSourceTests checks that the fallback in the code agrees).
        /// </summary>
        [MenuItem("Tools/AfterHour/Config/Add New Fields To Config Files")]
        public static void ExportDefaults()
        {
            var cfg = GameConfig.LoadFromFolder(ConfigDir);
            cfg.SaveToFolder(ConfigDir);
            AssetDatabase.Refresh();
            Debug.Log($"[AfterHour] Config files updated: {cfg.Economy.items.Length} items");
        }

        [MenuItem("Tools/AfterHour/Config/Validate Config")]
        public static void Validate()
        {
            var cfg = GameConfig.LoadFromFolder(ConfigDir);
            Debug.Log($"[AfterHour] Config OK: {cfg.Economy.items.Length} items, {cfg.Enemies.types.Length} enemy types, {cfg.Waves.bands.Length} wave bands");
        }
    }
}
