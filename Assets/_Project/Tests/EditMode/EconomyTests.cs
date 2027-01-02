using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Items;

namespace AfterHour.Tests
{
    /// <summary>
    /// EditMode tests of the economy: stat calculation, armour, XP curve, shop and level-up rules,
    /// end-of-wave marks / interest / regen and the run phase machine (with fake player / wave services).
    /// </summary>
    public class EconomyTests
    {
        GameConfig _cfg;
        readonly List<GameObject> _objs = new List<GameObject>();

        [SetUp] public void SetUp() { _cfg = GameConfig.LoadFromFolder("Assets/_Project/Config"); }
        [TearDown] public void TearDown() { foreach (var o in _objs) if (o != null) Object.DestroyImmediate(o); _objs.Clear(); }

        RunState NewRun(int wave = 1)
        {
            var r = new RunState(); r.Bind(_cfg, null); r.Wave = wave; return r;
        }

        // ------------------------------------------------------------------ fakes
        sealed class FakeHero : HeroBody
        {
            public override EntityKind Kind => EntityKind.Player;
            public override void SimTick(float dt) { }
            public override float TakeDamage(in DamageInfo hit) => 0;
            public override bool Hurt(float damage, Vector2 from, bool knockback) => false;
            public override void Heal(float amount) { Hp = Mathf.Min(MaxHp, Hp + amount); }
        }
        sealed class FakePlayer : IPlayerInfo
        {
            public HeroBody Body { get; set; }
            public bool UsingKatana => false; public float UltPoints => 0; public float SpaceCooldown01 => 0; public float QCooldown01 => 0; public float SpaceCooldownLeft => 0; public float QCooldownLeft => 0;
            public Vector2 AimPoint => Vector2.zero; public bool KingRed => false; public float EnemySpeedMul => 1;
            public PartnerOrder PartnerOrder => PartnerOrder.None; public HostileBody FocusTarget => null;
            public int Resets;
            public void AddUlt(float p) { } public void OnKill(HostileBody v) { } public void ResetForWave() { Resets++; } public void ResetAbilityCooldown(string slot) { }
            public void SwitchWeapon(bool silent) { }
        }
        sealed class FakeWave : IWaveInfo
        {
            public int Wave { get; set; } public bool IsBossWave => false; public bool Endless => false; public float TimeLeft => 0; public float Duration => 0;
            public int MaxAlive => 0; public bool Blackout => false; public int Started;
            public IReadOnlyList<string> ModifierKeys(int w) => new string[0];
            public IReadOnlyList<string> ActiveEvents => new string[0];
            public void StartWave(int w) { Wave = w; Started = w; }
        }
        sealed class FakeSpawner : IHeroSpawner { public int Calls; public void ResetHeroes(bool f) { Calls++; } }

        sealed class World { public Arena A; public RunFlow Flow; public FakeHero Hero; public FakePlayer Player; public FakeWave Wave; public FakeSpawner Spawner; }

        World NewWorld()
        {
            var go = new GameObject("arena"); _objs.Add(go);
            var a = go.AddComponent<Arena>(); a.AutoTick = false; a.Initialise(_cfg, 4242);
            ItemsInstaller.Install(a);
            var hg = new GameObject("hero"); hg.transform.SetParent(go.transform); _objs.Add(hg);
            var hero = hg.AddComponent<FakeHero>(); hero.Init(a, new Vector2(320, 230)); hero.MaxHp = 100; hero.Hp = 100;
            var w = new World { A = a, Flow = a.Get<RunFlow>(), Hero = hero, Player = new FakePlayer { Body = hero }, Wave = new FakeWave(), Spawner = new FakeSpawner() };
            a.Register<IPlayerInfo>(w.Player); a.Register<IWaveInfo>(w.Wave); a.Register<IHeroSpawner>(w.Spawner);
            return w;
        }

        /// <summary>Ticks entities by hand (Arena.Step would Destroy removed objects, not allowed in edit mode).</summary>
        static void Tick(World w, float dt)
        {
            foreach (EntityKind k in System.Enum.GetValues(typeof(EntityKind)))
                foreach (var e in w.A.Roster.Of(k).ToList()) if (!e.Removed) e.SimTick(dt);
        }

        // ------------------------------------------------------------------ stats
        [Test] public void BaseStats_HundredHp()
        {
            var s = StatsCalculator.Compute(_cfg, null, null);
            Assert.AreEqual(100, s.maxHp); Assert.AreEqual(1f, s.dmgMul, 1e-5f); Assert.AreEqual(1f, s.speed, 1e-5f);
            Assert.AreEqual(_cfg.Tuning.dashCooldown, s.dashCd, 1e-5f);
        }

