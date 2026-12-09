using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace AfterHour.UI
{
    /// <summary>
    /// Localisation lookup used by all UI text: Loc.T("key"). Backend is the Unity Localization string table
    /// "AfterHour" (EN/DE, built from Config/Localization/strings.csv by LocalizationBuilder), read synchronously and cached.
    /// A CSV copy (Resources/Localization/strings) is the fallback so T never throws and works even if the tables are
    /// unavailable. Unknown keys go to <see cref="Fallback"/>, then return the key itself (logged once).
    /// Language comes from <see cref="Settings.Language"/> ("de"/"en"); changing it switches LocalizationSettings.SelectedLocale.
    /// </summary>
    public static class Loc
    {
        public const string TableName = "AfterHour";

        /// <summary>Extra lookup (key, lang) -> text or null; set by the shell to serve item names from config.</summary>
        public static Func<string, string, string> Fallback;

        static Dictionary<string, string> _csvEn, _csvDe;
        static StringTable _tEn, _tDe;
        static bool _unityTried, _unityOk, _subscribed;
        static string _appliedLang;
        static readonly HashSet<string> Missing = new HashSet<string>();

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            try
            {
                EnsureLoaded();
                var lang = Settings.Language == "de" ? "de" : "en";
                if (_appliedLang != lang) ApplyLocale(lang);
                var s = Lookup(key, lang);
                if (s != null) return s;
                var f = Fallback?.Invoke(key, lang);
                if (f != null) return f;
                if (Missing.Add(key)) Debug.LogWarning("[AfterHour] missing localization key: " + key);
            }
            catch (Exception e)
            {
                if (Missing.Add("!" + key)) Debug.LogWarning("[AfterHour] localization lookup failed for '" + key + "': " + e.Message);
            }
            return key;
        }

        public static string T(string key, params object[] args)
        {
            var t = T(key);
            if (args == null || args.Length == 0) return t;
            try { return string.Format(t, args); } catch (FormatException) { return t; }
        }

        public static bool Has(string key) { EnsureLoaded(); return _csvEn.ContainsKey(key); }
        public static IEnumerable<string> Keys { get { EnsureLoaded(); return _csvEn.Keys; } }

        /// <summary>True when the Unity string tables (not just the CSV fallback) are serving lookups.</summary>
        public static bool UsingUnityTables { get { EnsureLoaded(); return _unityOk; } }

        /// <summary>Drops caches (tests / after rebuilding the tables).</summary>
        public static void Reload() { _csvEn = _csvDe = null; _tEn = _tDe = null; _unityTried = _unityOk = false; _appliedLang = null; Missing.Clear(); }

        static string Lookup(string key, string lang)
        {
            var t = lang == "de" ? _tDe : _tEn;
            if (_unityOk && t != null)
            {
                var e = t.GetEntry(key);
                if (e != null && !string.IsNullOrEmpty(e.Value)) return e.Value;
            }
            var d = lang == "de" ? _csvDe : _csvEn;
            return d.TryGetValue(key, out var s) ? s : null;
        }

        static void EnsureLoaded()
        {
            if (_csvEn == null) LoadCsv();
            if (!_subscribed) { _subscribed = true; Settings.Changed += OnSettingsChanged; }
            if (!_unityTried) LoadUnityTables();
        }

        static void OnSettingsChanged()
        {
            var lang = Settings.Language == "de" ? "de" : "en";
            if (_appliedLang != lang && _unityOk) ApplyLocale(lang);
        }

        static void LoadUnityTables()
        {
            _unityTried = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            return;   // WaitForCompletion is not supported on WebGL: the bundled CSV copy (Resources) serves every string
#else
            try
            {
                var init = LocalizationSettings.InitializationOperation;
                if (!init.IsDone) init.WaitForCompletion();
                var db = LocalizationSettings.StringDatabase;
                _tEn = db.GetTableAsync(TableName, GetLocale("en")).WaitForCompletion();
                _tDe = db.GetTableAsync(TableName, GetLocale("de")).WaitForCompletion();
                _unityOk = _tEn != null && _tDe != null;
            }
            catch (Exception e)
            {
                _unityOk = false;
                Debug.LogWarning("[AfterHour] Unity string tables unavailable, using CSV fallback: " + e.Message);
            }
#endif
        }

        static void ApplyLocale(string lang)
        {
            _appliedLang = lang;
            if (!_unityOk) return;
            try
            {
                var l = GetLocale(lang);
                if (l != null && LocalizationSettings.SelectedLocale != l) LocalizationSettings.SelectedLocale = l;
            }
            catch (Exception e) { Debug.LogWarning("[AfterHour] could not select locale " + lang + ": " + e.Message); }
        }

        /// <summary>Finds an available Locale by its code ("en"/"de").</summary>
        static Locale GetLocale(string code) => LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(code));

        static void LoadCsv()
        {
            _csvEn = new Dictionary<string, string>(); _csvDe = new Dictionary<string, string>();
            var ta = Resources.Load<TextAsset>("Localization/strings");
            if (ta == null) { Debug.LogWarning("[AfterHour] Resources/Localization/strings missing (run Tools/AfterHour/Build Localization)"); return; }
            foreach (var r in ParseCsv(ta.text)) { _csvEn[r[0]] = r[1]; _csvDe[r[0]] = r[2]; }
        }

        /// <summary>RFC-4180 style parse (quoted fields, doubled quotes, newlines in quotes). Skips the header row; returns [key,en,de] records.</summary>
        public static List<string[]> ParseCsv(string text)
        {
            var recs = new List<string[]>();
            var cur = new List<string>(); var sb = new StringBuilder(); bool q = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (q)
                {
                    if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { sb.Append('"'); i++; } else q = false; }
                    else sb.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { cur.Add(sb.ToString()); sb.Length = 0; }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    cur.Add(sb.ToString()); sb.Length = 0;
                    if (cur.Count > 1 || cur[0].Length > 0) recs.Add(cur.ToArray());
                    cur.Clear();
                }
                else sb.Append(c);
            }
            if (sb.Length > 0 || cur.Count > 0) { cur.Add(sb.ToString()); recs.Add(cur.ToArray()); }
            var rows = new List<string[]>();
            for (int i = 1; i < recs.Count; i++) if (recs[i].Length >= 3) rows.Add(recs[i]);
            return rows;
        }
    }
}
