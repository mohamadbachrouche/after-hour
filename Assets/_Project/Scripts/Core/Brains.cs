using UnityEngine;

namespace AfterHour.Core
{
    // =====================================================================================
    // Body + brain contract (SPEC §5): a brain only *decides* and returns a command struct;
    // the body *executes* it with the game rules. Swapping a brain (human, scripted, bot, ML)
    // never changes the rules. Only HumanInputBrain reads the keyboard/mouse.
    // =====================================================================================

    /// <summary>Partner orders the player can give (F/G/H).</summary>
    public enum PartnerOrder { None = 0, Follow = 1, Hold = 2, Focus = 3 }

    /// <summary>What the player wants to do this tick.</summary>
    public struct PlayerCommand
    {
        public Vector2 Move;          // -1..1 per axis (screen-down = +y, like the original)
        public Vector2 AimPoint;      // aim target in arena pixels
        public bool Fire;             // hold to attack with the current weapon
        public bool AltFire;          // right click: Kick-Drum wave shot
        public bool SwapWeapon;       // pressed this tick
        public bool Space;            // movement ability pressed this tick
        public bool Q;                // attack ability pressed this tick
        public PartnerOrder Order;    // partner order pressed this tick
    }

    public interface IPlayerBrain
    {
        PlayerCommand Decide(HeroBody body, float dt);
    }

    /// <summary>What a vampire wants to do this tick.</summary>
    public struct VampireCommand
    {
        public Vector2 MoveDir;       // unnormalised desired direction (body normalises)
        public float SpeedMul;        // extra multiplier (1 = normal)
        public bool Throw;            // throw a bottle at ThrowTarget (thrower only)
        public Vector2 ThrowTarget;
    }

    public interface IVampireBrain
    {
        VampireCommand Decide(HostileBody body, float dt);
    }

    public enum BossAttack { None, Discs, Scratch, Bass, Crowd }

    /// <summary>What the boss wants to do this tick.</summary>
    public struct BossCommand
    {
        public Vector2 MoveDir;
        public float Speed;
        public BossAttack Attack;     // start this attack now (body enforces cooldowns/busy)
        public Vector2 AttackTarget;
    }

    public interface IBossBrain
    {
        BossCommand Decide(HostileBody boss, float dt);
    }

    /// <summary>What the AI partner wants to do this tick.</summary>
    public struct PartnerCommand
    {
        public Vector2 Move;          // -1..1
        public Vector2 AimPoint;
        public bool Fire;
    }

    public interface IPartnerBrain
    {
        PartnerCommand Decide(HeroBody partner, float dt);
    }

    /// <summary>
    /// A brain that remembers simulation times. SimTime restarts at 0 with every run while hero brains live on, so the
    /// body calls this at a new run; without it a stored "not before" time blocks the brain for most of the next run.
    /// </summary>
    public interface IRunResettable
    {
        void ResetForRun();
    }

    /// <summary>
    /// Makes the menu decisions of a run (level-up card, shop purchases, chest, continue).
    /// The human uses the UI; bots (tests, autoplay, ML player) implement this.
    /// </summary>
    public interface IRunDecider
    {
        /// <summary>Called every frame while the run is in a non-playing phase.</summary>
        void Decide(Arena arena);
    }
}
