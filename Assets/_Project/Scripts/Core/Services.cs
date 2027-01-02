using UnityEngine;

namespace AfterHour.Core
{
    // =====================================================================================
    // Arena-scoped service contracts. Each is registered once per arena (Arena.Register) and looked
    // up with Arena.Get<T>(). Implementations live in the feature namespaces; this file is the
    // shared interface layer used by every feature: change it with care.
    // =====================================================================================

    /// <summary>Hit kinds of the original (`source` strings) – decide crit/lifesteal/element rules.</summary>
    public static class HitKind
    {
        public const string Pistol = "pistol", Katana = "katana", Disco = "disco", Laser = "laser", Blast = "blast",
            Ult = "ult", Sub = "sub", Surf = "surf", Bats = "bats", Dash = "dash", Chain = "chain", Burn = "burn",
            Shard = "shard", Partner = "partner", Toxic = "toxic";
        /// <summary>ELEMENT_SOURCES of the original: element damage bonus, no lifesteal.</summary>
        public static bool IsElement(string k) => k == Burn || k == Toxic || k == "shock" || k == "holy" || k == "fire";
    }

    /// <summary>Damage rules between heroes and hostiles (damageEnemy / damageBoss / hurtPlayer / blast).</summary>
    public interface ICombat
    {
        /// <summary>Player-side attack on a hostile; applies stats, crit, lifesteal, knockback, burn, kill.</summary>
        float DamageHostile(HostileBody target, float baseDamage, string kind, float? knockAngle = null);
        /// <summary>Partner attack (no player item effects, no lifesteal).</summary>
        float DamageHostileByPartner(HostileBody target, float damage, float knockAngle);
        /// <summary>Kills a hostile (reward=false for clean-ups at wave end).</summary>
        void Kill(HostileBody target, bool reward);
        /// <summary>Expanding red pressure wave (ult, echo, drop the bass, bass dash, surf...).</summary>
        void Blast(Vector2 center, float radius, float damage, float duration, bool big, string kind);
        /// <summary>Enemy attack on the player (dodge, block, armour, second life, unbreakable).</summary>
        bool HurtPlayer(float damage, bool knockback = false, Vector2 from = default);
        /// <summary>Enemy damage after endless scaling (enemyDmg in the original).</summary>
        float EnemyDamage(float baseDamage);
    }

    /// <summary>Creates vampires (wave director, boss crowd call, splitter trait).</summary>
    public interface IVampireFactory
    {
        HostileBody SpawnVampire(string typeId, Vector2 pos, VampireSpawnOptions opts);
        int AliveCount { get; }
    }

    /// <summary>Optional upgrades a spawned vampire gets (wave bands, elites, traits).</summary>
    public struct VampireSpawnOptions
    {
        public float HpMul, DmgMul, SpeedMul, RewardMul, Scale;
        public bool Elite;
        public string Trait;          // "" = none
        public static VampireSpawnOptions Default => new VampireSpawnOptions { HpMul = 1, DmgMul = 1, SpeedMul = 1, RewardMul = 1, Scale = 1, Trait = "" };
    }

    /// <summary>Creates pickups and ground hazards.</summary>
    public interface IPickupFactory
    {
        void DropMark(Vector2 pos);
        int LyingMarks { get; }
        /// <summary>End of wave: collect all (Flaschensammler) or lose a fraction, returns count changed.</summary>
        int EndOfWaveMarks(bool autoCollect, bool keepAll, float lossFraction);
        void SpawnToxic(Vector2 pos);
        void ClearHazards();
    }

    /// <summary>Wave state for HUD, brains and ML observations.</summary>
    public interface IWaveInfo
    {
        int Wave { get; }
        bool IsBossWave { get; }
        bool Endless { get; }
        /// <summary>Seconds left on the wave timer (0 once the timer ran out or on boss waves).</summary>
        float TimeLeft { get; }
        float Duration { get; }
        int MaxAlive { get; }
        /// <summary>Localization keys of the modifiers of a wave (for the intermission screen).</summary>
        System.Collections.Generic.IReadOnlyList<string> ModifierKeys(int wave);
        /// <summary>Wave event ids active in the current wave (blackout, rush, tankwave, glowparty).</summary>
        System.Collections.Generic.IReadOnlyList<string> ActiveEvents { get; }
        bool Blackout { get; }
        /// <summary>Starts wave n (called by the run flow).</summary>
        void StartWave(int wave);
    }

    /// <summary>The run's phase controller (start, waves, intermission, shop, level-up, chest, end).</summary>
    public interface IRunFlow
    {
        void StartNewRun();
        void ContinueToNextWave();
        void OpenShop();
        void CloseShop();
        bool Buy(int slot);
        bool RerollShop();
        void PickLevelUp(int index);
        bool RerollLevelUp();
        void PickChest(int index);       // -1 = keep
        void TogglePause();
        void ContinueEndless();
        void GameOver();
        void WaveCleared();              // called by the wave director / boss when a wave is over
        void BossDefeatedFinal();        // wave 40 boss turned to stone -> win
    }

    /// <summary>Player-side state other systems need (HUD, combat, partner, ML).</summary>
    public interface IPlayerInfo
    {
        HeroBody Body { get; }
        bool UsingKatana { get; }
        float UltPoints { get; }
        float SpaceCooldown01 { get; }   // 0 = ready
        float QCooldown01 { get; }
        /// <summary>Real seconds until the Space / Q ability is ready again, with all item effects (0 = ready; the ult has no cooldown).</summary>
        float SpaceCooldownLeft { get; }
        float QCooldownLeft { get; }
        Vector2 AimPoint { get; }
        /// <summary>König der Tanzfläche: red ring active (+30 % damage).</summary>
        bool KingRed { get; }
        /// <summary>Global vampire speed factor from player items (Strobo-Blendung: 0.5 while active).</summary>
        float EnemySpeedMul { get; }
        /// <summary>Last partner order given (F/G/H) and the player's current target for "focus".</summary>
        PartnerOrder PartnerOrder { get; }
        HostileBody FocusTarget { get; }
        void AddUlt(float points);
        /// <summary>Called by combat after a rewarded kill (Blutmond speed buff etc.).</summary>
        void OnKill(HostileBody victim);
        void ResetForWave();
        /// <summary>Swaps pistols / katana; silent = no cooldown and no sound (loading a saved run).</summary>
        void SwitchWeapon(bool silent);
        /// <summary>Chest pick: the new ability in that slot is ready immediately ("q" or "space").</summary>
        void ResetAbilityCooldown(string slot);
    }
}

namespace AfterHour.Core
{
    /// <summary>Creates/resets the heroes (player, partner) for a new run or a loaded run.</summary>
    public interface IHeroSpawner
    {
        void ResetHeroes(bool fullHeal);
    }

    /// <summary>
    /// Marks a static method <c>void Install(Arena arena)</c> that registers a feature's services and
    /// systems in an arena. <see cref="ArenaBootstrap"/> finds them by reflection, so features stay
    /// decoupled (each folder installs itself) and training arenas get exactly the same setup.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Method)]
    public sealed class ArenaInstallerAttribute : System.Attribute
    {
        public readonly int Order;
        public ArenaInstallerAttribute(int order = 0) { Order = order; }
    }
}
