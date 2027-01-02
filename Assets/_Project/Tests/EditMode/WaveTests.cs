using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Waves;

namespace AfterHour.Tests
{
    /// <summary>EditMode tests of the pure wave formulas and spawn rolls (no scene needed).</summary>
    public class WaveTests
    {
        GameConfig _cfg;
        WavesConfig W => _cfg.Waves;

        /// <summary>The plain formulas, without the danger that belongs to the target death rates (BalanceTests).</summary>
        [SetUp] public void Load() { _cfg = GameConfig.LoadFromFolder("Assets/_Project/Config"); _cfg.Waves.deathRates = new DeathRateGroup[0]; }

        [Test] public void MaxAliveFollowsNewFormula()
        {
            Assert.AreEqual(11, WaveMath.MaxAlive(W, 1));
            Assert.AreEqual(40, WaveMath.MaxAlive(W, 30));
        }

        [Test] public void WaveDurations()
        {
            Assert.AreEqual(30f, W.WaveDuration(1));
            Assert.AreEqual(30f, W.WaveDuration(20));
            Assert.AreEqual(45f, W.WaveDuration(21));
            Assert.AreEqual(45f, W.WaveDuration(40));
            Assert.IsTrue(W.IsBossWave(10)); Assert.IsFalse(W.IsBossWave(11));
        }

        [Test] public void SpawnIntervalIsClampedAndShrinksWithProgress()
        {
            Assert.AreEqual(W.intervalMin, WaveMath.SpawnInterval(W, 40, 0f), 1e-4f);
            Assert.AreEqual(1.96f, WaveMath.SpawnInterval(W, 1, 0f), 1e-3f);
            Assert.AreEqual(1.96f * 0.5f, WaveMath.SpawnInterval(W, 1, 1f), 1e-3f);
            Assert.AreEqual(1.96f * 0.6f, WaveMath.SpawnInterval(W, 1, 0f, 0.6f), 1e-3f);
        }

        [Test] public void GroupSizeGrowsWithWaveProgressAndEvents()
        {
            Assert.AreEqual(1, WaveMath.GroupSize(W, 1, 0f));
            Assert.AreEqual(3, WaveMath.GroupSize(W, 1, 1f));
            Assert.AreEqual(2, WaveMath.GroupSize(W, 1, 0f, 1f));
            Assert.AreEqual(1 + 10 / 5, WaveMath.GroupSize(W, 10, 0f));
        }

        [Test] public void HpScaleSteps()
        {
            Assert.AreEqual(1f, W.HpScale(1), 1e-5f);
            Assert.AreEqual(1f, W.HpScale(10), 1e-5f);
            Assert.AreEqual(1.6288946f, W.HpScale(11), 1e-4f);
            Assert.AreEqual(Mathf.Pow(1.6288946f, 3), W.HpScale(31), 1e-3f);
            Assert.AreEqual(W.HpScale(11) * W.Band(11).hpMul, WaveMath.HpFactor(W, 11), 1e-4f);
            Assert.Greater(WaveMath.HpFactor(W, 50), WaveMath.HpFactor(W, 40));   // endless growth
        }

        [Test] public void BandLookup()
        {
            Assert.AreEqual(1, W.Band(1).fromWave);
            Assert.AreEqual(1, W.Band(5).fromWave);
            Assert.AreEqual(6, W.Band(6).fromWave);
            Assert.AreEqual(21, W.Band(25).fromWave);
            Assert.AreEqual(36, W.Band(40).fromWave);
            Assert.AreEqual(41, W.Band(99).fromWave);
        }

        static bool Has(List<WaveEventDef> l, string id) { foreach (var e in l) if (e.id == id) return true; return false; }

        [Test] public void EventsOnTheRightWaves()
        {
            Assert.IsTrue(Has(WaveMath.ActiveEvents(W, 7), "blackout"));
            Assert.IsTrue(Has(WaveMath.ActiveEvents(W, 37), "blackout"));
            Assert.IsFalse(Has(WaveMath.ActiveEvents(W, 8), "blackout"));
            Assert.IsTrue(Has(WaveMath.ActiveEvents(W, 13), "rush"));
            Assert.IsTrue(Has(WaveMath.ActiveEvents(W, 26), "tankwave"));
            Assert.IsTrue(Has(WaveMath.ActiveEvents(W, 24), "glowparty"));
            Assert.AreEqual(0, WaveMath.ActiveEvents(W, 1).Count);
            // endless: every N with offset
            Assert.IsTrue(Has(WaveMath.ActiveEvents(W, 47), "blackout"));
            Assert.IsTrue(Has(WaveMath.ActiveEvents(W, 43), "rush"));
            Assert.IsFalse(Has(WaveMath.ActiveEvents(W, 45), "rush"));
        }