        [Test] public void UpgradeTiers_HalfRoundedUp_AndFullOnes()
        {
            // non-full: ceil(base*(tier+1)/2), e.g. u_dmg base 4 -> 2,4,6,8,10
            var dmg = _cfg.Economy.Upgrade("u_dmg");
            var exp = new[] { 2f, 4f, 6f, 8f, 10f };
            for (int t = 0; t < 5; t++) Assert.AreEqual(exp[t], EconomyConfig.UpgradeValue(dmg, t));
            // u_hp base 10: 5,10,15,20,25 ; u_luck base 5: ceil(2.5)=3,5,8,10,13
            Assert.AreEqual(5f, EconomyConfig.UpgradeValue(_cfg.Economy.Upgrade("u_hp"), 0));
            Assert.AreEqual(3f, EconomyConfig.UpgradeValue(_cfg.Economy.Upgrade("u_luck"), 0));
            Assert.AreEqual(8f, EconomyConfig.UpgradeValue(_cfg.Economy.Upgrade("u_luck"), 2));
            // full upgrades: 1..5x
            foreach (var id in new[] { "u_kdmg", "u_pdmg", "u_armor", "u_steal" })
            {
                var u = _cfg.Economy.Upgrade(id); Assert.IsTrue(u.full, id);
                for (int t = 0; t < 5; t++) Assert.AreEqual(u.baseValue * (t + 1), EconomyConfig.UpgradeValue(u, t), id);
            }
            var s = StatsCalculator.Compute(_cfg, new[] { new UpgradePick("u_hp", 4), new UpgradePick("u_pdmg", 2) }, null);
            Assert.AreEqual(125, s.maxHp); Assert.AreEqual(3f, s.pistolDmg);
        }

        [Test] public void ItemStats_Stack()
        {
            var a = _cfg.Economy.items.First(i => i.stats.Any(sv => sv.stat == "dmgPct"));
            var sum = a.stats.Where(sv => sv.stat == "dmgPct").Sum(sv => sv.value);
            var one = StatsCalculator.Compute(_cfg, new[] { new UpgradePick("u_dmg", 1) }, new[] { a.id });
            Assert.AreEqual(Mathf.Max(_cfg.Tuning.minDmgMul, 1f + (4f + sum) / 100f), one.dmgMul, 1e-4f);
            // two picks stack linearly
            var two = StatsCalculator.Compute(_cfg, new[] { new UpgradePick("u_hp", 0), new UpgradePick("u_hp", 1) }, null);
            Assert.AreEqual(100 + 5 + 10, two.maxHp);
        }

        [Test] public void Clamps_Apply()
        {
            var bad = new ItemDef
            {
                id = "t_bad", price = 1,
                stats = new[]
                {
                    new StatValue { stat = "speed", value = -500 }, new StatValue { stat = "atkSpeed", value = -500 },
                    new StatValue { stat = "dodge", value = 500 }, new StatValue { stat = "dashCdPct", value = -500 },
                    new StatValue { stat = "dmgPct", value = -500 }, new StatValue { stat = "maxHp", value = -500 },
                }
            };
            _cfg.Economy.items = _cfg.Economy.items.Concat(new[] { bad }).ToArray(); _cfg.Economy.BuildIndex();
            var s = StatsCalculator.Compute(_cfg, null, new[] { "t_bad" });
            Assert.AreEqual(_cfg.Tuning.minSpeed, s.speed, 1e-5f);
            Assert.AreEqual(_cfg.Tuning.minFireRate, s.fireRate, 1e-5f);
            Assert.AreEqual(_cfg.Tuning.maxDodge, s.dodge, 1e-5f);
            Assert.AreEqual(_cfg.Tuning.minDmgMul, s.dmgMul, 1e-5f);
            Assert.AreEqual(1, s.maxHp);
            Assert.AreEqual(_cfg.Tuning.dashCooldown * (1f - _cfg.Tuning.maxDashCdReduction), s.dashCd, 1e-4f);
        }

        [Test] public void DashCooldown_ReducedByPercent()
        {
            var item = new ItemDef { id = "t_dash", price = 1, stats = new[] { new StatValue { stat = "dashCdPct", value = -20 } } };
            _cfg.Economy.items = _cfg.Economy.items.Concat(new[] { item }).ToArray(); _cfg.Economy.BuildIndex();
            var s = StatsCalculator.Compute(_cfg, null, new[] { "t_dash" });
            Assert.AreEqual(_cfg.Tuning.dashCooldown * 0.8f, s.dashCd, 1e-4f);
        }

