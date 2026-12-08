using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Boss;

namespace AfterHour.Tests.EditMode
{
    /// <summary>EditMode tests of the boss: fight index, multipliers, attack cycling, disc styles, pillar cover, director arc.</summary>
    public class BossTests
    {
        readonly GameConfig cfg = new GameConfig();

        [TestCase(10, 0), TestCase(20, 1), TestCase(30, 2), TestCase(40, 3), TestCase(50, 3), TestCase(60, 3)]
        public void FightIndexByWave(int wave, int fight) => Assert.AreEqual(fight, BossMath.FightIndex(wave));

        [Test]
        public void HpMultiplierIncludesEndlessCycles()
        {
            Assert.AreEqual(300, BossMath.MaxHp(cfg.Boss, 10));
            Assert.AreEqual(1300, BossMath.MaxHp(cfg.Boss, 40));
            Assert.AreEqual(Mathf.RoundToInt(1300 * 1.6f), BossMath.MaxHp(cfg.Boss, 50));
            Assert.AreEqual(Mathf.RoundToInt(1300 * 2.2f), BossMath.MaxHp(cfg.Boss, 60));
        }

        [Test]
        public void DamageMultiplierIncludesEndlessCycles()
        {
            Assert.AreEqual(1f, BossMath.DmgMul(cfg.Boss, 10), 1e-4f);
            Assert.AreEqual(1.4f, BossMath.DmgMul(cfg.Boss, 30), 1e-4f);
            Assert.AreEqual(1.6f, BossMath.DmgMul(cfg.Boss, 40), 1e-4f);
            Assert.AreEqual(1.6f * 1.2f, BossMath.DmgMul(cfg.Boss, 50), 1e-4f);
            Assert.AreEqual(1.6f * 1.4f, BossMath.DmgMul(cfg.Boss, 60), 1e-4f);
        }

        [Test]
        public void AttackListsCycle()
        {
            var c = cfg.Boss;
            for (int i = 0; i < 5; i++) Assert.AreEqual(BossAttack.Discs, BossMath.AttackAt(c, 0, i));
            Assert.AreEqual(BossAttack.Scratch, BossMath.AttackAt(c, 1, 2));
            Assert.AreEqual(BossAttack.Discs, BossMath.AttackAt(c, 1, 3));
            Assert.AreEqual(BossAttack.Bass, BossMath.AttackAt(c, 2, 1));
            Assert.AreEqual(BossAttack.Scratch, BossMath.AttackAt(c, 2, 7));
            Assert.AreEqual(BossAttack.Crowd, BossMath.AttackAt(c, 3, 4));
            Assert.AreEqual(BossAttack.Crowd, BossMath.AttackAt(c, 3, 9));
        }

        [Test]
        public void AttackGapUsesPace()
        {
            var c = cfg.Boss;
            Assert.AreEqual(1.9f, BossMath.AttackGap(c, 0), 1e-4f);
            Assert.AreEqual(2.6f * 0.85f, BossMath.AttackGap(c, 1), 1e-4f);
            Assert.AreEqual(2.6f * 0.6f, BossMath.AttackGap(c, 3), 1e-4f);
        }

        [Test]
        public void DiscStyleCountsAndOuts()
        {
            var c = cfg.Boss;
            Assert.AreEqual(5, BossMath.DiscCount(c, DiscStyle.Kurz, 0));
            Assert.AreEqual(3, BossMath.DiscCount(c, DiscStyle.Mittel, 1));
            Assert.AreEqual(3, BossMath.DiscCount(c, DiscStyle.Weit, 2));
            Assert.AreEqual(5, BossMath.DiscCount(c, DiscStyle.Gemischt, 3));
            Assert.AreEqual(260f, BossMath.DiscSpeed(c, DiscStyle.Weit));
            Assert.AreEqual(220f, BossMath.DiscSpeed(c, DiscStyle.Kurz));
            Assert.AreEqual(0.35f, BossMath.DiscOut(c, DiscStyle.Kurz, 4));
            Assert.AreEqual(1.0f, BossMath.DiscOut(c, DiscStyle.Weit, 0));
            Assert.AreEqual(0.35f, BossMath.DiscOut(c, DiscStyle.Gemischt, 0));
            Assert.AreEqual(0.6f, BossMath.DiscOut(c, DiscStyle.Gemischt, 1));
            Assert.AreEqual(1.0f, BossMath.DiscOut(c, DiscStyle.Gemischt, 2));
            Assert.AreEqual(0.35f, BossMath.DiscOut(c, DiscStyle.Gemischt, 3));
        }

        [Test]
        public void ScratchTimeLongerFromFightThree()
        {
            Assert.AreEqual(0.85f, BossMath.ScratchTime(cfg.Boss, 1));
            Assert.AreEqual(1.0f, BossMath.ScratchTime(cfg.Boss, 2));
        }

        [Test]
        public void BehindPillarGeometry()
        {
            var pillars = cfg.Arena.pillars;   // first pillar (135,108): cover box x 133..170, y 122..158
            // ring centre above the pillar, player directly below it: line crosses the box
            Assert.IsTrue(BossMath.BehindPillar(pillars, 150, 50, 150, 200));
            // player beside the pillar, line does not touch any box
            Assert.IsFalse(BossMath.BehindPillar(pillars, 320, 100, 320, 300));
            // short line that ends before the box
            Assert.IsFalse(BossMath.BehindPillar(pillars, 150, 40, 150, 100));
            // line passing through the upper half only (y < py+14) is not covered
            Assert.IsFalse(BossMath.BehindPillar(pillars, 100, 110, 200, 110));
            // second pillar (135,210): covered when going through its lower half
            Assert.IsTrue(BossMath.BehindPillar(pillars, 100, 240, 200, 240));
        }

        [Test]
        public void DirectorWalksDjFightAndFlees()
        {
            var go = new GameObject("TestArena");
            try
            {
                var arena = go.AddComponent<Arena>();
                arena.AutoTick = false;
                arena.Initialise(GameConfig.LoadFromFolder(System.IO.Path.Combine(Application.dataPath, "_Project/Config")), 7);
                var dir = new BossDirector(arena);
                arena.Register(dir);
                arena.SetPhase(RunPhase.Playing);
                Assert.AreEqual(BossDecor.Dj, dir.Decor);
                arena.Run.Wave = 10;
                arena.Events.RaiseWaveStarted(10);
                for (int i = 0; i < 60; i++) arena.Step(0.02f);       // 1.2 s: intro delay (0.9 s) has passed
                Assert.IsNotNull(dir.Boss);
                Assert.AreEqual(BossDecor.Fight, dir.Decor);
                Assert.AreEqual(300f, dir.Boss.MaxHp);
                Assert.IsFalse(dir.Boss.Targetable);                  // still jumping, invulnerable
                for (int i = 0; i < 100; i++) arena.Step(0.02f);      // jump done (0.3 + 0.65 s)
                Assert.IsTrue(dir.Boss.Targetable);
                Assert.AreEqual(BossMode.Fighting, dir.Boss.Mode);
                arena.SetPhase(RunPhase.GameOver);
                Assert.IsNull(dir.Boss);
                Assert.AreEqual(BossDecor.Dj, dir.Decor);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
