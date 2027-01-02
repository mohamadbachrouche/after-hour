using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Items
{
    /// <summary>One level-up card: upgrade id, rarity tier 0..4 and its value.</summary>
    public struct LevelOffer { public string Id; public int Tier; public float Value; }

    /// <summary>
    /// Level-up cards (port of rollTier / rollLevelOffers / rerollLevel / pickLevel): 4 distinct upgrades,
    /// tier weighted by wave phase and luck, reroll cost 2+2n per screen.
    /// </summary>
    public sealed class LevelUpService
    {
        readonly GameConfig _cfg; readonly SimRandom _rng;
        public readonly List<LevelOffer> Offers = new List<LevelOffer>();
        public int Rerolls { get; private set; }
        /// <summary>Test mode: every tier equally likely, rerolls free.</summary>
        public bool TestMode;

        public LevelUpService(GameConfig cfg, SimRandom rng) { _cfg = cfg; _rng = rng; }

        /// <summary>A new level-up screen: fresh offers, reroll counter reset.</summary>
        public void Open(RunState run) { Rerolls = 0; Roll(run); }

        public int RollTier(RunState run)
        {
            var w = (float[])_cfg.Economy.RarityWeightsForWave(run.Wave, _cfg.Waves.bossEvery).Clone();
            if (TestMode) return _rng.Range(0, w.Length);
            float luck = Mathf.Max(0.1f, 1f + run.Stats.luck);
            for (int i = 1; i < w.Length; i++) w[i] *= luck;
            int t = _rng.Weighted(w);
            return t < 0 ? 0 : t;
        }

        public void Roll(RunState run)
        {
            Offers.Clear();
            var ups = _cfg.Economy.upgrades;
            int n = Mathf.Min(_cfg.Economy.levelOffers, ups.Length);
            var pool = new List<UpgradeDef>(ups);
            while (Offers.Count < n)
            {
                int tier = RollTier(run);
                int i = _rng.Range(0, pool.Count);
                var up = pool[i]; pool.RemoveAt(i);
                Offers.Add(new LevelOffer { Id = up.id, Tier = tier, Value = EconomyConfig.UpgradeValue(up, tier) });
            }
        }

        public int RerollCost => TestMode ? 0 : _cfg.Economy.levelRerollBase + _cfg.Economy.levelRerollStep * Rerolls;

        public bool Reroll(RunState run)
        {
            int cost = RerollCost;
            if (!run.TrySpend(cost)) return false;
            Rerolls++; Roll(run);
            return true;
        }

        /// <summary>Writes the open cards into the save.</summary>
        public void Store(RunState run)
        {
            run.SavedLevelCards.Clear();
            foreach (var o in Offers) run.SavedLevelCards.Add(new SavedOffer { Id = o.Id, Tier = o.Tier });
            run.SavedLevelRerolls = Rerolls;
        }

        /// <summary>Puts the saved cards back. False (nothing changed) if the save has none, an unknown upgrade or a bad tier.</summary>
        public bool Restore(RunState run)
        {
            if (run.SavedLevelCards.Count == 0) return false;
            foreach (var s in run.SavedLevelCards)
                if (_cfg.Economy.Upgrade(s.Id) == null || s.Tier < 0 || s.Tier > 4) return false;
            Offers.Clear();
            foreach (var s in run.SavedLevelCards)
                Offers.Add(new LevelOffer { Id = s.Id, Tier = s.Tier, Value = EconomyConfig.UpgradeValue(_cfg.Economy.Upgrade(s.Id), s.Tier) });
            Rerolls = Mathf.Max(0, run.SavedLevelRerolls);
            return true;
        }

        /// <summary>Applies the pick: adds it to the run, consumes one pending level, recomputes stats.</summary>
        public bool Pick(RunState run, int index)
        {
            if (index < 0 || index >= Offers.Count) return false;
            var o = Offers[index];
            run.Picks.Add(new UpgradePick(o.Id, o.Tier));
            run.PendingLevels = Mathf.Max(0, run.PendingLevels - 1);
            run.Recalc();
            return true;
        }
    }
}