        [Test] public void ArmorFactor_Brotato()
        {
            Assert.AreEqual(1f, StatsCalculator.ArmorFactor(0), 1e-5f);
            Assert.AreEqual(0.5f, StatsCalculator.ArmorFactor(15), 1e-5f);
            Assert.AreEqual(0.25f, StatsCalculator.ArmorFactor(45), 1e-5f);
            Assert.AreEqual(1.5f, StatsCalculator.ArmorFactor(-15), 1e-5f);
            Assert.Greater(StatsCalculator.ArmorFactor(-5), 1f);
            Assert.AreEqual(5, StatsCalculator.PlayerDamageTaken(10, 15));
            Assert.AreEqual(1, StatsCalculator.PlayerDamageTaken(1, 100));
        }

        // ------------------------------------------------------------------ xp
        [Test] public void XpCurve()
        {
            var r = NewRun();
            Assert.AreEqual(10, _cfg.Economy.XpNeeded(0)); Assert.AreEqual(15, _cfg.Economy.XpNeeded(1)); Assert.AreEqual(35, _cfg.Economy.XpNeeded(5));
            Assert.AreEqual(10, r.XpNeeded);
        }

        [Test] public void GainXp_MultipleLevels()
        {
            var r = NewRun();
            int ups = r.GainXp(30);   // 10 -> L1, 15 -> L2, 5 left
            Assert.AreEqual(2, ups); Assert.AreEqual(2, r.Level); Assert.AreEqual(5, r.Xp); Assert.AreEqual(2, r.PendingLevels);
            Assert.AreEqual(0, r.GainXp(5)); Assert.AreEqual(10, r.Xp);
            Assert.AreEqual(1, r.GainXp(10)); Assert.AreEqual(3, r.Level); Assert.AreEqual(0, r.Xp);
        }

        // ------------------------------------------------------------------ shop
        ShopService NewShop(int seed = 1) => new ShopService(_cfg, new SimRandom(seed));

        [Test] public void ShopPrices_WithDiscount()
        {
            var run = NewRun(); var shop = NewShop();
            var it = new ItemDef { id = "p", price = 20 };
            Assert.AreEqual(20, shop.PriceOf(run, it));
            run.Stats.discount = 0.5f; Assert.AreEqual(10, shop.PriceOf(run, it));
            run.Stats.discount = 5f;   Assert.AreEqual(2, shop.PriceOf(run, it));    // capped at 90 %
            run.Stats.discount = 0.9f; Assert.AreEqual(1, shop.PriceOf(run, new ItemDef { id = "q", price = 1 })); // min 1
            Assert.AreEqual(8, shop.PriceOf(run, new ItemDef { id = "r", price = 80 }));
        }

        [Test] public void ShopBuy_SpendsOwnsAndMarksSold()
        {
            var run = NewRun(); var shop = NewShop(); run.AddMarks(1000);
            shop.NewVisit(run);
            Assert.AreEqual(4, shop.Offers.Count);
            var first = shop.Offers[0]; int price = first.Price;
            Assert.AreEqual(PurchaseResult.Ok, shop.Buy(run, 0));
            Assert.AreEqual(1000 - price, run.Marks); Assert.IsTrue(run.Owns(first.ItemId)); Assert.IsTrue(first.Sold);
            Assert.AreEqual(PurchaseResult.Sold, shop.Buy(run, 0));
            Assert.AreEqual(PurchaseResult.Invalid, shop.Buy(run, 9));
            run.AddMarks(-run.Marks);
            var other = shop.Offers.FindIndex(o => !o.Sold);
            Assert.AreEqual(PurchaseResult.Poor, shop.Buy(run, other));
        }

        [Test] public void ShopReroll_CostSequence_5_7_9()
        {
            var run = NewRun(); var shop = NewShop(); run.AddMarks(1000); shop.NewVisit(run);
            var costs = new List<int>();
            for (int i = 0; i < 3; i++) { costs.Add(shop.RerollCost(run)); Assert.AreEqual(PurchaseResult.Ok, shop.Reroll(run)); }
            CollectionAssert.AreEqual(new[] { 5, 7, 9 }, costs);
            Assert.AreEqual(1000 - 21, run.Marks);
            shop.NewVisit(run); Assert.AreEqual(5, shop.RerollCost(run));   // new visit resets
        }

