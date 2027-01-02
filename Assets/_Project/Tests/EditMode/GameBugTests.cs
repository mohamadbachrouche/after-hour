using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Items;
using AfterHour.Partner;
using AfterHour.Player;
using AfterHour.UI;

namespace AfterHour.Tests
{
    /// <summary>
    /// Regression tests for bugs found in the game: lifesteal and burn, what quit + continue brings back of the
    /// intermission, unreadable saves, cooldown seconds and the see-through HUD. Real gameplay services, no fakes.
    /// </summary>
    public class GameBugTests
    {
        const float Dt = 0.02f;

        /// <summary>Always gives the same command to the player.</summary>
        sealed class FixedPlayerBrain : IPlayerBrain
        {
            public PlayerCommand Cmd;
            public PlayerCommand Decide(HeroBody body, float dt) => Cmd;
        }

        readonly List<GameObject> _objs = new List<GameObject>();
        [TearDown] public void TearDown() { foreach (var o in _objs) if (o != null) Object.DestroyImmediate(o); _objs.Clear(); }

        Arena NewArena()
        {
            var go = new GameObject("GameBugArena"); _objs.Add(go);
            var a = go.AddComponent<Arena>(); a.AutoTick = false;
            a.Initialise(GameConfig.LoadFromFolder("Assets/_Project/Config"), 99);
            ArenaBootstrap.InstallAll(a);
            a.Get<PartnerSpawner>().ForceEnabled = false;
            a.Get<RunFlow>().Store = new MemoryRunStore();
            return a;
        }

        static HostileBody Spawn(Arena a, Vector2 at)
        {
            var o = VampireSpawnOptions.Default; o.HpMul = 100f;
            var v = a.Get<IVampireFactory>().SpawnVampire("raver", at, o); v.Spawning = false;
            return v;
        }

        static void Steps(Arena a, float seconds) { for (int i = 0, n = Mathf.RoundToInt(seconds / Dt); i < n; i++) a.Step(Dt); }

        static PlayerBody Player(Arena a) => (PlayerBody)a.Get<IPlayerInfo>();

        // ------------------------------------------------------------------ lifesteal
        /// <summary>One shot with certain lifesteal on a hurt player; returns the HP gained.</summary>
        static float StealOnce(Arena a)
        {
            a.Run.Stats.lifesteal = 1f;
            var p = Player(a); p.Hp = p.MaxHp - 10f;
            float before = p.Hp;
            a.Get<ICombat>().DamageHostile(Spawn(a, new Vector2(100f, 300f)), 1f, HitKind.Pistol);
            return p.Hp - before;
        }

        [Test] public void Lifesteal_WorksFromTheFirstSecondOfTheNextRun()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>();
            flow.StartNewRun();
            a.SetPhase(RunPhase.Intermission);                                  // time passes, nobody attacks
            Steps(a, 20f);
            Assert.AreEqual(1f, StealOnce(a), 1e-3f, "late in the first run");
            flow.StartNewRun();
            Steps(a, 0.5f);
            Assert.AreEqual(1f, StealOnce(a), 1e-3f, "first second of the second run");
        }

        // ------------------------------------------------------------------ burn
        /// <summary>A vampire that stands still, in an arena where only the test and the fire damage it.</summary>
        HostileBody BurnSetup(out Arena a, out List<float> ticks)
        {
            a = NewArena(); a.Get<RunFlow>().StartNewRun();
            a.SetPhase(RunPhase.Intermission);                                  // no spawns, no attacks of the player
            a.Run.Stats.burn = true; a.Run.Stats.crit = 0f; a.Run.Stats.lifesteal = 0f;
            var v = Spawn(a, new Vector2(100f, 300f)); v.HypnoUntil = 1e9f;
            var list = ticks = new List<float>(); var arena = a;
            a.Events.DamageDealt += (e, hit, applied) => { if (e == v && hit.Source != DamageSource.PlayerGun) list.Add(arena.SimTime); };
            return v;
        }

