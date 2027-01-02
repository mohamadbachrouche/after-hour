using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Tests
{
    /// <summary>
    /// The JSON files in Assets/_Project/Config are the source of every number. GameConfig.cs repeats them only as a fallback
    /// (missing file, new field), and this test fails when the two disagree, as they once did for XP and marks.
    /// </summary>
    public class ConfigSourceTests
    {
        /// <summary>Lists that exist only in the files.</summary>
        static readonly HashSet<string> FileOnly = new HashSet<string> { "Economy.items", "Waves.deathRates" };

        [Test] public void FallbackInTheCode_AgreesWithTheFiles()
        {
            var code = new GameConfig(); var file = GameConfig.LoadFromFolder("Assets/_Project/Config");
            var wrong = new List<string>();
            foreach (var f in typeof(GameConfig).GetFields(BindingFlags.Instance | BindingFlags.Public))
                Compare(f.Name, f.GetValue(code), f.GetValue(file), wrong);
            Assert.IsEmpty(wrong, "change GameConfig.cs to the number in the file:\n" + string.Join("\n", wrong));
        }

        static void Compare(string path, object code, object file, List<string> wrong)
        {
            if (FileOnly.Contains(path) || code == null && file == null) return;
            if (code == null || file == null) { wrong.Add(path + " is missing on one side"); return; }
            var type = code.GetType();
            if (type.IsPrimitive || type.IsEnum || code is string)
            {
                bool same = code is float x ? Mathf.Abs(x - (float)file) <= 1e-4f * Mathf.Max(1f, Mathf.Abs(x)) : code.Equals(file);
                if (!same) wrong.Add($"{path}: code {code}, file {file}");
                return;
            }
            if (code is IList a)
            {
                var b = (IList)file;
                if (a.Count != b.Count) { wrong.Add($"{path}: code {a.Count} entries, file {b.Count}"); return; }
                for (int i = 0; i < a.Count; i++) Compare($"{path}[{i}]", a[i], b[i], wrong);
                return;
            }
            foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
                if (!f.IsNotSerialized) Compare(path + "." + f.Name, f.GetValue(code), f.GetValue(file), wrong);
        }
    }
}
