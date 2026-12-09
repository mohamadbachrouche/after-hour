using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace AfterHour.Editor
{
    /// <summary>
    /// Builds the Unity Localization assets from the single editable source <c>Config/Localization/strings.csv</c>
    /// (columns key,en,de): LocalizationSettings asset, locales en + de, one StringTableCollection "AfterHour".
    /// Idempotent (keys removed from the CSV are removed from the tables) and batch-mode safe:
    /// <c>-executeMethod AfterHour.Editor.LocalizationBuilder.BuildAll</c>. Also copies the CSV to
    /// <c>Resources/Localization/strings.txt</c> so <c>Loc</c> has a fallback that works in any player build.
    /// </summary>
    public static class LocalizationBuilder
    {
        public const string CsvPath = "Assets/_Project/Config/Localization/strings.csv";
        public const string ResourcesCopy = "Assets/_Project/Resources/Localization/strings.txt";
        public const string Dir = "Assets/_Project/Localization";
        public const string TableName = "AfterHour";

        [MenuItem("Tools/AfterHour/Build Localization")]
        public static void BuildAll()
        {
            var rows = AfterHour.UI.Loc.ParseCsv(File.ReadAllText(CsvPath));
            EnsureDir(Dir); EnsureDir(Dir + "/Locales"); EnsureDir(Dir + "/Tables");

            // settings asset, registered as the active LocalizationSettings
            var settingsPath = Dir + "/Localization Settings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(settingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                settings.name = "AfterHour Localization Settings";
                AssetDatabase.CreateAsset(settings, settingsPath);
            }
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;

            var en = EnsureLocale("en", "English (en)");
            var de = EnsureLocale("de", "German (de)");
            AssetDatabase.SaveAssets();

            // table collection
            var coll = LocalizationEditorSettings.GetStringTableCollection(TableName);
            if (coll == null)
                coll = LocalizationEditorSettings.CreateStringTableCollection(TableName, Dir + "/Tables", new List<Locale> { en, de });
            var tEn = coll.GetTable("en") as StringTable ?? coll.AddNewTable(en.Identifier) as StringTable;
            var tDe = coll.GetTable("de") as StringTable ?? coll.AddNewTable(de.Identifier) as StringTable;

            var keep = new HashSet<string>();
            foreach (var r in rows)
            {
                keep.Add(r[0]);
                Set(tEn, r[0], r[1]);
                Set(tDe, r[0], r[2]);
            }
            var stale = new List<string>();
            foreach (var e in coll.SharedData.Entries) if (!keep.Contains(e.Key)) stale.Add(e.Key);
            foreach (var k in stale) coll.RemoveEntry(k);

            EditorUtility.SetDirty(tEn); EditorUtility.SetDirty(tDe); EditorUtility.SetDirty(coll.SharedData); EditorUtility.SetDirty(coll);

            // runtime fallback copy
            EnsureDir(Path.GetDirectoryName(ResourcesCopy).Replace('\\', '/'));
            File.Copy(CsvPath, ResourcesCopy, true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AfterHour] Localization built: " + rows.Count + " keys, locales en+de, table '" + TableName + "'.");
        }

        static void Set(StringTable t, string key, string value)
        {
            var e = t.GetEntry(key);
            if (e == null) t.AddEntry(key, value); else if (e.Value != value) e.Value = value;
        }

        static Locale EnsureLocale(string code, string name)
        {
            var path = Dir + "/Locales/" + name + ".asset";
            var l = AssetDatabase.LoadAssetAtPath<Locale>(path);
            if (l == null)
            {
                l = Locale.CreateLocale(code);
                l.LocaleName = name;
                AssetDatabase.CreateAsset(l, path);
            }
            LocalizationEditorSettings.AddLocale(l);
            return l;
        }

        static void EnsureDir(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureDir(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
