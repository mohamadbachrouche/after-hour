using System.Collections.Generic;

namespace AfterHour.UI
{
    /// <summary>One shop slot: an item for sale (or already sold).</summary>
    public struct ShopOffer { public string ItemId; public int Price; public bool Sold; }

    /// <summary>One level-up card: upgrade id (EconomyConfig.upgrades) at a rarity tier 0..4.</summary>
    public struct UpgradeOffer { public string UpgradeId; public int Tier; }

    /// <summary>One chest card: an ability id (AbilitiesConfig.qIds or spaceIds) for the Q or Space slot.</summary>
    public struct ChestOffer { public string AbilityId; public bool IsSpaceSlot; }

    /// <summary>
    /// Read-only view of the run flow's current offers, so the UI can draw shop / level-up / chest cards
    /// without referencing the Items worker's concrete RunFlow. The run flow registers itself with
    /// <c>arena.Register&lt;IShopView&gt;(this)</c> (see docs/CORE_REQUESTS.md; may move to Core/Services.cs).
    /// Missing view = UI shows "—". Player decisions still go through IRunFlow (Buy, PickLevelUp, ...).
    /// </summary>
    public interface IShopView
    {
        /// <summary>Current shop slots (index = slot passed to IRunFlow.Buy).</summary>
        IReadOnlyList<ShopOffer> ShopOffers { get; }
        /// <summary>Price of the next shop reroll.</summary>
        int ShopRerollCost { get; }
        /// <summary>Current level-up cards (index = IRunFlow.PickLevelUp).</summary>
        IReadOnlyList<UpgradeOffer> LevelOffers { get; }
        int LevelRerollCost { get; }
        /// <summary>Chest cards (index = IRunFlow.PickChest; -1 keeps the current abilities).</summary>
        IReadOnlyList<ChestOffer> ChestOffers { get; }
        /// <summary>HP healed by regeneration at the end of the last wave (intermission text), 0 if unknown.</summary>
        int LastWaveHealed { get; }
    }
}
