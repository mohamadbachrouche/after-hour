using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Enemies;
using AfterHour.ML;

namespace AfterHour.Tests
{
    /// <summary>
    /// The game rules of a vampire hold for every brain, not only the scripted one. A greedy test brain asks for
    /// everything on every tick (throw, walk into the player); the body must refuse. Regression test for the trained
    /// vampires that ignored the bottle cooldown (it was only in the scripted brain).
    /// </summary>
    public class VampireRulesTests
    {
        readonly List<GameObject> _gos = new List<GameObject>();

        [TearDown]
        public void TearDown() { foreach (var g in _gos) if (g != null) Object.DestroyImmediate(g); _gos.Clear(); }

        sealed class GreedyBrain : IVampireBrain
        {
            public Arena A;
            public VampireCommand Decide(HostileBody body, float dt)
            {
                var p = A.Get<IPlayerInfo>().Body.Position;
                return new VampireCommand { MoveDir = p - body.Position, SpeedMul = 1f, Throw = true, ThrowTarget = p };
            }
        }

        sealed class IdlePlayer : IPlayerBrain
        {
            public PlayerCommand Decide(HeroBody body, float dt) => new PlayerCommand { AimPoint = body.Position + Vector2.right * 50f };
        }

        TrainingArena Make()
        {
            var go = new GameObject("TA_rules"); _gos.Add(go);
            var ta = go.AddComponent<TrainingArena>();
            go.GetComponent<Arena>().AutoTick = false;
            ta.Seed = 31; ta.Begin();
            ((AfterHour.Player.PlayerBody)ta.Arena.Get<IPlayerInfo>()).Brain = new IdlePlayer();
            foreach (var e in ta.Arena.Roster.Of(EntityKind.Partner)) ((AfterHour.Partner.PartnerBody)e).Brain = null;
            return ta;
        }

        static VampireBody Spawn(TrainingArena ta, string type, Vector2 offset)
        {
            var a = ta.Arena;
            var o = VampireSpawnOptions.Default; o.HpMul = 1000f;
            var v = (VampireBody)a.Get<IVampireFactory>().SpawnVampire(type, a.Get<IPlayerInfo>().Body.Position + offset, o);
            v.Brain = new GreedyBrain { A = a };
            return v;
        }

        static void Run(TrainingArena ta, float seconds, System.Action each = null)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / Arena.FixedStep); i++)
            {
                var p = ta.Arena.Get<IPlayerInfo>().Body; p.Hp = p.MaxHp;
                ta.Arena.Step(Arena.FixedStep); each?.Invoke();
            }
        }

        [Test]
        public void ABrainThatAlwaysThrowsStillObeysTheCooldown()
        {
            var ta = Make();
            var v = Spawn(ta, "raver_thrower", new Vector2(60f, 0f));
            Run(ta, 20f);
            var c = ta.Arena.Config.Enemies;
            int max = 1 + Mathf.CeilToInt((20f - c.firstThrowMin) / c.throwMin);
            Assert.Greater(v.Throws, 1, "it does throw");
            Assert.LessOrEqual(v.Throws, max, "but never faster than the cooldown");
        }

        [Test]
        public void OnlyThrowersThrowAndOnlyInRange()
        {
            var ta = Make();
            var raver = Spawn(ta, "raver", new Vector2(60f, 0f));
            var thrower = Spawn(ta, "raver_thrower", new Vector2(60f, 0f));
            Run(ta, 8f, () => thrower.Position = ta.Arena.Get<IPlayerInfo>().Body.Position + new Vector2(ta.Arena.Config.Enemies.throwRange + 5f, 0f));
            Assert.AreEqual(0, raver.Throws, "melee types never throw");
            Assert.AreEqual(0, thrower.Throws, "out of range: no bottle");
        }

        [Test]
        public void WithoutASlotAGreedyBrainCannotWallThePlayerIn()
        {
            var ta = Make();
            foreach (var e in ta.Arena.Roster.Of(EntityKind.Partner)) e.Position = new Vector2(600f, 330f);   // its slots stay out of this
            var crowd = new List<VampireBody>();
            for (int i = 0; i < 12; i++) crowd.Add(Spawn(ta, "raver", new Vector2(Mathf.Cos(i), Mathf.Sin(i)) * 110f));
            Run(ta, 6f);
            var a = ta.Arena; var p = a.Get<IPlayerInfo>().Body.Position;
            int inside = 0;
            foreach (var v in crowd) if (v.IsAlive && !v.HasAttackSlot && Vector2.Distance(v.Position, p) < a.Config.Enemies.slotWaitRadius * 0.6f) inside++;
            Assert.LessOrEqual(inside, 1, "waiting vampires stay out (a swap may just be happening)");
        }
    }
}
