using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Audio;
using AfterHour.Boss;
using AfterHour.Core;
using AfterHour.Items;
using AfterHour.Partner;
using AfterHour.Player;

namespace AfterHour.Tests
{
    /// <summary>
    /// Rules around a whole run with the real gameplay services (no fakes): what a saved run brings back, jumping to a
    /// wave, test mode, which phase changes start a run, and small body rules found in the code review of 2026-12-28.
    /// </summary>
    public class RunRulesTests
    {
        /// <summary>Always gives the same command to the partner.</summary>
        sealed class FixedPartnerBrain : IPartnerBrain
        {
            public PartnerCommand Cmd;
            public PartnerCommand Decide(HeroBody partner, float dt) => Cmd;
        }

        readonly List<GameObject> _objs = new List<GameObject>();
        [TearDown] public void TearDown() { foreach (var o in _objs) if (o != null) Object.DestroyImmediate(o); _objs.Clear(); }

        Arena NewArena(bool partner = false)
        {
            var go = new GameObject("RunRulesArena"); _objs.Add(go);
            var a = go.AddComponent<Arena>(); a.AutoTick = false;
            a.Initialise(GameConfig.LoadFromFolder("Assets/_Project/Config"), 99);
            ArenaBootstrap.InstallAll(a);
            a.Get<PartnerSpawner>().ForceEnabled = partner;
            a.Get<RunFlow>().Store = new MemoryRunStore();
            return a;
        }

        static HostileBody Spawn(Arena a, Vector2 at)
        {
            var o = VampireSpawnOptions.Default; o.HpMul = 100f;
            var v = a.Get<IVampireFactory>().SpawnVampire("raver", at, o); v.Spawning = false;
            return v;
        }

        // ------------------------------------------------------------------ saved run
        [Test] public void SavedRun_BringsBackHpWeaponMarksAndCoffin()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>();
            flow.OriginalTempo = true; flow.Bpm = 150f;
            flow.StartNewRun(); flow.StartWave(10);
            var p = (PlayerBody)a.Get<IPlayerInfo>();
            p.SwitchWeapon(true); p.Hp = 41f;
            flow.WaveCleared();
            float hp = p.Hp;                                                    // after the regeneration
            Assert.Less(hp, p.MaxHp);
            a.Get<IPickupFactory>().DropMark(new Vector2(200f, 200f));
            flow.OpenShop(); flow.CloseShop(); flow.EditBuild(r => { });        // saves again, now with the lying mark
            Assert.IsTrue(flow.PeekSavedTempo(out int bpm, out bool original));
            Assert.AreEqual(150, bpm); Assert.IsTrue(original);

            p.SwitchWeapon(true); p.Hp = p.MaxHp; a.SetPhase(RunPhase.Title);
            Assert.IsTrue(flow.ContinueSavedRun());
            p = (PlayerBody)a.Get<IPlayerInfo>();
            Assert.AreEqual(hp, p.Hp, 1e-3f);
            Assert.IsTrue(p.UsingKatana);
            Assert.AreEqual(1, a.Get<IPickupFactory>().LyingMarks);
            Assert.AreEqual(BossDecor.Coffin, a.Get<BossDirector>().Decor);
            Assert.IsTrue(a.Run.OriginalTempo);
        }