        [Test] public void Burn_OneHit_GivesExactlyThreeTicks()
        {
            var v = BurnSetup(out var a, out var ticks);
            a.Get<ICombat>().DamageHostile(v, 1f, HitKind.Pistol);
            Steps(a, 8f);
            Assert.AreEqual(3, ticks.Count);
        }

        [Test] public void Burn_TicksUnderSustainedFire()
        {
            var v = BurnSetup(out var a, out var ticks);
            var combat = a.Get<ICombat>();
            for (int i = 0; i < 12; i++) { combat.DamageHostile(v, 1f, HitKind.Pistol); Steps(a, 0.25f); }
            Steps(a, 0.1f);
            Assert.GreaterOrEqual(ticks.Count, 2, "ticks while the shots keep coming");
            Assert.LessOrEqual(ticks.Count, 3, "one tick per second");
        }

        [Test] public void Burn_NotWithoutTheItem()
        {
            var v = BurnSetup(out var a, out var ticks);
            a.Run.Stats.burn = false;
            a.Get<ICombat>().DamageHostile(v, 1f, HitKind.Pistol);
            Steps(a, 5f);
            Assert.AreEqual(0, ticks.Count);
        }

        // ------------------------------------------------------------------ saved intermission
        /// <summary>A run in the intermission after the given wave.</summary>
        Arena AfterWave(int wave, out RunFlow flow)
        {
            var a = NewArena(); flow = a.Get<RunFlow>();
            flow.StartNewRun(); flow.StartWave(wave);
            flow.WaveCleared();
            Assert.AreEqual(RunPhase.Intermission, a.Phase);
            return a;
        }

        static void QuitAndContinue(Arena a)
        {
            a.SetPhase(RunPhase.Title);
            Assert.IsTrue(a.Get<RunFlow>().ContinueSavedRun());
        }

        static string Cards(RunFlow f) => string.Join(",", f.ChestOffers.Select(o => o.Slot + ":" + o.AbilityId));
        static string Shop(RunFlow f) => string.Join(",", f.ShopOffers.Select(o => o.ItemId + ":" + o.Price + ":" + o.Sold));
        static string Levels(RunFlow f) => string.Join(",", f.LevelOffers.Select(o => o.Id + ":" + o.Tier + ":" + o.Value));

        [Test] public void Chest_SurvivesContinue()
        {
            var a = AfterWave(10, out var flow);
            Assert.IsTrue(flow.HasChest);
            QuitAndContinue(a);
            Assert.IsTrue(flow.HasChest);
            flow.OpenChestNow();
            Assert.AreEqual(RunPhase.Chest, a.Phase);
            Assert.AreEqual(2, flow.ChestOffers.Count);
        }

        [Test] public void Chest_OpenedCardsComeBackAndAPickedChestDoesNot()
        {
            var a = AfterWave(10, out var flow);
            flow.OpenChestNow();
            string cards = Cards(flow);
            for (int i = 0; i < 3; i++)
            {
                QuitAndContinue(a);
                Assert.IsTrue(flow.HasChest);
                flow.OpenChestNow();
                Assert.AreEqual(cards, Cards(flow));
            }
            flow.PickChest(0);
            string q = a.Run.AbilityQ, space = a.Run.AbilitySpace;
            QuitAndContinue(a);
            Assert.IsFalse(flow.HasChest);
            Assert.AreEqual(q, a.Run.AbilityQ); Assert.AreEqual(space, a.Run.AbilitySpace);
        }

        [Test] public void Chest_NotAfterAnOrdinaryWave()
        {
            var a = AfterWave(3, out var flow);
            QuitAndContinue(a);
            Assert.IsFalse(flow.HasChest);
        }