        [Test] public void ModifierKeys()
        {
            var k25 = WaveMath.ModifierKeys(_cfg, 25);
            Assert.IsNotEmpty(k25);
            CollectionAssert.Contains(WaveMath.ModifierKeys(_cfg, 22), "mod.unlock.raver_glow");
            CollectionAssert.Contains(WaveMath.ModifierKeys(_cfg, 14), "mod.unlock.raver_tank");
            CollectionAssert.Contains(WaveMath.ModifierKeys(_cfg, 13), "event.rush");
        }

        [Test] public void TypeUnlockFiltering()
        {
            var rng = new SimRandom(1);
            for (int i = 0; i < 200; i++) Assert.AreEqual(0, SpawnRoller.PickType(_cfg, 1, null, rng));
            var w10 = SpawnRoller.TypeWeights(_cfg, 10, null);
            Assert.Greater(w10[0], 0); Assert.AreEqual(0, w10[1]); Assert.AreEqual(0, w10[2]); Assert.Greater(w10[3], 0);
            var w30 = SpawnRoller.TypeWeights(_cfg, 30, null);
            foreach (var w in w30) Assert.Greater(w, 0);
        }

        [Test] public void EventBoostsForcedType()
        {
            var ev = WaveMath.ActiveEvents(W, 26);   // tankwave
            var plain = SpawnRoller.TypeWeights(_cfg, 26, null);
            var boosted = SpawnRoller.TypeWeights(_cfg, 26, ev);
            Assert.AreEqual(plain[2] * 5f, boosted[2], 1e-4f);
        }

        [Test] public void TraitUnlockFiltering()
        {
            var rng = new SimRandom(2);
            for (int i = 0; i < 100; i++) Assert.AreEqual("", SpawnRoller.PickTrait(W, 5, rng));
            var seen = new HashSet<string>();
            for (int i = 0; i < 400; i++) seen.Add(SpawnRoller.PickTrait(W, 12, rng));
            CollectionAssert.AreEquivalent(new[] { "armoured", "fast" }, seen);
            seen.Clear();
            for (int i = 0; i < 2000; i++) seen.Add(SpawnRoller.PickTrait(W, 30, rng));
            Assert.AreEqual(6, seen.Count);
        }

        [Test] public void EliteChanceIncreasesWithWave()
        {
            Assert.AreEqual(0f, WaveMath.EliteChance(W, 1));
            Assert.Greater(WaveMath.EliteChance(W, 12), WaveMath.EliteChance(W, 8));
            Assert.Greater(WaveMath.EliteChance(W, 30), WaveMath.EliteChance(W, 12));
            Assert.Greater(WaveMath.EliteChance(W, 40), WaveMath.EliteChance(W, 30));
            Assert.Greater(WaveMath.EliteChance(W, 60), WaveMath.EliteChance(W, 41));
            Assert.LessOrEqual(WaveMath.EliteChance(W, 9999), W.endlessEliteChanceMax + 1e-5f);
        }

        [Test] public void EliteRollAppliesMultipliers()
        {
            var rng = new SimRandom(3);
            int elites = 0;
            for (int i = 0; i < 2000; i++)
            {
                var r = SpawnRoller.Roll(_cfg, 40, null, rng);
                if (!r.Opts.Elite) continue;
                elites++;
                Assert.AreEqual(W.eliteHpMul, r.Opts.HpMul);
                Assert.AreEqual(W.eliteScale, r.Opts.Scale);
                Assert.AreEqual(W.eliteRewardMul, r.Opts.RewardMul);
                Assert.IsNotEmpty(r.Opts.Trait);
            }
            Assert.Greater(elites, 200);   // ~18 %
        }

        [Test] public void ExitWeightsPreferFarExits()
        {
            var w = WaveMath.ExitWeights(W, _cfg.Arena.exits, _cfg.Arena.exits[0]);
            Assert.AreEqual(W.exitWeightBase, w[0], 1e-4f);
            Assert.Greater(w[3], w[1]);
        }

        [Test] public void RollsAreDeterministicPerSeed()
        {
            var a = new SimRandom(9); var b = new SimRandom(9);
            for (int i = 0; i < 50; i++)
            {
                var x = SpawnRoller.Roll(_cfg, 33, null, a); var y = SpawnRoller.Roll(_cfg, 33, null, b);
                Assert.AreEqual(x.TypeId, y.TypeId); Assert.AreEqual(x.Opts.Trait, y.Opts.Trait); Assert.AreEqual(x.Opts.Elite, y.Opts.Elite);
            }
        }
    }
}
