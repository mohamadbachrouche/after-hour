using System.Collections.Generic;
using AfterHour.Core;

namespace AfterHour.Items
{
    /// <summary>
    /// Exposes the run flow's shop / level-up / chest offers to the UI through the read-only
    /// Core interface <see cref="IShopView"/>, so the UI never depends on Items classes.
    /// Lists are refreshed on read (cheap: at most 4 entries).
    /// </summary>
    public sealed class ShopViewAdapter : IShopView
    {
        readonly RunFlow _flow;
        readonly List<ShopSlotView> _shop = new List<ShopSlotView>();
        readonly List<LevelCardView> _level = new List<LevelCardView>();
        readonly List<ChestCardView> _chest = new List<ChestCardView>();

        public ShopViewAdapter(RunFlow flow) { _flow = flow; }

        public IReadOnlyList<ShopSlotView> ShopOffers
        {
            get
            {
                _shop.Clear();
                if (_flow.ShopOffers != null)
                    foreach (var o in _flow.ShopOffers) _shop.Add(new ShopSlotView { ItemId = o.ItemId, Price = o.Price, Sold = o.Sold });
                return _shop;
            }
        }
        public int ShopRerollCost => _flow.ShopRerollCost;
        public IReadOnlyList<LevelCardView> LevelOffers
        {
            get
            {
                _level.Clear();
                if (_flow.LevelOffers != null)
                    foreach (var o in _flow.LevelOffers) _level.Add(new LevelCardView { UpgradeId = o.Id, Tier = o.Tier });
                return _level;
            }
        }
        public int LevelRerollCost => _flow.LevelRerollCost;
        public IReadOnlyList<ChestCardView> ChestOffers
        {
            get
            {
                _chest.Clear();
                if (_flow.ChestOffers != null)
                    foreach (var o in _flow.ChestOffers) _chest.Add(new ChestCardView { AbilityId = o.AbilityId, IsSpaceSlot = o.Slot == "space" });
                return _chest;
            }
        }
        public int LastWaveHealed => _flow.LastHealed;
    }
}