        [Test] public void Shop_SurvivesContinue()
        {
            var a = AfterWave(3, out var flow);
            a.Run.AddMarks(1000);
            flow.OpenShop();
            Assert.IsTrue(flow.RerollShop());
            Assert.AreEqual(a.Config.Economy.rerollBase + a.Config.Economy.rerollStep, flow.ShopRerollCost);
            Assert.IsTrue(flow.Buy(0));
            string shop = Shop(flow); int cost = flow.ShopRerollCost, marks = a.Run.Marks;
            QuitAndContinue(a);
            Assert.AreEqual(shop, Shop(flow));
            Assert.AreEqual(cost, flow.ShopRerollCost, "the paid reroll is not refunded");
            Assert.AreEqual(marks, a.Run.Marks);
        }

        [Test] public void Shop_UsedFreeRerollStaysUsed()
        {
            var a = AfterWave(3, out var flow);
            flow.EditBuild(r => r.Owned.Add(a.Config.Economy.items.First(it =>
                StatsCalculator.Compute(a.Config, new List<UpgradePick>(), new List<string> { it.id }).freeReroll).id));
            flow.OpenShop();
            Assert.AreEqual(0, flow.ShopRerollCost);
            QuitAndContinue(a);
            flow.OpenShop();
            Assert.AreEqual(0, flow.ShopRerollCost, "unused stays unused");
            Assert.IsTrue(flow.RerollShop());
            string shop = Shop(flow);
            QuitAndContinue(a);
            Assert.AreEqual(shop, Shop(flow));
            Assert.AreEqual(a.Config.Economy.rerollBase, flow.ShopRerollCost);
        }