        [Test] public void ShopReroll_FreeOncePerVisit()
        {
            var run = NewRun(); var shop = NewShop(); run.AddMarks(100); run.Stats.freeReroll = true; shop.NewVisit(run);
            Assert.AreEqual(0, shop.RerollCost(run));
            shop.Reroll(run); Assert.AreEqual(100, run.Marks);
            Assert.AreEqual(5, shop.RerollCost(run));     // free one did not raise the paid counter
            shop.Reroll(run); Assert.AreEqual(95, run.Marks); Assert.AreEqual(7, shop.RerollCost(run));
            shop.NewVisit(run); Assert.AreEqual(0, shop.RerollCost(run));
        }

        [Test] public void ShopReroll_PoorFails()
        {
            var run = NewRun(); var shop = NewShop(); shop.NewVisit(run);
            Assert.AreEqual(PurchaseResult.Poor, shop.Reroll(run));
        }

        [Test] public void ShopOffers_NoDuplicates_RespectOwned()
        {
            var run = NewRun(25);
            var rng = new SimRandom(7); var shop = new ShopService(_cfg, rng);
            var all = _cfg.Economy.items.Select(i => i.id).ToList();
            for (int n = 0; n < 300; n++)
            {
                run.Owned.Clear();
                foreach (var id in all) if (rng.Chance(0.4f)) run.Owned.Add(id);
                shop.Roll(run);
                var ids = shop.Offers.Select(o => o.ItemId).ToList();
                Assert.AreEqual(ids.Count, ids.Distinct().Count());
                foreach (var id in ids) Assert.IsFalse(run.Owned.Contains(id), id);
                Assert.AreEqual(4, ids.Count);
            }
        }

        [Test] public void ShopOffers_FewItemsLeft_FillsWhatExists()
        {
            var run = NewRun(25); var shop = NewShop();
            foreach (var it in _cfg.Economy.items.Skip(2)) run.Owned.Add(it.id);
            shop.Roll(run);
            Assert.AreEqual(2, shop.Offers.Count);
        }

        [Test] public void RarityPhase_ByWave()
        {
            var shop = NewShop();
            CollectionAssert.AreEqual(_cfg.Economy.rarityWeights0, shop.RarityWeights(NewRun(1)));
            CollectionAssert.AreEqual(_cfg.Economy.rarityWeights0, shop.RarityWeights(NewRun(9)));
            CollectionAssert.AreEqual(_cfg.Economy.rarityWeights1, shop.RarityWeights(NewRun(10)));
            CollectionAssert.AreEqual(_cfg.Economy.rarityWeights1, shop.RarityWeights(NewRun(19)));
            CollectionAssert.AreEqual(_cfg.Economy.rarityWeights2, shop.RarityWeights(NewRun(20)));
            var run = NewRun(1); run.Stats.luck = 1f;
            var w = shop.RarityWeights(run);
            Assert.AreEqual(90f, w[0]); Assert.AreEqual(18f, w[1], 1e-4f); Assert.AreEqual(2f, w[2], 1e-4f);
            run.Stats.luck = -5f; Assert.AreEqual(0.9f, shop.RarityWeights(run)[1], 1e-4f);   // min factor 0.1
        }

        [Test] public void EarlyShop_NeverOffersLegendOrMythic()
        {
            var run = NewRun(3); var shop = new ShopService(_cfg, new SimRandom(11));
            for (int n = 0; n < 300; n++)
            {
                shop.Roll(run);
                foreach (var o in shop.Offers) Assert.LessOrEqual(_cfg.Economy.Item(o.ItemId).rarity, 2);
            }
        }

        [Test] public void LateShop_CanOfferMythic()
        {
            var run = NewRun(30); var shop = new ShopService(_cfg, new SimRandom(11)); bool seen = false;
            for (int n = 0; n < 400 && !seen; n++) { shop.Roll(run); seen = shop.Offers.Any(o => _cfg.Economy.Item(o.ItemId).rarity == 4); }
            Assert.IsTrue(seen);
        }

        // ------------------------------------------------------------------ level-up
        [Test] public void LevelReroll_CostSequence_2_4_6()
        {
            var run = NewRun(); var lvl = new LevelUpService(_cfg, new SimRandom(3)); run.AddMarks(100); lvl.Open(run);
            var costs = new List<int>();
            for (int i = 0; i < 3; i++) { costs.Add(lvl.RerollCost); Assert.IsTrue(lvl.Reroll(run)); }
            CollectionAssert.AreEqual(new[] { 2, 4, 6 }, costs);
            Assert.AreEqual(100 - 12, run.Marks);
            lvl.Open(run); Assert.AreEqual(2, lvl.RerollCost);
        }

