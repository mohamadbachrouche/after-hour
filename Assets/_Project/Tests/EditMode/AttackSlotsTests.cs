using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Enemies;
using AfterHour.ML;

namespace AfterHour.Tests
{
    /// <summary>
    /// Attack slots: at most attackSlots melee vampires may hurt the player at once, the others wait; throwers are
    /// not limited; 0 switches it off. Uses a training arena (bot player) with a crowd spawned on the player.
    /// Whether slots make the late waves fairer is measured with the bot in real waves (tools/ml/probe_attack_slots.sh).
    /// </summary>
    public class AttackSlotsTests
    {
        readonly List<GameObject> _gos = new List<GameObject>();

        [TearDown]
        public void TearDown() { foreach (var g in _gos) if (g != null) Object.DestroyImmediate(g); _gos.Clear(); }

        TrainingArena Make(int slots)
        {
            var go = new GameObject("TA_slots_" + slots); _gos.Add(go);
            var ta = go.AddComponent<TrainingArena>();
            go.GetComponent<Arena>().AutoTick = false;
            go.AddComponent<TrainingConfig>().AttackSlotsOverride = slots;
            ta.Seed = 21; ta.Begin();
            return ta;
        }

        static List<VampireBody> Crowd(Arena a, string type, int n)
        {
            var f = a.Get<IVampireFactory>();
            var p = a.Get<IPlayerInfo>().Body.Position;
            var list = new List<VampireBody>();
            for (int i = 0; i < n; i++)
            {
                float ang = i * Mathf.PI * 2f / n;
                list.Add((VampireBody)f.SpawnVampire(type, p + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 30f, VampireSpawnOptions.Default));
            }
            return list;
        }

        static void Run(TrainingArena ta, int ticks) { for (int i = 0; i < ticks; i++) ta.StepOnce(Arena.FixedStep); }

        [Test]
        public void OnlyTheSlotCountMayAttack()
        {
            var ta = Make(4);
            var p = ta.Arena.Get<IPlayerInfo>().Body.Position;
            foreach (var e in ta.Arena.Roster.Of(EntityKind.Partner)) e.Position = p + new Vector2(250f, 0f);   // partner elsewhere
            var crowd = Crowd(ta.Arena, "raver", 10);
            Run(ta, 30);   // past the spawn fade-in
            int holders = 0;
            foreach (var v in crowd) if (v.IsAlive && v.HasAttackSlot) holders++;
            Assert.LessOrEqual(holders, 4, "at most 4 melee vampires hold a slot");
            Assert.AreEqual(Mathf.Min(4, ta.Arena.Get<AttackSlots>().Holders), holders);
        }

        [Test]
        public void ThePartnerHasItsOwnSlots()
        {
            var ta = Make(4);
            var a = ta.Arena;
            var partner = a.Roster.Of(EntityKind.Partner)[0];
            var player = a.Get<IPlayerInfo>().Body;
            partner.Position = player.Position + new Vector2(220f, 0f);   // fighting on its own, away from the player
            var f = a.Get<IVampireFactory>();
            var crowd = new List<VampireBody>();
            for (int i = 0; i < 6; i++)
                crowd.Add((VampireBody)f.SpawnVampire("raver_tank", partner.Position + new Vector2(Mathf.Cos(i), Mathf.Sin(i)) * 12f, VampireSpawnOptions.Default));
            Run(ta, 20);
            int holders = 0;
            foreach (var v in crowd) if (v.IsAlive && v.HasAttackSlot) holders++;
            Assert.AreEqual(a.Config.Enemies.partnerAttackSlots, holders, "vampires at the partner use the partner's slots, not the player's");
        }

        [Test]
        public void ThrowersAreNotLimited()
        {
            var ta = Make(1);
            var throwers = Crowd(ta.Arena, "raver_thrower", 3);
            Run(ta, 30);
            foreach (var v in throwers) if (v.IsAlive) Assert.IsTrue(v.HasAttackSlot, "ranged vampires always keep attacking");
        }

        [Test]
        public void ZeroSlotsMeansEveryoneAttacks()
        {
            var ta = Make(0);
            var crowd = Crowd(ta.Arena, "raver", 8);
            Run(ta, 30);
            foreach (var v in crowd) if (v.IsAlive) Assert.IsTrue(v.HasAttackSlot);
        }
    }
}
