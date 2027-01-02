using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>One offer inside a save: a shop slot (Id, Sold), a level-up card (Id, Tier) or a chest card (Id, Slot).</summary>
    [System.Serializable]
    public struct SavedOffer { public string Id; public int Tier; public bool Sold; public string Slot; }

    /// <summary>
    /// Everything that belongs to the current run (not to a body): wave, currency (Pfandmarken),
    /// XP/level, level-up picks, owned items, ability slots, ult points, once-per-run flags and the
    /// derived <see cref="PlayerStats"/>. One instance per arena; serialisable for save/continue.
    /// Why separate from PlayerBody: the shop, level-up, HUD, partner and ML all read it, and it
    /// survives between waves while bodies are only the simulation.
    /// </summary>
    [System.Serializable]
    public sealed class RunState
    {
        public int Wave;
        public bool Endless;
        public int Marks;
        public int Level, Xp, PendingLevels;
        public float UltPoints;
        public bool UsedSecondLife;
        public string AbilityQ = "ult", AbilitySpace = "dash";
        public List<UpgradePick> Picks = new List<UpgradePick>();
        public List<string> Owned = new List<string>();
        public int BpmPreset = 140;
        /// <summary>Difficulty "Original Tempo": the run follows the tempo of the playing track instead of <see cref="BpmPreset"/>.</summary>
        public bool OriginalTempo;
        // State of the bodies, only valid inside a save: RunFlow writes it right before saving and reads it on continue.
        // A save without these fields (older version) gives full HP, pistols and an empty floor.
        public float SavedHp;
        public bool SavedKatana;
        public List<Vector2> SavedMarks = new List<Vector2>();
        // State of the intermission, also only valid inside a save.
        /// <summary>Format of the save: 0 = before versions existed, see <see cref="CurrentSaveVersion"/>.</summary>
        public int SaveVersion;
        public const int CurrentSaveVersion = 1;
        /// <summary>The boss chest is still waiting (or its cards were open); the cards, once rolled, are in <see cref="SavedChestCards"/>.</summary>
        public bool SavedChest;
        public List<SavedOffer> SavedChestCards = new List<SavedOffer>();
        public List<SavedOffer> SavedShop = new List<SavedOffer>();
        public int SavedShopRerolls;
        public bool SavedShopFreeUsed;
        /// <summary>Open level-up cards; empty if no level-up screen was open.</summary>
        public List<SavedOffer> SavedLevelCards = new List<SavedOffer>();
        public int SavedLevelRerolls;
        // statistics for the pause / end screens
        public int Kills, EliteKills, BossKills, DamageTaken, MarksEarned, ItemsBought;
        public float DamageDealt;

        /// <summary>Sim time of the next possible lifesteal heal. Kept here because a new run restarts the sim clock.</summary>
        [System.NonSerialized] public float StealReady;
        [System.NonSerialized] public PlayerStats Stats;
        [System.NonSerialized] GameConfig _cfg;
        [System.NonSerialized] ArenaEvents _events;

        public void Bind(GameConfig cfg, ArenaEvents events) { _cfg = cfg; _events = events; Recalc(); }

        public void Recalc() { Stats = StatsCalculator.Compute(_cfg, Picks, Owned); }

        public int XpNeeded => _cfg.Economy.XpNeeded(Level);

        /// <summary>Adds XP; returns the number of level-ups gained.</summary>
        public int GainXp(int amount)
        {
            int ups = 0;
            Xp += amount;
            while (Xp >= _cfg.Economy.XpNeeded(Level))
            {
                Xp -= _cfg.Economy.XpNeeded(Level);
                Level++; PendingLevels++; ups++;
                _events?.RaiseLevelUp(Level);
            }
            return ups;
        }

        public void AddMarks(int delta)
        {
            if (delta == 0) return;
            Marks = Mathf.Max(0, Marks + delta);
            if (delta > 0) MarksEarned += delta;
            _events?.RaiseCurrency(delta, Marks);
        }

        public bool TrySpend(int cost)
        {
            if (Marks < cost) return false;
            AddMarks(-cost);
            return true;
        }

        public bool Owns(string itemId) => Owned.Contains(itemId);
    }
}
