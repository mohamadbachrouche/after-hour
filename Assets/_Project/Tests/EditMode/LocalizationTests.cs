using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;
using AfterHour.Core;
using AfterHour.UI;
using AfterHour.Waves;

namespace AfterHour.Tests
{
    /// <summary>
    /// Guards the localisation data: strings.csv is complete (EN+DE for every key, no duplicates), covers every key the code
    /// can ask for (literal Loc.T / RaiseMessage keys, items, upgrades, abilities, wave modifiers/events) and the Unity
    /// string tables mirror the CSV exactly.
    /// </summary>
    public class LocalizationTests
    {
        const string CsvPath = "Assets/_Project/Config/Localization/strings.csv";
        List<string[]> _rows;
        HashSet<string> _keys;
        GameConfig _cfg;

        [OneTimeSetUp]
        public void Setup()
        {
            _rows = Loc.ParseCsv(File.ReadAllText(CsvPath));
            _keys = new HashSet<string>(_rows.Select(r => r[0]));
            _cfg = GameConfig.LoadFromFolder("Assets/_Project/Config");
        }

        [Test] public void CsvHasNoDuplicateKeys()
        {
            var dup = _rows.GroupBy(r => r[0]).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.IsEmpty(dup, "duplicate keys: " + string.Join(", ", dup));
        }

        [Test] public void EveryKeyHasEnglishAndGerman()
        {
            var bad = _rows.Where(r => string.IsNullOrWhiteSpace(r[0]) || string.IsNullOrWhiteSpace(r[1]) || string.IsNullOrWhiteSpace(r[2])).Select(r => r[0]).ToList();
            Assert.IsEmpty(bad, "empty en/de: " + string.Join(", ", bad));
        }

        [Test] public void PlaceholdersMatchBetweenLanguages()
        {
            var rx = new Regex(@"\{\d+\}");
            var bad = _rows.Where(r => !rx.Matches(r[1]).Cast<Match>().Select(m => m.Value).OrderBy(x => x).SequenceEqual(rx.Matches(r[2]).Cast<Match>().Select(m => m.Value).OrderBy(x => x))).Select(r => r[0]).ToList();
            Assert.IsEmpty(bad, "placeholder mismatch: " + string.Join(", ", bad));
        }

        [Test] public void EveryLiteralKeyInCodeExists()
        {
            var rx = new Regex("\"((?:ui|hud|banner|inter|shop|level|chest|pause|over|win|set|boss|mode|float|mod|event|hint|ability|rarity|upgrade|stat|item|enemy)\\.[A-Za-z0-9_.]*[A-Za-z0-9_])\"|RaiseMessage\\(\"([^\"]+)\"\\)|Loc\\.T\\(\"([^\"]+)\"\\s*[,)]");
            var missing = new SortedSet<string>();
            foreach (var f in Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                if (f.EndsWith("Loc.cs")) continue;
                foreach (Match m in rx.Matches(File.ReadAllText(f)))
                {
                    var k = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                    if (k == "boss.json") continue; // config file name, not a key
                    if (!_keys.Contains(k)) missing.Add(k + "  (" + Path.GetFileName(f) + ")");
                }
            }
            Assert.IsEmpty(missing, "keys used in code but missing in strings.csv:\n" + string.Join("\n", missing));
        }

        [Test] public void EveryItemHasNameAndDesc()
        {
            foreach (var it in _cfg.Economy.items)
            {
                Assert.IsTrue(_keys.Contains("item." + it.id + ".name"), "item name " + it.id);
                Assert.IsTrue(_keys.Contains("item." + it.id + ".desc"), "item desc " + it.id);
            }
            Assert.AreEqual(72, _cfg.Economy.items.Length);
        }

