using System.IO;
using AfterHour.Core;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Editor
{
    /// <summary>
    /// Editor tools for the shared JSON config: export defaults (original web values from the C#
    /// schema + items extracted from the web game) and validate that the JSON loads.
    /// Batch: -executeMethod AfterHour.Editor.ConfigTools.ExportDefaults
    /// </summary>
    public static class ConfigTools
    {
        public const string ConfigDir = "Assets/_Project/Config";

        [MenuItem("Tools/AfterHour/Config/Export Default Config (overwrites)")]
        public static void ExportDefaults()
        {
            var cfg = GameConfig.Defaults();
            // keep items already present (extracted from the web game) if the economy file exists
            var itemsSrc = Path.Combine(ConfigDir, "items.json");
            var ecoSrc = Path.Combine(ConfigDir, "economy.json");
            if (File.Exists(ecoSrc)) JsonUtility.FromJsonOverwrite(File.ReadAllText(ecoSrc), cfg.Economy);
            if (File.Exists(itemsSrc))
            {
                var holder = JsonUtility.FromJson<ItemsHolder>(File.ReadAllText(itemsSrc));
                cfg.Economy.items = holder.items;
                AssetDatabase.DeleteAsset(itemsSrc);
            }
            cfg.SaveToFolder(ConfigDir);
            AssetDatabase.Refresh();
            Debug.Log($"[AfterHour] Config exported: {cfg.Economy.items.Length} items");
        }

        [MenuItem("Tools/AfterHour/Config/Validate Config")]
        public static void Validate()
        {
            var cfg = GameConfig.LoadFromFolder(ConfigDir);
            Debug.Log($"[AfterHour] Config OK: {cfg.Economy.items.Length} items, {cfg.Enemies.types.Length} enemy types, {cfg.Waves.bands.Length} wave bands");
        }

        [System.Serializable] class ItemsHolder { public ItemDef[] items; }
    }
}
