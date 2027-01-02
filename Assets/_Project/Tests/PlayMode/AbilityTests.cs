using System.Collections;
using AfterHour.Core;
using AfterHour.Partner;
using AfterHour.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>
    /// SPEC §6: each Space / Q ability affects vampires as in the web version (hypnosis freezes,
    /// mist teleports and slows, subwoofer / ult / surf damage, bats bite, dash makes invulnerable).
    /// A scripted test brain presses the key once; the simulation is stepped manually.
    /// </summary>
    public class AbilityTests
    {
        /// <summary>Test brain: returns <see cref="Next"/> once, then idles (no firing, no moving).</summary>
        sealed class PressBrain : IPlayerBrain
        {
            public PlayerCommand Next; public Vector2 Aim;
            public PlayerCommand Decide(HeroBody body, float dt)
            {
                var c = Next; Next = default; Next.Move = c.Move;   // keep holding the move direction
                if (c.AimPoint == Vector2.zero) c.AimPoint = Aim;
                return c;
            }
        }

        Arena _a; PlayerBody _p; PressBrain _brain;

        IEnumerator Setup(string q, string space)
        {
            var go = new GameObject("AbilityArena");
            _a = go.AddComponent<Arena>();
            _a.AutoTick = false;
            _a.Initialise(GameConfig.LoadFromFolder("Assets/_Project/Config"), 321);
            ArenaBootstrap.InstallAll(_a);
            var ps = _a.Get<PartnerSpawner>(); if (ps != null) ps.ForceEnabled = false;
            _a.Get<IRunFlow>().StartNewRun();
            _a.Run.AbilityQ = q; _a.Run.AbilitySpace = space;
            _p = (PlayerBody)_a.Get<IPlayerInfo>().Body;
            _brain = new PressBrain();
            _p.Brain = _brain;
            _p.Position = new Vector2(320, 230);
            yield return null;
        }

        [TearDown] public void TearDown() { if (_a != null) Object.Destroy(_a.gameObject); }

        HostileBody Spawn(Vector2 offset, float hpMul = 30f)
        {
            var o = VampireSpawnOptions.Default; o.HpMul = hpMul;
            var v = _a.Get<IVampireFactory>().SpawnVampire("raver", _p.Position + offset, o);
            v.Spawning = false;
            return v;
        }

        void Step(float seconds) { int n = Mathf.RoundToInt(seconds / Arena.FixedStep); for (int i = 0; i < n; i++) _a.Step(Arena.FixedStep); }

        [UnityTest]
        public IEnumerator HypnoseFreezesVampires()
        {
            yield return Setup("hypnose", "dash");
            var v = Spawn(new Vector2(40, 0));
            _brain.Next.Q = true;
            Step(0.1f);
            Assert.Greater(v.HypnoUntil, _a.SimTime, "hypnotised");
            var before = v.Position; float hp = _p.Hp;
            Step(1.0f);
            Assert.Less(Vector2.Distance(before, v.Position), 2f, "hypnotised vampire does not walk");
            Assert.AreEqual(hp, _p.Hp, "hypnotised vampire does not attack");
        }

        [UnityTest]
        public IEnumerator MistTeleportsPlayerAndSlowsVampires()
        {
            yield return Setup("ult", "mist");
            var v = Spawn(new Vector2(25, 0));
            var start = _p.Position;
            _brain.Aim = start + new Vector2(-90, 0);
            _brain.Next.Space = true;
            Step(0.1f);
            Assert.Greater(Vector2.Distance(start, _p.Position), 40f, "player teleported towards the cursor");
            Assert.Greater(v.FogUntil, _a.SimTime, "vampire at the start point is in the slowing fog");
        }

        [UnityTest]
        public IEnumerator SubwooferDamagesNearbyVampires()
        {
            yield return Setup("subwoofer", "dash");
            var v = Spawn(new Vector2(30, 0));
            float hp = v.Hp;
            _brain.Next.Q = true;
            Step(2.0f);
            Assert.Less(v.Hp, hp, "bass pulses damage vampires in range");
        }

        [UnityTest]
        public IEnumerator UltBlastDamagesAndConsumesPoints()
        {
            yield return Setup("ult", "dash");
            _a.Run.UltPoints = _a.Run.Stats.ultCost;
            var v = Spawn(new Vector2(80, 0));
            float hp = v.Hp;
            _brain.Next.Q = true;
            Step(1.0f);
            Assert.Less(v.Hp, hp, "pressure wave hits vampires inside the radius");
            Assert.AreEqual(0f, _a.Run.UltPoints, 0.01f, "ult points consumed");
        }

        [UnityTest]
        public IEnumerator SurfLandingBlastDamages()
        {
            yield return Setup("ult", "surf");
            var v = Spawn(new Vector2(90, 0));
            float hp = v.Hp;
            _brain.Aim = _p.Position + new Vector2(90, 0);
            _brain.Next.Space = true;
            Step(0.2f);
            Assert.IsTrue(_p.Invulnerable, "untouchable while crowdsurfing");
            Step(1.0f);
            Assert.Less(v.Hp, hp, "landing shockwave damages");
        }

        [UnityTest]
        public IEnumerator BatsBiteVampiresInTheWay()
        {
            yield return Setup("ult", "bats");
            var v = Spawn(new Vector2(30, 0));
            float hp = v.Hp;
            _brain.Next.Space = true; _brain.Next.Move = Vector2.right;
            Step(0.1f);
            Assert.IsTrue(_p.Invulnerable, "invulnerable as a bat swarm");
            Step(1.0f);
            Assert.Less(v.Hp, hp, "bats bite vampires they pass");
        }

        [UnityTest]
        public IEnumerator DashMakesInvulnerable()
        {
            yield return Setup("ult", "dash");
            _brain.Next.Space = true; _brain.Next.Move = Vector2.left;
            Step(2 * Arena.FixedStep);
            float hp = _p.Hp;
            Assert.IsFalse(_a.Get<ICombat>().HurtPlayer(20f), "no damage while dashing");
            Assert.AreEqual(hp, _p.Hp);
        }
    }
}
