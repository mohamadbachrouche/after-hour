using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Items
{
    public enum PurchaseResult { Ok, Sold, Poor, Invalid }

    /// <summary>One shop slot: item, current price (discount applied) and whether it is bought.</summary>
    public sealed class ShopOffer { public string ItemId; public int Price; public bool Sold; }

    /// <summary>
    /// The bar shop (port of rollOffers / priceOf / buy / reroll): 4 slots, rarity per slot weighted by
    /// the wave phase and luck, no duplicates, owned items never offered, reroll cost 5+2n with one free
    /// reroll per visit for Stammgast. Takes the RunState as parameter so it is unit-testable and
    /// survives RunState replacement on a new run.
    /// </summary>
    public sealed class ShopService
    {
        readonly GameConfig _cfg; readonly SimRandom _rng;
        public readonly List<ShopOffer> Offers = new List<ShopOffer>();
        public int Rerolls { get; private set; }
        public bool FreeUsed { get; private set; }
        /// <summary>Test mode: every rarity equally likely, items and rerolls free.</summary>
        public bool TestMode;

        public ShopService(GameConfig cfg, SimRandom rng) { _cfg = cfg; _rng = rng; }

        /// <summary>A new shop visit (each intermission): fresh offers, reroll counters reset.</summary>
        public void NewVisit(RunState run) { Rerolls = 0; FreeUsed = false; Roll(run); }

        /// <summary>Rarity weights of the current wave, non-common ones scaled by luck (min factor 0.1).</summary>
        public float[] RarityWeights(RunState run)
        {
            var w = (float[])_cfg.Economy.RarityWeightsForWave(run.Wave, _cfg.Waves.bossEvery).Clone();
            if (TestMode) { for (int i = 0; i < w.Length; i++) w[i] = 1f; return w; }
            float luck = Mathf.Max(0.1f, 1f + run.Stats.luck);
            for (int i = 1; i < w.Length; i++) w[i] *= luck;
            return w;
        }

        public int PriceOf(RunState run, ItemDef it)
            => TestMode ? 0 : Mathf.Max(1, SimMath.Round(it.price * (1f - Mathf.Min(_cfg.Tuning.maxDiscount, run.Stats.discount))));

        public int PriceOf(RunState run, string itemId) => PriceOf(run, _cfg.Economy.Item(itemId));

        void Available(RunState run, int rarity, List<string> taken, List<ItemDef> into)
        {
            into.Clear();
            foreach (var it in _cfg.Economy.items)
                if (it.rarity == rarity && !run.Owns(it.id) && !taken.Contains(it.id)) into.Add(it);
        }

        /// <summary>Rolls a fresh set of offers (also used by reroll).</summary>
        public void Roll(RunState run)
        {
            Offers.Clear();
            var weights = RarityWeights(run);
            var taken = new List<string>();
            var cand = new float[weights.Length];
            var pool = new List<ItemDef>();
            for (int slot = 0; slot < _cfg.Economy.shopSlots; slot++)
            {
                bool any = false;
                for (int r = 0; r < weights.Length; r++)
                {
                    Available(run, r, taken, pool);
                    bool ok = weights[r] > 0f && pool.Count > 0;
                    cand[r] = ok ? weights[r] : 0f; any |= ok;
                }
                if (!any) break;
                int rar = _rng.Weighted(cand);
                Available(run, rar, taken, pool);
                var it = pool[_rng.Range(0, pool.Count)];
                taken.Add(it.id);
                Offers.Add(new ShopOffer { ItemId = it.id, Price = PriceOf(run, it) });
            }
        }

        /// <summary>Writes the visit into the save, so that quit + continue neither rolls new offers nor refunds rerolls.</summary>
        public void Store(RunState run)
        {
            run.SavedShop.Clear();
            foreach (var o in Offers) run.SavedShop.Add(new SavedOffer { Id = o.ItemId, Sold = o.Sold });
            run.SavedShopRerolls = Rerolls; run.SavedShopFreeUsed = FreeUsed;
        }

        /// <summary>Puts the saved visit back. False (nothing changed) if the save has no offers or an unknown item.</summary>
        public bool Restore(RunState run)
        {
            if (run.SavedShop.Count == 0) return false;
            foreach (var s in run.SavedShop) if (string.IsNullOrEmpty(s.Id) || _cfg.Economy.Item(s.Id) == null) return false;
            Offers.Clear();
            foreach (var s in run.SavedShop) Offers.Add(new ShopOffer { ItemId = s.Id, Sold = s.Sold });
            Rerolls = Mathf.Max(0, run.SavedShopRerolls); FreeUsed = run.SavedShopFreeUsed;
            RefreshPrices(run);
            return true;
        }

        /// <summary>Prices change when a discount item is bought.</summary>
        public void RefreshPrices(RunState run) { foreach (var o in Offers) o.Price = PriceOf(run, o.ItemId); }

        public int RerollCost(RunState run)
            => TestMode || (run.Stats.freeReroll && !FreeUsed) ? 0 : _cfg.Economy.rerollBase + _cfg.Economy.rerollStep * Rerolls;

        public PurchaseResult Buy(RunState run, int slot)
        {
            if (slot < 0 || slot >= Offers.Count) return PurchaseResult.Invalid;
            var o = Offers[slot];
            if (o.Sold) return PurchaseResult.Sold;
            if (run.Marks < o.Price) return PurchaseResult.Poor;
            run.TrySpend(o.Price);
            run.Owned.Add(o.ItemId);
            run.ItemsBought++;
            run.Recalc();
            o.Sold = true;
            RefreshPrices(run);
            return PurchaseResult.Ok;
        }

        public PurchaseResult Reroll(RunState run)
        {
            int cost = RerollCost(run);
            if (run.Marks < cost) return PurchaseResult.Poor;
            if (cost > 0) run.TrySpend(cost);
            if (!TestMode) { if (cost == 0) FreeUsed = true; else Rerolls++; }   // test mode never spends the Stammgast reroll
            Roll(run);
            return PurchaseResult.Ok;
        }
    }
}