        [Test] public void LevelReroll_PoorFails()
        {
            var run = NewRun(); var lvl = new LevelUpService(_cfg, new SimRandom(3)); lvl.Open(run);
            Assert.IsFalse(lvl.Reroll(run)); Assert.AreEqual(2, lvl.RerollCost);
        }

        [Test] public void LevelOffers_FourDistinct_AndPickApplies()
        {
            var run = NewRun(); var lvl = new LevelUpService(_cfg, new SimRandom(5));
            for (int n = 0; n < 100; n++)
            {
                lvl.Open(run);
                Assert.AreEqual(4, lvl.Offers.Count);
                Assert.AreEqual(4, lvl.Offers.Select(o => o.Id).Distinct().Count());
                foreach (var o in lvl.Offers) Assert.IsTrue(o.Tier >= 0 && o.Tier <= 4);
            }
            run.PendingLevels = 1; lvl.Open(run);
            var pick = lvl.Offers[2];
            Assert.IsTrue(lvl.Pick(run, 2));
            Assert.AreEqual(0, run.PendingLevels);
            Assert.AreEqual(pick.Id, run.Picks.Last().id); Assert.AreEqual(pick.Tier, run.Picks.Last().tier);
        }

        [Test] public void LevelTier_EarlyWavesOnlyLowTiers()
        {
            var run = NewRun(2); var lvl = new LevelUpService(_cfg, new SimRandom(9));
            for (int n = 0; n < 500; n++) Assert.LessOrEqual(lvl.RollTier(run), 2);
        }

        // ------------------------------------------------------------------ marks / interest / regen
        [Test] public void EndOfWaveMarks_LoseFortyPercent_Collect_Keep()
        {
            var w = NewWorld(); var f = (PickupFactory)w.A.Get<IPickupFactory>();
            for (int i = 0; i < 10; i++) f.DropMark(new Vector2(100 + i, 100));
            Assert.AreEqual(10, f.LyingMarks);
            Assert.AreEqual(0, f.EndOfWaveMarks(false, true, 0.4f)); Assert.AreEqual(10, f.LyingMarks);   // Goldene Pfandflasche
            Assert.AreEqual(-4, f.EndOfWaveMarks(false, false, 0.4f)); Assert.AreEqual(6, f.LyingMarks);
            Assert.AreEqual(6, f.EndOfWaveMarks(true, false, 0.4f)); Assert.AreEqual(0, f.LyingMarks);    // Flaschensammler
            Assert.AreEqual(6, w.A.Run.Marks);
        }

        [Test] public void MarkPickup_MagnetAndCollect()
        {
            var w = NewWorld(); var f = (PickupFactory)w.A.Get<IPickupFactory>();
            w.A.SetPhase(RunPhase.Playing);
            f.DropMark(w.Hero.Position + new Vector2(30, 0));       // inside magnet radius 42
            f.DropMark(w.Hero.Position + new Vector2(200, 0));      // far away
            for (int i = 0; i < 60; i++) Tick(w, 0.02f);
            Assert.AreEqual(1, w.A.Run.Marks);
            Assert.AreEqual(1, f.LyingMarks);
        }

        [Test] public void WaveCleared_InterestAndRegen()
        {
            var w = NewWorld();
            w.Flow.StartNewRun();
            w.A.Run.Wave = 3; w.A.Run.AddMarks(100);
            w.A.Run.Stats.interest = 0.05f; w.A.Run.Stats.regen = 7f;
            w.Hero.Hp = 50;
            w.Flow.WaveCleared();
            Assert.AreEqual(RunPhase.Intermission, w.A.Phase);
            Assert.AreEqual(105, w.A.Run.Marks); Assert.AreEqual(5, w.Flow.LastInterest);
            Assert.AreEqual(57f, w.Hero.Hp); Assert.AreEqual(7, w.Flow.LastHealed);
            Assert.AreEqual(3, w.Flow.LastWaveCleared);
            Assert.AreEqual(4, w.Flow.ShopOffers.Count);
        }

