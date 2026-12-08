using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Items
{
    /// <summary>
    /// Menu decisions for bots (tests, autoplay, ML player): level-up cards by a simple stat preference,
    /// buy the most expensive affordable shop items (max 2 per visit), take a new Q ability unless it is
    /// the ult, open the chest without walking, then continue. Call <see cref="Decide"/> every frame.
    /// </summary>
    public sealed class BotRunDecider : IRunDecider
    {
        /// <summary>Continue into endless mode after the win screen (otherwise the bot stops).</summary>
        public bool ContinueEndlessAfterWin;
        public int MaxPurchasesPerVisit = 2;

        static readonly Dictionary<string, float> Preference = new Dictionary<string, float>
        {
            { "rangedDmg", 4f }, { "dmgPct", 3f }, { "atkSpeed", 2.5f }, { "maxHp", 2f }, { "crit", 1.5f }, { "armor", 1.5f },
        };

        public void Decide(Arena arena)
        {
            var rf = arena.Get<RunFlow>();
            if (rf == null) return;
            switch (arena.Phase)
            {
                case RunPhase.LevelUp: PickLevel(arena, rf); break;
                case RunPhase.Chest: PickChest(rf); break;
                case RunPhase.Intermission:
                    if (rf.HasChest) { rf.OpenChestNow(); break; }
                    Shop(arena, rf);
                    rf.ContinueToNextWave();
                    break;
                case RunPhase.Win:
                    if (ContinueEndlessAfterWin) rf.ContinueEndless();
                    break;
            }
        }

        void PickLevel(Arena arena, RunFlow rf)
        {
            var offers = rf.LevelOffers;
            int best = 0; float bestScore = float.MinValue;
            for (int i = 0; i < offers.Count; i++)
            {
                var up = arena.Config.Economy.Upgrade(offers[i].Id);
                float pref = up != null && Preference.TryGetValue(up.stat, out var p) ? p : 0.5f;
                float score = pref * (offers[i].Tier + 1);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            rf.PickLevelUp(best);
        }

        void PickChest(RunFlow rf)
        {
            var o = rf.ChestOffers;
            int pick = -1;
            for (int i = 0; i < o.Count; i++)
                if (o[i].Slot == "q" && o[i].AbilityId != "ult") { pick = i; break; }
            rf.PickChest(pick);
        }

        void Shop(Arena arena, RunFlow rf)
        {
            rf.OpenShop();
            for (int n = 0; n < MaxPurchasesPerVisit; n++)
            {
                int slot = -1, price = -1;
                var offers = rf.ShopOffers;
                for (int i = 0; i < offers.Count; i++)
                    if (!offers[i].Sold && offers[i].Price <= arena.Run.Marks && offers[i].Price > price) { slot = i; price = offers[i].Price; }
                if (slot < 0 || !rf.Buy(slot)) break;
            }
            rf.CloseShop();
        }
    }
}