        [Test] public void EveryUpgradeStatAndRarityHasKeys()
        {
            foreach (var s in _cfg.Economy.statKeys)
            {
                Assert.IsTrue(_keys.Contains("upgrade." + s), "upgrade." + s);
                Assert.IsTrue(_keys.Contains("stat." + s), "stat." + s);
            }
            foreach (var u in _cfg.Economy.upgrades) Assert.IsTrue(_keys.Contains("upgrade." + u.stat), "upgrade." + u.stat);
            for (int i = 0; i < 5; i++) Assert.IsTrue(_keys.Contains("rarity." + i), "rarity." + i);
            foreach (var b in new[] { 130, 140, 150, 160 }) Assert.IsTrue(_keys.Contains("ui.diff." + b), "ui.diff." + b);
        }

        [Test] public void EveryAbilityHasKeys()
        {
            foreach (var id in _cfg.Abilities.qIds.Concat(_cfg.Abilities.spaceIds))
                foreach (var sfx in new[] { "", ".name", ".desc" })
                    Assert.IsTrue(_keys.Contains("ability." + id + sfx), "ability." + id + sfx);
        }

        [Test] public void EveryWaveModifierKeyExistsForWaves1To60()
        {
            for (int w = 1; w <= 60; w++)
                foreach (var k in WaveMath.ModifierKeys(_cfg, w))
                    Assert.IsTrue(_keys.Contains(k), "wave " + w + " modifier key " + k);
            foreach (var e in _cfg.Waves.events) Assert.IsTrue(_keys.Contains("event." + e.id + ".desc"), "event desc " + e.id);
            foreach (var t in _cfg.Enemies.types) Assert.IsTrue(_keys.Contains("enemy." + t.id), "enemy." + t.id);
        }

        [Test] public void DifficultyHoverHintsExistInBothLanguages()
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < 5; i++)
            {
                string k = StartScreen.HintKey(i);
                Assert.IsTrue(_keys.Contains(k), "hint key " + k);
                seen.Add(k);
            }
            Assert.AreEqual(5, seen.Count, "every difficulty button has its own hint");
            foreach (var r in _rows)
                if (r[0].StartsWith("ui.diff.hint.")) { Assert.IsNotEmpty(r[1], "en " + r[0]); Assert.IsNotEmpty(r[2], "de " + r[0]); }
        }

        [Test] public void UnityStringTablesContainExactlyTheCsvKeys()
        {
            var coll = LocalizationEditorSettings.GetStringTableCollection(Loc.TableName);
            if (coll == null) { AfterHour.Editor.LocalizationBuilder.BuildAll(); coll = LocalizationEditorSettings.GetStringTableCollection(Loc.TableName); }
            Assert.IsNotNull(coll, "string table collection AfterHour");
            var tEn = coll.GetTable("en") as StringTable; var tDe = coll.GetTable("de") as StringTable;
            Assert.IsNotNull(tEn); Assert.IsNotNull(tDe);
            var shared = new HashSet<string>(coll.SharedData.Entries.Select(e => e.Key));
            CollectionAssert.AreEquivalent(_keys, shared, "shared keys differ from CSV (run Tools/AfterHour/Build Localization)");
            foreach (var r in _rows)
            {
                Assert.AreEqual(r[1], tEn.GetEntry(r[0])?.Value, "en " + r[0]);
                Assert.AreEqual(r[2], tDe.GetEntry(r[0])?.Value, "de " + r[0]);
            }
        }

        [Test] public void LocTReturnsTranslationsFormatsAndNeverThrows()
        {
            var old = Settings.Language;
            try
            {
                Loc.Reload();
                Settings.Language = "en"; Assert.AreEqual("New run", Loc.T("ui.start"));
                Settings.Language = "de"; Assert.AreEqual("Neuer Run", Loc.T("ui.start"));
                Assert.AreEqual("Konfettikanone", Loc.T("item.n01.name"));
                Settings.Language = "en"; Assert.AreEqual("Confetti Cannon", Loc.T("item.n01.name"));
                Assert.AreEqual("Wave 7", Loc.T("banner.wave", 7));
                UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new Regex("missing localization key: no.such.key"));
                Assert.AreEqual("no.such.key", Loc.T("no.such.key"));
                Assert.AreEqual("", Loc.T(""));
            }
            finally { Settings.Language = old; }
        }
    }
}
