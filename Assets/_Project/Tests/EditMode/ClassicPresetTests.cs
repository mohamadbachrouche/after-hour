using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using AfterHour.Core;
using AfterHour.Waves;

namespace AfterHour.Tests
{
    /// <summary>
    /// The Classic preset must equal the original web game: its numbers are read straight from
    /// reference/After_Hour.html (maxAlive, waveTypes unlocks) and compared with the preset's config and wave maths.
    /// The default preset (AfterHour) must stay unchanged.
    /// </summary>
    public class ClassicPresetTests
    {
        static string Html => File.ReadAllText("reference/After_Hour.html");

        static GameConfig Load(RulesPreset p) => RulesPresets.Apply(GameConfig.LoadFromFolder("Assets/_Project/Config"), p);

        [Test] public void MaxAliveEqualsOriginalFormula()
        {
            var m = Regex.Match(Html, @"const maxAlive = \(w\) => (\d+) \+ w \* (\d+);");
            Assert.IsTrue(m.Success, "maxAlive not found in the original");
            int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value);
            var w = Load(RulesPreset.Classic).Waves;
            for (int wave = 1; wave <= 45; wave++) Assert.AreEqual(a + b * wave, WaveMath.MaxAlive(w, wave), "wave " + wave);
        }

        [Test] public void TypeUnlocksEqualOriginal()
        {
            var m = Regex.Match(Html, @"w >= (\d+) \? \['raver_thrower'\].*w >= (\d+) \? \['raver_tank'\].*w >= (\d+) \? \['raver_glow'\]");
            Assert.IsTrue(m.Success, "waveTypes not found in the original");
            int thrower = int.Parse(m.Groups[1].Value), tank = int.Parse(m.Groups[2].Value), glow = int.Parse(m.Groups[3].Value);
            var w = Load(RulesPreset.Classic).Waves;
            // type index order: raver, glow, tank, thrower
            for (int wave = 1; wave <= 40; wave++)
            {
                Assert.IsTrue(WaveMath.TypeUnlocked(w, 0, wave));
                Assert.AreEqual(wave >= glow, WaveMath.TypeUnlocked(w, 1, wave), "glow " + wave);
                Assert.AreEqual(wave >= tank, WaveMath.TypeUnlocked(w, 2, wave), "tank " + wave);
                Assert.AreEqual(wave >= thrower, WaveMath.TypeUnlocked(w, 3, wave), "thrower " + wave);
            }
        }

        [Test] public void NoBandsElitesTraitsEventsOrBonusRewards()
        {
            var c = Load(RulesPreset.Classic);
            var w = c.Waves;
            for (int wave = 1; wave <= 60; wave++)
            {
                Assert.AreEqual(0f, WaveMath.EliteChance(w, wave), 1e-6f, "elites at wave " + wave);
                Assert.AreEqual(0, WaveMath.ActiveEvents(w, wave).Count, "events at wave " + wave);
                foreach (var k in WaveMath.ModifierKeys(c, wave)) StringAssert.StartsWith("mod.unlock.", k, "only unlock notes at wave " + wave);
            }
            foreach (var b in w.bands) { Assert.AreEqual(1f, b.hpMul); Assert.AreEqual(1f, b.dmgMul); Assert.AreEqual(1f, b.speedMul); Assert.AreEqual(0f, b.traitChance); }
            Assert.AreEqual(1f, w.xpMul); Assert.AreEqual(1f, w.marksMul); Assert.AreEqual(1f, w.RewardRamp(1)); Assert.AreEqual(1f, w.RewardRamp(30));
            Assert.IsFalse(c.Partner.enabledByDefault, "Classic has no partner");
        }

        [Test] public void HpScaleEqualsOriginal()
        {
            // const hpScale = (w) => Math.pow(Math.pow(1.05, 10), Math.floor((w - 1) / 10));
            StringAssert.Contains("Math.pow(Math.pow(1.05, 10), Math.floor((w - 1) / 10))", Html);
            var w = Load(RulesPreset.Classic).Waves;
            for (int wave = 1; wave <= 40; wave++)
                Assert.AreEqual(System.Math.Pow(System.Math.Pow(1.05, 10), (wave - 1) / 10), WaveMath.HpFactor(w, wave), 1e-4, "wave " + wave);
        }

        [Test] public void AfterHourPresetIsTheDefaultRules()
        {
            var w = Load(RulesPreset.AfterHour).Waves;
            Assert.AreEqual(11, WaveMath.MaxAlive(w, 1));
            Assert.AreEqual(RulesPreset.AfterHour, RulesPresets.Parse("whatever"));
            Assert.AreEqual(RulesPreset.Classic, RulesPresets.Parse("Classic"));
        }
    }
}
