using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// Base of the heroes (player and AI partner): health, invulnerability and the "hidden" state
    /// (Darkroom/mist) that makes enemies chase a decoy point instead.
    /// Why a shared base: enemies, the boss and hazards hurt "a hero" without knowing which one.
    /// </summary>
    public abstract class HeroBody : SimEntity, IDamageable
    {
        public override Team Team => Team.Heroes;
        public float Hp;
        public float MaxHp;
        /// <summary>No damage at all (dash, ult, bats, surf...).</summary>
        public virtual bool Invulnerable => false;
        /// <summary>Enemies lose track of this hero and go to <see cref="DecoyPosition"/>.</summary>
        public virtual bool Hidden => false;
        public virtual Vector2 DecoyPosition => Position;
        /// <summary>Not collidable / not hittable by contact (crowdsurf in the air, respawning partner).</summary>
        public virtual bool Untouchable => false;
        public bool IsAlive => Hp > 0f && !Removed;

        /// <summary>Where enemies should walk to for this hero.</summary>
        public Vector2 ChasePoint => Hidden ? DecoyPosition : Position;

        public abstract float TakeDamage(in DamageInfo hit);
        /// <summary>Hero is hit by an enemy attack. Returns true if damage was applied (for knockback).</summary>
        /// <param name="from">attacker position (knockback direction)</param>
        public abstract bool Hurt(float damage, Vector2 from, bool knockback);
        public abstract void Heal(float amount);
    }

    /// <summary>
    /// Base of everything hostile (vampires and boss): HP, status effects from abilities/items
    /// (hypnosis, fog slow, burn, knockback) and targetability.
    /// </summary>
    public abstract class HostileBody : SimEntity, IDamageable, ITargetable
    {
        public override Team Team => Team.Vampires;
        public float Hp, MaxHp;
        public bool Dying;
        /// <summary>Fading in at an exit: cannot hurt or be hurt.</summary>
        public bool Spawning;
        public string LastHitKind;
        // ---- status effects (absolute sim times)
        public float HypnoUntil, FogUntil, KnockUntil, BurnUntil, NextBurn;
        public Vector2 KnockVel;

        public bool IsAlive => !Dying && !Removed && Hp > 0f;
        public virtual bool Targetable => IsAlive && !Spawning;
        public virtual bool IsBoss => false;
        /// <summary>Tank-like bodies are immune to knockback.</summary>
        public virtual bool KnockImmune => false;
        /// <summary>Contact damage against heroes (already scaled).</summary>
        public virtual float ContactDamage => 0f;
        /// <summary>Base reward values (before multipliers).</summary>
        public virtual int RewardXp => 0;
        public virtual int RewardMarks => 0;
        public virtual float RewardUlt => 0;

        public bool Hypnotised(float now) => HypnoUntil > now;

        const float BurnInterval = 1f, BurnSlack = 0.01f;   // slack: adding whole seconds to a float time is not exact
        /// <summary>At least one burn tick is still to come (the last one falls on <see cref="BurnUntil"/> itself).</summary>
        public bool Burning => BurnUntil > 0f && NextBurn <= BurnUntil + BurnSlack;

        /// <summary>Sets the body on fire or makes the fire last longer. A new hit never delays the next tick, so the burn also works under sustained fire.</summary>
        public void Ignite(float now, float duration)
        {
            if (!Burning) NextBurn = now + BurnInterval;
            BurnUntil = now + duration;
        }

        /// <summary>True once per second while burning: the body takes one burn tick now.</summary>
        protected bool TakeBurnTick(float now)
        {
            if (!Burning || now < NextBurn) return false;
            NextBurn += BurnInterval;
            return true;
        }

        /// <summary>
        /// Applies final damage (after the attacker's multipliers). The body may reduce it (armour,
        /// shield). Returns the damage actually applied. Death handling is done by <see cref="ICombat"/>.
        /// </summary>
        public virtual float TakeDamage(in DamageInfo hit)
        {
            if (!IsAlive) return 0f;
            Hp -= hit.Amount;
            return hit.Amount;
        }

        /// <summary>Called by combat when HP reached 0 (before removal). Bodies play death logic here.</summary>
        public virtual void OnKilled(bool rewarded) { Dying = true; }
    }
}
