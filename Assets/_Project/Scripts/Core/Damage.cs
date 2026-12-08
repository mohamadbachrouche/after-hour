using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>Who dealt a hit – used for kill credit, XP and partner statistics.</summary>
    public enum DamageSource { Unknown, PlayerGun, PlayerKatana, PlayerAbility, Partner, Enemy, EnemyProjectile, Boss, Environment }

    /// <summary>
    /// One hit of damage travelling through the simulation.
    /// Why a struct: hits are created very often; no garbage, easy to unit test.
    /// </summary>
    public struct DamageInfo
    {
        public float Amount;
        public bool IsCrit;
        public DamageSource Source;
        public Vector2 Direction;     // push direction (normalised or zero)
        public float Knockback;       // px impulse
        public SimEntity Attacker;    // may be null

        public static DamageInfo Simple(float amount, DamageSource src, SimEntity attacker = null)
            => new DamageInfo { Amount = amount, Source = src, Attacker = attacker };
    }

    /// <summary>Anything that can be hit: player, partner, vampires, boss.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        /// <returns>damage actually applied after armour/shields</returns>
        float TakeDamage(in DamageInfo hit);
    }

    /// <summary>
    /// Pure damage formulas (crit roll, armour, shield). Kept static and side-effect free
    /// so they can be EditMode-tested and reused by the ML environment.
    /// </summary>
    public static class DamageMath
    {
        /// <summary>Armour is a fraction 0..maxReduction of damage removed.</summary>
        public static float ApplyArmour(float amount, float armourFraction, float maxReduction = 0.8f)
            => amount * (1f - Mathf.Clamp(armourFraction, 0f, maxReduction));

        public static float RollCrit(SimRandom rng, float baseDamage, float critChance, float critMultiplier, out bool crit)
        {
            crit = rng.Chance(critChance);
            return crit ? baseDamage * critMultiplier : baseDamage;
        }
    }
}
