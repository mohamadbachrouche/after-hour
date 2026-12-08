using System.Collections.Generic;

namespace AfterHour.Core
{
    /// <summary>One shop slot: an item for sale (or already sold).</summary>
    public struct ShopSlotView { public string ItemId; public int Price; public bool Sold; }

    /// <summary>One level-up card: upgrade id (EconomyConfig.upgrades) at a rarity tier 0..4.</summary>
    public struct LevelCardView { public string UpgradeId; public int Tier; }

    /// <summary>One chest card: an ability id (AbilitiesConfig.qIds or spaceIds) for the Q or Space slot.</summary>
    public struct ChestCardView { public string AbilityId; public bool IsSpaceSlot; }

    /// <summary>
    /// Read-only view of the run flow's current offers, so the UI can draw shop / level-up / chest cards
    /// without referencing the Items worker's concrete RunFlow. The run flow registers itself with
    /// <c>arena.Register&lt;IShopView&gt;(this)</c> (implemented by AfterHour.Items.ShopViewAdapter).
    /// Missing view = UI shows "—". Player decisions still go through IRunFlow (Buy, PickLevelUp, ...).
    /// </summary>
    public interface IShopView
    {
        /// <summary>Current shop slots (index = slot passed to IRunFlow.Buy).</summary>
        IReadOnlyList<ShopSlotView> ShopOffers { get; }
        /// <summary>Price of the next shop reroll.</summary>
        int ShopRerollCost { get; }
        /// <summary>Current level-up cards (index = IRunFlow.PickLevelUp).</summary>
        IReadOnlyList<LevelCardView> LevelOffers { get; }
        int LevelRerollCost { get; }
        /// <summary>Chest cards (index = IRunFlow.PickChest; -1 keeps the current abilities).</summary>
        IReadOnlyList<ChestCardView> ChestOffers { get; }
        /// <summary>HP healed by regeneration at the end of the last wave (intermission text), 0 if unknown.</summary>
        int LastWaveHealed { get; }
    }
}