        [Test] public void SavedRun_OfAnOlderVersion_StartsWithFullHp()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>();
            flow.Store.SaveRun("{\"Wave\":3,\"Marks\":12,\"BpmPreset\":160}");
            Assert.IsTrue(flow.ContinueSavedRun());
            var p = (PlayerBody)a.Get<IPlayerInfo>();
            Assert.AreEqual(p.MaxHp, p.Hp); Assert.IsFalse(p.UsingKatana); Assert.AreEqual(12, a.Run.Marks);
            Assert.AreEqual(Arena.TempoForBpm(160f), a.Tempo, 1e-5f);
            Assert.AreEqual(BossDecor.Dj, a.Get<BossDirector>().Decor);
        }

        [Test] public void SavedRun_OfAnOlderVersion_WithATrackTempo_IsOriginalTempo()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>();
            flow.Store.SaveRun("{\"Wave\":3,\"BpmPreset\":143}");
            Assert.IsTrue(flow.PeekSavedTempo(out _, out bool original)); Assert.IsTrue(original);
            flow.Bpm = 150f;                                                    // the shell picked a new track
            Assert.IsTrue(flow.ContinueSavedRun());
            Assert.IsTrue(a.Run.OriginalTempo); Assert.AreEqual(150, a.Run.BpmPreset);
            flow.Store.SaveRun("{\"Wave\":3,\"BpmPreset\":130}");
            Assert.IsTrue(flow.PeekSavedTempo(out int bpm, out original)); Assert.IsFalse(original); Assert.AreEqual(130, bpm);
        }

        [Test] public void PeekSavedTempo_WithoutSave_IsFalse() => Assert.IsFalse(NewArena().Get<RunFlow>().PeekSavedTempo(out _, out _));

        // ------------------------------------------------------------------ run start
        [TestCase(RunPhase.Title, RunPhase.Playing, true)]
        [TestCase(RunPhase.GameOver, RunPhase.Playing, true)]
        [TestCase(RunPhase.Win, RunPhase.Playing, true)]
        [TestCase(RunPhase.Title, RunPhase.Intermission, true)]
        [TestCase(RunPhase.Win, RunPhase.Intermission, false)]
        [TestCase(RunPhase.Paused, RunPhase.Playing, false)]
        [TestCase(RunPhase.Intermission, RunPhase.Playing, false)]
        public void StartsRun(RunPhase from, RunPhase to, bool expected) => Assert.AreEqual(expected, RunPhases.StartsRun(from, to));

        [Test] public void Partner_IsResetForARunStartedFromTheWinScreen()
        {
            var a = NewArena(true); var flow = a.Get<RunFlow>(); var spawner = a.Get<PartnerSpawner>();
            flow.StartNewRun();
            spawner.Partner.Hp = 1f; spawner.Partner.Position = new Vector2(100f, 300f);
            a.SetPhase(RunPhase.Win);
            flow.StartNewRun();
            Assert.AreEqual(spawner.Partner.MaxHp, spawner.Partner.Hp);
            Assert.AreEqual(a.Config.Arena.partnerSpawn, spawner.Partner.Position);
        }

        // ------------------------------------------------------------------ wave jump
        [Test] public void RestartAtWave_ClearsTheFloorAndTheBossFight()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>(); var boss = a.Get<BossDirector>();
            flow.StartNewRun(); flow.StartWave(10);
            for (int i = 0; i < 60; i++) a.Step(0.02f);
            Assert.IsNotNull(boss.Boss);
            Spawn(a, new Vector2(100f, 300f)); a.Get<IPickupFactory>().DropMark(new Vector2(500f, 300f));
            int kills = a.Run.Kills;
            var p = a.Get<IPlayerInfo>().Body; p.Hp = 5f;
            flow.TogglePause();
            flow.RestartAtWave(20);
            Assert.AreEqual(RunPhase.Playing, a.Phase); Assert.AreEqual(20, a.Run.Wave);
            Assert.IsNull(boss.Boss); Assert.AreEqual(BossDecor.Dj, boss.Decor);
            Assert.AreEqual(0, a.Get<IVampireFactory>().AliveCount); Assert.AreEqual(0, a.Get<IPickupFactory>().LyingMarks);
            Assert.AreEqual(kills, a.Run.Kills, "no reward for the cleared vampires");
            Assert.AreEqual(p.MaxHp, p.Hp); Assert.IsFalse(a.Run.Endless);
            for (int i = 0; i < 60; i++) a.Step(0.02f);
            Assert.IsNotNull(boss.Boss, "the boss of the new wave appears");
            flow.RestartAtWave(41);
            Assert.IsTrue(a.Run.Endless);
        }

        [Test] public void RestartAtWave_OutsideARun_DoesNothing()
        {
            var a = NewArena(); a.Get<RunFlow>().RestartAtWave(5);
            Assert.AreEqual(RunPhase.Title, a.Phase);
        }

        // ------------------------------------------------------------------ test mode, test shop
        [Test] public void TestMode_TenfoldDamageAndFreeShop()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>(); flow.StartNewRun();
            a.Run.Stats.crit = 0f;
            var v = Spawn(a, new Vector2(100f, 300f)); var combat = a.Get<ICombat>();
            float normal = combat.DamageHostile(v, 2f, HitKind.Pistol);
            flow.SetTestMode(true);
            Assert.AreEqual(normal * a.Config.Tuning.testDamageMul, combat.DamageHostile(v, 2f, HitKind.Pistol), 0.11f);
            flow.WaveCleared();
            Assert.IsTrue(flow.ShopOffers.All(o => o.Price == 0)); Assert.AreEqual(0, flow.ShopRerollCost); Assert.AreEqual(0, flow.LevelRerollCost);
            flow.SetTestMode(false);
            Assert.IsTrue(flow.ShopOffers.All(o => o.Price > 0));
        }

        [Test] public void TestMode_RerollKeepsTheStammgastFreeReroll()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>(); flow.StartNewRun(); flow.WaveCleared();
            a.Run.Stats.freeReroll = true;
            flow.OpenShop(); flow.SetTestMode(true);
            Assert.IsTrue(flow.RerollShop());
            flow.SetTestMode(false);
            Assert.AreEqual(0, flow.ShopRerollCost, "the free reroll of this visit is still there");
            Assert.IsTrue(flow.RerollShop());
            Assert.AreEqual(a.Config.Economy.rerollBase, flow.ShopRerollCost);
        }

        [Test] public void EditBuild_HealsByTheGainAndCapsHp()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>(); flow.StartNewRun();
            var p = a.Get<IPlayerInfo>().Body; float max = p.MaxHp; p.Hp = max - 30f;
            flow.EditBuild(r => r.Picks.Add(new UpgradePick("u_hp", 4)));
            float gain = p.MaxHp - max;
            Assert.Greater(gain, 0f); Assert.AreEqual(max - 30f + gain, p.Hp, 1e-3f);
            p.Hp = p.MaxHp;
            flow.EditBuild(r => r.Picks.Clear());
            Assert.AreEqual(max, p.MaxHp); Assert.AreEqual(max, p.Hp);
        }

        // ------------------------------------------------------------------ bodies
        [Test] public void Partner_CannotBeMovedFasterThanItsSpeed()
        {
            var a = NewArena(true); a.Get<RunFlow>().StartNewRun();
            var partner = a.Get<PartnerSpawner>().Partner;
            partner.Brain = new FixedPartnerBrain { Cmd = new PartnerCommand { Move = new Vector2(3f, 4f) } };
            partner.SimTick(0.02f);
            Assert.AreEqual(a.Config.Partner.speed, partner.Velocity.magnitude, 1e-2f);
        }

        [Test] public void OverlappingVampires_SeparateTheSameWayEveryTime()
        {
            Vector2[] Run()
            {
                var a = NewArena(); a.Get<RunFlow>().StartNewRun();
                var at = new Vector2(320f, 300f);
                var list = new[] { Spawn(a, at), Spawn(a, at), Spawn(a, at) };
                for (int i = 0; i < 10; i++) a.Step(0.02f);
                return list.Select(v => v.Position).ToArray();
            }
            var first = Run(); var second = Run();
            CollectionAssert.AreEqual(first, second);
            Assert.Greater(Vector2.Distance(first[0], first[1]), 1f);
        }

        // ------------------------------------------------------------------ input and audio helpers
        [Test] public void KeyPresses_CountOnlyInsideARunningWave()
        {
            Assert.IsTrue(HumanInputBrain.AcceptsPresses(RunPhase.Playing, RunPhase.Playing));
            Assert.IsFalse(HumanInputBrain.AcceptsPresses(RunPhase.Intermission, RunPhase.Playing), "Space that starts the wave");
            Assert.IsFalse(HumanInputBrain.AcceptsPresses(RunPhase.Paused, RunPhase.Paused));
        }

        [Test] public void AutoAim_LeavesFiringAndTheFocusOrderToTheMouse()
        {
            Assert.IsTrue(HumanInputBrain.AutoAims(true, false, PartnerOrder.None));
            Assert.IsTrue(HumanInputBrain.AutoAims(true, false, PartnerOrder.Follow));
            Assert.IsFalse(HumanInputBrain.AutoAims(true, false, PartnerOrder.Focus));
            Assert.IsFalse(HumanInputBrain.AutoAims(true, true, PartnerOrder.None));
            Assert.IsFalse(HumanInputBrain.AutoAims(false, false, PartnerOrder.None));
        }

        [Test] public void EveryItem_HasAnIcon()
        {
            foreach (var it in GameConfig.LoadFromFolder("Assets/_Project/Config").Economy.items)
                Assert.IsTrue(AfterHour.Art.Original.OriginalSprites.Has(AfterHour.UI.OrigIcons.ForItem(it.id)), it.id);
        }

        [Test] public void AutoTarget_OnlyInWeaponRange()
        {
            var a = NewArena(); a.Get<RunFlow>().StartNewRun();
            var p = a.Get<IPlayerInfo>().Body; float range = a.Config.Tuning.pistolRange;
            var v = Spawn(a, p.Position + new Vector2(range + 20f, 0f));
            Assert.IsNull(HumanInputBrain.AutoTarget(p));
            v.Position = p.Position + new Vector2(range - 20f, 0f);
            Assert.AreSame(v, HumanInputBrain.AutoTarget(p));
            a.SetPhase(RunPhase.Paused);
            Assert.IsNull(HumanInputBrain.AutoTarget(p));
        }

        [Test] public void Pan_FollowsThePositionAcrossTheArena()
        {
            float w = new ArenaConfig().width;
            Assert.AreEqual(0f, AudioDirector.Pan(w * 0.5f, w), 1e-5f);
            Assert.Less(AudioDirector.Pan(0f, w), 0f); Assert.Greater(AudioDirector.Pan(w, w), 0f);
            Assert.AreEqual(AudioDirector.Pan(w, w), AudioDirector.Pan(w * 3f, w), 1e-5f, "clamped outside the arena");
        }

        [Test] public void Config_HasTheNewNumbers()
        {
            var c = GameConfig.LoadFromFolder("Assets/_Project/Config"); var d = new GameConfig();
            Assert.AreEqual(d.Enemies.dustShadowTime, c.Enemies.dustShadowTime, 1e-5f);
            Assert.AreEqual(d.Tuning.testDamageMul, c.Tuning.testDamageMul); Assert.AreEqual(d.Tuning.autoAimKatanaMargin, c.Tuning.autoAimKatanaMargin);
        }
    }
}