        [Test] public void WaveCleared_RegenCappedAtMaxHp()
        {
            var w = NewWorld(); w.Flow.StartNewRun();
            w.A.Run.Stats.regen = 10f; w.Hero.Hp = 96;
            w.Flow.WaveCleared();
            Assert.AreEqual(100f, w.Hero.Hp); Assert.AreEqual(4, w.Flow.LastHealed);
        }

        [Test] public void WaveCleared_MarkLossOnFloor_And_NoInterestWithoutMarks()
        {
            var w = NewWorld(); w.Flow.StartNewRun();
            var f = (PickupFactory)w.A.Get<IPickupFactory>();
            for (int i = 0; i < 5; i++) f.DropMark(new Vector2(100, 100));
            w.A.Run.Stats.interest = 0.5f;
            w.Flow.WaveCleared();
            Assert.AreEqual(-2, w.Flow.LastLyingDelta); Assert.AreEqual(3, f.LyingMarks); Assert.AreEqual(0, w.Flow.LastInterest);
        }

        // ------------------------------------------------------------------ phase machine
        [Test] public void StartNewRun_SetsUpWaveOne()
        {
            var w = NewWorld(); w.Flow.Bpm = 160f;
            w.Flow.StartNewRun();
            Assert.AreEqual(RunPhase.Playing, w.A.Phase); Assert.AreEqual(1, w.A.Run.Wave); Assert.AreEqual(1, w.Wave.Started);
            Assert.AreEqual(160, w.A.Run.BpmPreset); Assert.AreEqual(Arena.TempoForBpm(160f), w.A.Tempo, 1e-5f);
            Assert.AreEqual(1, w.Spawner.Calls); Assert.AreEqual(1, w.Player.Resets);
        }

        [Test] public void Intermission_ShopAndContinueRules()
        {
            var w = NewWorld(); w.Flow.StartNewRun();
            w.Flow.OpenShop(); Assert.AreEqual(RunPhase.Playing, w.A.Phase);        // only from intermission
            w.Flow.ContinueToNextWave(); Assert.AreEqual(1, w.A.Run.Wave);
            w.Flow.WaveCleared();
            w.Flow.OpenShop(); Assert.AreEqual(RunPhase.Shop, w.A.Phase);
            w.Flow.ContinueToNextWave(); Assert.AreEqual(RunPhase.Shop, w.A.Phase);
            w.Flow.CloseShop(); Assert.AreEqual(RunPhase.Intermission, w.A.Phase);
            w.Flow.ContinueToNextWave(); Assert.AreEqual(RunPhase.Playing, w.A.Phase); Assert.AreEqual(2, w.A.Run.Wave);
        }

        [Test] public void Buy_InShop_AddsMaxHpHeal()
        {
            var w = NewWorld(); w.Flow.StartNewRun(); w.A.Run.AddMarks(1000);
            w.Flow.WaveCleared(); w.Flow.OpenShop();
            var hp = _cfg.Economy.items.First(i => i.stats.Where(s => s.stat == "maxHp").Sum(s => s.value) > 0);
            w.Flow.Shop.Offers[0].ItemId = hp.id; w.Flow.Shop.RefreshPrices(w.A.Run);
            int slot = 0;
            float before = w.Hero.Hp;
            Assert.IsTrue(w.Flow.Buy(slot));
            Assert.Greater(w.Hero.MaxHp, 100f); Assert.Greater(w.Hero.Hp, before);
        }

        [Test] public void Pause_TogglesOnlyPlaying()
        {
            var w = NewWorld(); w.Flow.StartNewRun();
            w.Flow.TogglePause(); Assert.AreEqual(RunPhase.Paused, w.A.Phase);
            w.Flow.TogglePause(); Assert.AreEqual(RunPhase.Playing, w.A.Phase);
        }

        [Test] public void PendingLevels_OpenLevelUp_ThenBackToIntermission()
        {
            var w = NewWorld(); w.Flow.StartNewRun();
            w.A.Run.GainXp(30);  // 2 pending
            w.Flow.WaveCleared();
            Assert.AreEqual(RunPhase.LevelUp, w.A.Phase); Assert.AreEqual(4, w.Flow.LevelOffers.Count);
            w.Flow.PickLevelUp(0); Assert.AreEqual(RunPhase.LevelUp, w.A.Phase); Assert.AreEqual(1, w.A.Run.PendingLevels);
            w.Flow.PickLevelUp(1); Assert.AreEqual(RunPhase.Intermission, w.A.Phase); Assert.AreEqual(2, w.A.Run.Picks.Count);
        }