        [Test] public void LevelUpCards_SurviveContinue()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>();
            flow.StartNewRun(); flow.StartWave(3);
            a.Run.PendingLevels = 2; a.Run.AddMarks(1000);
            flow.WaveCleared();
            Assert.AreEqual(RunPhase.LevelUp, a.Phase);
            Assert.IsTrue(flow.RerollLevelUp());
            string cards = Levels(flow); int cost = flow.LevelRerollCost, marks = a.Run.Marks;
            QuitAndContinue(a);
            Assert.AreEqual(RunPhase.LevelUp, a.Phase);
            Assert.AreEqual(cards, Levels(flow));
            Assert.AreEqual(cost, flow.LevelRerollCost);
            Assert.AreEqual(marks, a.Run.Marks);
            flow.PickLevelUp(0);
            cards = Levels(flow); cost = flow.LevelRerollCost;                   // the second pending level
            Assert.AreEqual(a.Config.Economy.levelRerollBase, cost);
            QuitAndContinue(a);
            Assert.AreEqual(cards, Levels(flow));
            Assert.AreEqual(1, a.Run.Picks.Count); Assert.AreEqual(1, a.Run.PendingLevels);
        }

        // ------------------------------------------------------------------ unreadable and old saves
        [TestCase("")]
        [TestCase("{")]
        [TestCase("not json")]
        [TestCase("truncated")]
        [TestCase("{\"Wave\":0}")]
        [TestCase("{\"Wave\":5,\"SaveVersion\":999}")]
        public void UnusableSave_IsIgnoredAndTheArenaStaysUntouched(string json)
        {
            var a = AfterWave(3, out var flow);
            if (json == "truncated") { string real = flow.Store.LoadRun(); json = real.Substring(0, real.Length / 2); }
            flow.Store.SaveRun(json);
            var run = a.Run; var phase = a.Phase; Spawn(a, new Vector2(100f, 300f));
            Assert.IsFalse(flow.HasSavedRun);
            Assert.AreEqual(0, flow.SavedWave);
            Assert.IsFalse(flow.PeekSavedTempo(out _, out _));
            Assert.IsFalse(flow.ContinueSavedRun());
            Assert.AreSame(run, a.Run); Assert.AreEqual(phase, a.Phase);
            Assert.AreEqual(1, a.Roster.Count(EntityKind.Vampire));
        }

        [Test] public void OldSave_WithoutVersion_GetsAFreshShopAndNoChest()
        {
            var a = NewArena(); var flow = a.Get<RunFlow>();
            flow.Store.SaveRun("{\"Wave\":10,\"Marks\":-4,\"AbilityQ\":\"nonsense\",\"AbilitySpace\":\"\"}");
            Assert.AreEqual(10, flow.SavedWave);
            Assert.IsTrue(flow.ContinueSavedRun());
            Assert.AreEqual(RunPhase.Intermission, a.Phase);
            Assert.IsFalse(flow.HasChest);
            Assert.AreEqual(a.Config.Economy.shopSlots, flow.ShopOffers.Count);
            Assert.AreEqual(0, a.Run.Marks);
            Assert.AreEqual("ult", a.Run.AbilityQ); Assert.AreEqual("dash", a.Run.AbilitySpace);
        }

        // ------------------------------------------------------------------ cooldown seconds
        PlayerBody UseAbility(string q, string space, out Arena a)
        {
            a = NewArena(); a.Get<RunFlow>().StartNewRun();
            a.Run.AbilityQ = q; a.Run.AbilitySpace = space;
            a.Run.Stats.dashCd = a.Config.Tuning.dashCooldown * 0.6f; a.Run.Stats.ultGain = 0.5f;
            var p = Player(a);
            p.Brain = new FixedPlayerBrain { Cmd = new PlayerCommand { Q = true, Space = true, AimPoint = p.Position + Vector2.right * 50f } };
            a.Step(Dt);
            return p;
        }

        [Test] public void CooldownSeconds_OfTheDashIncludeItems()
        {
            var p = UseAbility("ult", "dash", out var a);
            float expected = PlayerMath.DashCooldown(a.Run.Stats.dashCd, a.Config.Tuning.dashMinCooldown);
            Assert.AreEqual(expected, p.SpaceCooldownLeft, 1e-3f);
            Assert.AreEqual(0f, p.QCooldownLeft, "the ult has no cooldown");
        }

        [Test] public void CooldownSeconds_OfSpaceAndQAbilitiesIncludeItems()
        {
            var p = UseAbility("subwoofer", "bats", out var a);
            var c = a.Config.Abilities;
            float space = PlayerMath.SpaceCooldown(c.batsCd, a.Run.Stats.dashCd, a.Config.Tuning.dashCooldown);
            float q = PlayerMath.QCooldown(c.subwooferCd, a.Run.Stats.ultGain);
            Assert.Less(space, c.batsCd); Assert.Less(q, c.subwooferCd);
            Assert.AreEqual(space, p.SpaceCooldownLeft, 1e-3f);
            Assert.AreEqual(q, p.QCooldownLeft, 1e-3f);
        }

        // ------------------------------------------------------------------ see-through HUD
        [Test] public void HudCover_MapsTheBlockToSimPixelsAndFadesByWhoIsBehindIt()
        {
            var r = HudCover.SimRect(30f, 60f, 300f, 150f, 1920f, 640f);
            Assert.AreEqual(10f, r.xMin, 1e-4f); Assert.AreEqual(20f, r.yMin, 1e-4f);
            Assert.AreEqual(100f, r.width, 1e-4f); Assert.AreEqual(50f, r.height, 1e-4f);
            Assert.IsTrue(HudCover.Covers(r, new Vector2(50f, 40f)));
            Assert.IsTrue(HudCover.Covers(r, new Vector2(r.xMax + HudCover.CharacterPad - 1f, 40f)));
            Assert.IsFalse(HudCover.Covers(r, new Vector2(r.xMax + HudCover.CharacterPad + 1f, 40f)));
            Assert.IsFalse(HudCover.Covers(r, new Vector2(50f, r.yMax + HudCover.CharacterPad + 1f)));
            Assert.AreEqual(HudCover.Clear, HudCover.Alpha(false, false));
            Assert.AreEqual(HudCover.OverOthers, HudCover.Alpha(false, true));
            Assert.AreEqual(HudCover.OverPlayer, HudCover.Alpha(true, true));
        }
    }
}
