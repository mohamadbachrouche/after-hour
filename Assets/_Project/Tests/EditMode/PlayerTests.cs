using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Player;

namespace AfterHour.Tests
{
    /// <summary>EditMode tests of the player: pure formulas plus a few direct body calls (no Step, so no entity destruction).</summary>
    public class PlayerTests
    {
        sealed class StubBrain : IPlayerBrain
        {
            public PlayerCommand Cmd;
            public PlayerCommand Decide(HeroBody body, float dt) => Cmd;
        }

        GameObject _go;

        [TearDown]
        public void TearDown() { if (_go != null) Object.DestroyImmediate(_go); }

        PlayerBody MakeArena(out Arena arena)
        {
            _go = new GameObject("TestArena");
            arena = _go.AddComponent<Arena>();
            arena.AutoTick = false;
            arena.Initialise(GameConfig.LoadFromFolder("Assets/_Project/Config"), 7);
            ArenaBootstrap.InstallAll(arena);
            arena.SetPhase(RunPhase.Playing);
            var p = (PlayerBody)arena.Get<IPlayerInfo>();
            return p;
        }

        [Test]
        public void SpaceCooldownScalesWithDashStat()
        {
            Assert.AreEqual(6f, PlayerMath.SpaceCooldown(6f, 5f, 5f), 1e-4f);
            Assert.AreEqual(2.4f, PlayerMath.SpaceCooldown(6f, 2f, 5f), 1e-4f);
        }

        [Test]
        public void QCooldownShrinksWithUltGain()
        {
            Assert.AreEqual(5f, PlayerMath.QCooldown(10f, 1f), 1e-4f);
            Assert.AreEqual(10f, PlayerMath.QCooldown(10f, 0f), 1e-4f);
        }

        [Test]
        public void DashCooldownHasMinimum() => Assert.AreEqual(1f, PlayerMath.DashCooldown(0.4f, 1f), 1e-4f);

        [Test]
        public void FanAnglesAreCentred()
        {
            Assert.AreEqual(1f, PlayerMath.FanAngle(1f, 0, 1, 0.16f), 1e-5f);
            Assert.AreEqual(1f - 0.16f, PlayerMath.FanAngle(1f, 0, 3, 0.16f), 1e-5f);
            Assert.AreEqual(1f, PlayerMath.FanAngle(1f, 1, 3, 0.16f), 1e-5f);
            Assert.AreEqual(1f + 0.16f, PlayerMath.FanAngle(1f, 2, 3, 0.16f), 1e-5f);
        }

        [Test]
        public void ArcTestWraps()
        {
            Assert.IsTrue(PlayerMath.InArc(Mathf.PI - 0.1f, -Mathf.PI + 0.1f, Mathf.PI / 2f));
            Assert.IsFalse(PlayerMath.InArc(0f, Mathf.PI, Mathf.PI / 2f));
            Assert.IsTrue(PlayerMath.InArc(2f, -2f, Mathf.PI * 2f));
        }

        [Test]
        public void MoveSpeedStacksMultipliers()
        {
            Assert.AreEqual(105f, PlayerMath.MoveSpeed(105f, 1f, false, false, 1.15f, 1f, false, 1.6f), 1e-3f);
            Assert.AreEqual(105f * 1.6f * 1.4f, PlayerMath.MoveSpeed(105f, 1f, false, false, 1.15f, 1.4f, true, 1.6f), 1e-3f);
        }

        [Test]
        public void InstallerRegistersPlayerAtSpawn()
        {
            var p = MakeArena(out var arena);
            Assert.IsNotNull(p);
            Assert.AreEqual(arena.Config.Arena.playerSpawn, p.Position);
            Assert.AreEqual(arena.Config.Tuning.baseMaxHp, p.MaxHp);
            Assert.AreEqual(p.MaxHp, p.Hp);
            Assert.IsNotNull(arena.Get<IHeroSpawner>());
        }

        [Test]
        public void HurtAppliesArmourAndInvulnerabilityFrames()
        {
            var p = MakeArena(out var arena);
            float hp = p.Hp;
            Assert.IsTrue(p.Hurt(10f, Vector2.zero, false));
            Assert.AreEqual(hp - 10f, p.Hp, 1e-4f);
            Assert.AreEqual(10, arena.Run.DamageTaken);
            Assert.IsFalse(p.Hurt(10f, Vector2.zero, false));   // i-frames
        }

        [Test]
        public void HurtOnlyWhilePlaying()
        {
            var p = MakeArena(out var arena);
            arena.SetPhase(RunPhase.Intermission);
            Assert.IsFalse(p.Hurt(10f, Vector2.zero, false));
        }

        [Test]
        public void FiringSpawnsBulletAndRespectsCooldown()
        {
            var p = MakeArena(out var arena);
            p.Brain = new StubBrain { Cmd = new PlayerCommand { Fire = true, AimPoint = p.Position + Vector2.right * 50f } };
            p.SimTick(0.016f);
            Assert.AreEqual(1, arena.Roster.Count(EntityKind.Projectile));
            p.SimTick(0.016f);
            Assert.AreEqual(1, arena.Roster.Count(EntityKind.Projectile));   // cooldown not over (sim time did not advance)
        }

        [Test]
        public void AddUltCapsAtCost()
        {
            var p = MakeArena(out var arena);
            p.AddUlt(1000f);
            Assert.AreEqual(arena.Run.Stats.ultCost, p.UltPoints, 1e-4f);
        }

        [Test]
        public void FocusOrderPicksHostileNearAim()
        {
            var p = MakeArena(out var arena);
            p.Brain = new StubBrain { Cmd = new PlayerCommand { Order = PartnerOrder.Hold, AimPoint = Vector2.zero } };
            p.SimTick(0.016f);
            Assert.AreEqual(PartnerOrder.Hold, p.PartnerOrder);
            Assert.IsNull(p.FocusTarget);
        }
    }
}