        [Test] public void LevelUp_RerollCostsMarks()
        {
            var w = NewWorld(); w.Flow.StartNewRun(); w.A.Run.GainXp(10); w.A.Run.AddMarks(3);
            w.Flow.WaveCleared();
            Assert.AreEqual(2, w.Flow.LevelRerollCost);
            Assert.IsTrue(w.Flow.RerollLevelUp()); Assert.AreEqual(1, w.A.Run.Marks); Assert.AreEqual(4, w.Flow.LevelRerollCost);
            Assert.IsFalse(w.Flow.RerollLevelUp());
        }

        [Test] public void WinAtWave40_ThenEndless()
        {
            var w = NewWorld(); w.Flow.StartNewRun();
            w.Flow.StartWave(_cfg.Waves.totalWaves);
            w.Flow.BossDefeatedFinal();
            Assert.AreEqual(RunPhase.Win, w.A.Phase); Assert.AreEqual(40, w.Flow.BestWave);
            w.Flow.ContinueEndless();
            Assert.IsTrue(w.A.Run.Endless); Assert.AreEqual(RunPhase.Intermission, w.A.Phase);
            w.Flow.ContinueToNextWave(); Assert.AreEqual(41, w.A.Run.Wave);
            w.Flow.WaveCleared(); Assert.AreEqual(RunPhase.Intermission, w.A.Phase);   // no second win
        }

        [Test] public void GameOver_SavesBestWaveMinusOne_ClearsSave()
        {
            var w = NewWorld(); w.Flow.StartNewRun();
            w.Flow.WaveCleared(); w.Flow.ContinueToNextWave(); w.Flow.WaveCleared(); w.Flow.ContinueToNextWave();   // now in wave 3
            Assert.IsTrue(w.Flow.HasSavedRun);
            w.Flow.GameOver();
            Assert.AreEqual(RunPhase.GameOver, w.A.Phase); Assert.AreEqual(2, w.Flow.BestWave); Assert.IsFalse(w.Flow.HasSavedRun);
        }

        [TestCase(40, 2, 40)]   // won, then died early: the old game-over record was too low
        [TestCase(2, 7, 7)]
        [TestCase(0, 7, 7)]
        [TestCase(5, 0, 5)]
        public void BestWave_OldSecondRecordIsMerged_HigherOneWins(int kept, int old, int expected)
        {
            const string prefix = "afterhour.test.";
            string[] keys = { prefix + "best", prefix + "bestWave" };
            foreach (var k in keys) PlayerPrefs.DeleteKey(k);
            try
            {
                if (old > 0) PlayerPrefs.SetInt(keys[0], old);
                if (kept > 0) PlayerPrefs.SetInt(keys[1], kept);
                Assert.AreEqual(expected, new PlayerPrefsRunStore(prefix).BestWave);
                Assert.IsFalse(PlayerPrefs.HasKey(keys[0]), "only one record is left");
                Assert.AreEqual(expected, new PlayerPrefsRunStore(prefix).BestWave);
            }
            finally { foreach (var k in keys) PlayerPrefs.DeleteKey(k); }
        }

        [Test] public void SaveAndContinue_RestoresRun()
        {
            var w = NewWorld(); w.Flow.StartNewRun();
            w.A.Run.AddMarks(77); w.A.Run.Owned.Add("x_test0"); w.A.Run.Picks.Add(new UpgradePick("u_hp", 3)); w.A.Run.Recalc();
            w.Flow.WaveCleared();            // saves in intermission
            Assert.IsTrue(w.Flow.HasSavedRun);
            w.Flow.StartNewRun();             // clears the save
            Assert.IsFalse(w.Flow.HasSavedRun);
            w.A.Run.Wave = 4; w.A.Run.AddMarks(11); w.A.Run.Owned.Add("x_test1"); w.A.Run.Picks.Add(new UpgradePick("u_hp", 4)); w.A.Run.Recalc();
            w.Flow.WaveCleared();
            Assert.IsTrue(w.Flow.ContinueSavedRun());
            Assert.AreEqual(RunPhase.Intermission, w.A.Phase); Assert.AreEqual(4, w.A.Run.Wave); Assert.GreaterOrEqual(w.A.Run.Marks, 11);
            Assert.IsTrue(w.A.Run.Owns("x_test1")); Assert.AreEqual(1, w.A.Run.Picks.Count);
            Assert.AreEqual(w.A.Run.Picks[0].tier, 4);
            Assert.AreEqual(125, w.A.Run.Stats.maxHp);
        }

