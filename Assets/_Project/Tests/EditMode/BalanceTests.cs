using NUnit.Framework;
using AfterHour.Core;
using AfterHour.Waves;

namespace AfterHour.Tests
{
    /// <summary>EditMode tests of the target death rate per wave group (waves.json "deathRates"): danger lookup and its effect.</summary>
    public class BalanceTests
    {
        static DeathRateGroup Group(float target) => new DeathRateGroup
        {
            fromWave = 1, toWave = 7, targetDeathPct = target,
            danger = new[] { 0f, 1f, 2f }, deathPct = new[] { 2f, 10f, 50f },
            dangerNetwork = new[] { 0f, 4f }, deathPctNetwork = new[] { 0f, 40f }
        };

        [Test] public void Danger_IsLookedUpOnTheMeasuredCurve()
        {
            Assert.AreEqual(0f, Group(1f).Danger(false), 1e-4f);      // below the curve: its start
            Assert.AreEqual(0.5f, Group(6f).Danger(false), 1e-4f);
            Assert.AreEqual(1.5f, Group(30f).Danger(false), 1e-4f);
            Assert.AreEqual(2f, Group(90f).Danger(false), 1e-4f);     // above the curve: its end
            Assert.AreEqual(3f, Group(30f).Danger(true), 1e-4f);      // the network has its own curve
        }

        [Test] public void WithoutGroups_ThePlainNumbersCount()
        {
            var w = new WavesConfig();
            Assert.AreEqual(0f, w.Danger(5)); Assert.AreEqual(1f, w.DangerHp(5)); Assert.AreEqual(1f, w.DangerSpeed(5));
        }

        [Test] public void MoreDanger_MakesVampiresTougherFasterAndMore()
        {
            var w = new WavesConfig { deathRates = new[] { Group(50f) } };
            var plain = new WavesConfig();
            Assert.Greater(WaveMath.HpFactor(w, 3), WaveMath.HpFactor(plain, 3));
            Assert.Greater(w.DangerDamage(3), 1f); Assert.Greater(w.DangerSpeed(3), 1f);
            Assert.Less(w.SpawnInterval(3), plain.SpawnInterval(3)); Assert.GreaterOrEqual(w.MaxAlive(3), plain.MaxAlive(3));
            Assert.AreEqual(w.Danger(7), w.Danger(50));               // endless waves use the last group
        }

        [Test] public void Config_HasAGroupForEveryWave_WithRisingCurves()
        {
            var w = GameConfig.LoadFromFolder("Assets/_Project/Config").Waves;
            int next = 1;
            foreach (var g in w.deathRates)
            {
                Assert.AreEqual(next, g.fromWave); next = g.toWave + 1;
                Assert.That(g.targetDeathPct, Is.InRange(0f, 100f));
                Rising(g.danger, g.deathPct); Rising(g.dangerNetwork, g.deathPctNetwork);
            }
            Assert.AreEqual(w.totalWaves + 1, next);
        }

        static void Rising(float[] danger, float[] death)
        {
            Assert.AreEqual(danger.Length, death.Length);
            Assert.GreaterOrEqual(danger.Length, 2, "measure the curve: tools/headless/balance.py");
            for (int i = 1; i < danger.Length; i++) { Assert.Greater(danger[i], danger[i - 1]); Assert.GreaterOrEqual(death[i], death[i - 1]); }
        }
    }
}