        [Test] public void BossWave_SpawnsChest_OpenAndPick()
        {
            var w = NewWorld(); w.Flow.StartNewRun();
            w.Flow.StartWave(10);
            w.Flow.WaveCleared();
            Assert.IsTrue(w.Flow.HasChest);
            w.A.Run.AbilityQ = "ult"; w.A.Run.AbilitySpace = "dash";
            w.Flow.OpenChestNow();
            Assert.AreEqual(RunPhase.Chest, w.A.Phase); Assert.AreEqual(2, w.Flow.ChestOffers.Count);
            Assert.AreEqual("q", w.Flow.ChestOffers[0].Slot); Assert.AreNotEqual("ult", w.Flow.ChestOffers[0].AbilityId);
            Assert.AreEqual("space", w.Flow.ChestOffers[1].Slot); Assert.AreNotEqual("dash", w.Flow.ChestOffers[1].AbilityId);
            string newSpace = w.Flow.ChestOffers[1].AbilityId;
            w.Flow.PickChest(1);
            Assert.AreEqual(newSpace, w.A.Run.AbilitySpace); Assert.AreEqual("ult", w.A.Run.AbilityQ);
            Assert.AreEqual(RunPhase.Intermission, w.A.Phase); Assert.IsFalse(w.Flow.HasChest);
        }

        [Test] public void Chest_KeepAndWalkIn()
        {
            var w = NewWorld(); w.Flow.StartNewRun(); w.Flow.StartWave(10); w.Flow.WaveCleared();
            w.Hero.Position = _cfg.Arena.chestPos + new Vector2(_cfg.Arena.chestRadius + 30, 0);
            w.Flow.SimTick(0.02f); Assert.AreEqual(RunPhase.Intermission, w.A.Phase);
            w.Hero.Position = _cfg.Arena.chestPos + new Vector2(5, 0);
            w.Flow.SimTick(0.02f); Assert.AreEqual(RunPhase.Chest, w.A.Phase);
            string q = w.A.Run.AbilityQ, s = w.A.Run.AbilitySpace;
            w.Flow.PickChest(-1);
            Assert.AreEqual(q, w.A.Run.AbilityQ); Assert.AreEqual(s, w.A.Run.AbilitySpace); Assert.AreEqual(RunPhase.Intermission, w.A.Phase);
        }

        [Test] public void ToxicPuddle_HurtsInsideEllipseOnly()
        {
            var w = NewWorld();
            int hits = 0;
            w.A.Register<ICombat>(new CountingCombat(() => hits++));
            w.A.SetPhase(RunPhase.Playing);
            var f = (PickupFactory)w.A.Get<IPickupFactory>();
            f.SpawnToxic(w.Hero.Position + new Vector2(10, 0));     // inside rx 15
            f.SpawnToxic(w.Hero.Position + new Vector2(0, 20));     // outside ry 6
            Tick(w, 0.02f);
            Assert.AreEqual(1, hits);
            f.ClearHazards();
            Assert.AreEqual(0, w.A.Roster.Of(EntityKind.Hazard).Count(e => !e.Removed));
        }

        sealed class CountingCombat : ICombat
        {
            readonly System.Action _hit; public CountingCombat(System.Action hit) { _hit = hit; }
            public float DamageHostile(HostileBody t, float b, string k, float? a = null) => 0;
            public float DamageHostileByPartner(HostileBody t, float d, float a) => 0;
            public void Kill(HostileBody t, bool r) { }
            public void Blast(Vector2 c, float R, float d, float du, bool big, string k) { }
            public bool HurtPlayer(float damage, bool knockback = false, Vector2 from = default) { _hit(); return true; }
            public float EnemyDamage(float b) => b;
        }

        [Test] public void BotDecider_PlaysThroughIntermissions()
        {
            var w = NewWorld(); w.Flow.StartNewRun(); var bot = new BotRunDecider();
            w.A.Run.AddMarks(500); w.A.Run.GainXp(10);
            w.Flow.WaveCleared();
            bot.Decide(w.A);   // level-up pick
            Assert.AreEqual(RunPhase.Intermission, w.A.Phase); Assert.AreEqual(1, w.A.Run.Picks.Count);
            bot.Decide(w.A);   // shop + continue
            Assert.AreEqual(RunPhase.Playing, w.A.Phase); Assert.AreEqual(2, w.A.Run.Wave);
            Assert.LessOrEqual(w.A.Run.Owned.Count, 2); Assert.GreaterOrEqual(w.A.Run.Owned.Count, 1);
        }
    }
}
