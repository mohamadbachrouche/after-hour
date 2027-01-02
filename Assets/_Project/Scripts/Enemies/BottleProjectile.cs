using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Enemies
{
    /// <summary>
    /// Bottle thrown by the thrower vampire (throwBottle of the web game): flies on an arc to a lead
    /// target, then shatters and hurts the player if the player is still within the hit radius.
    /// Why an entity: the telegraph marker and the arc are visuals that listen to events / read
    /// <see cref="VisualHeight"/>, while the hit test stays in the simulation.
    /// </summary>
    public sealed class BottleProjectile : SimEntity
    {
        public override EntityKind Kind => EntityKind.Projectile;
        public override Team Team => Team.Vampires;
        public override string VisualKey => "bottle";
        public override Color VisualColor => new Color(0.85f, 0.94f, 0.88f);

        Vector2 _start, _target;
        float _t, _flight, _damage;
        VampireBody _thrower;

        /// <summary>Where the bottle lands; the game shows this spot with a marker, so a test player may know it too.</summary>
        public Vector2 Target => _target;
        /// <summary>Seconds until it lands.</summary>
        public float TimeLeft => Mathf.Max(0f, _flight - _t);

        /// <summary>Marks the landing point for the player and starts the flight.</summary>
        public void Launch(Vector2 start, Vector2 target, float damage, VampireBody thrower = null)
        {
            _thrower = thrower;
            var c = Arena.Config.Enemies;
            _start = start; _target = target; _damage = damage; _flight = Mathf.Max(0.05f, c.bottleFlight);
            Radius = 3f;
            Arena.Events.RaiseCue(Cue.BottleThrow, start);
            Arena.Events.RaiseAttackFx("bottle_marker", target, new Vector2(_flight, 0f));
        }

        public override void SimTick(float dt)
        {
            if (Removed) return;
            _t += dt;
            float k = Mathf.Clamp01(_t / _flight);
            Position = Vector2.Lerp(_start, _target, k);
            VisualHeight = Mathf.Sin(k * Mathf.PI) * Arena.Config.Enemies.bottleArc * Arena.WorldScale;
            if (k < 1f) return;
            Shatter();
            Remove();
        }

        void Shatter()
        {
            Arena.Events.RaiseCue(Cue.BottleShatter, _target);
            if (Arena.Phase != RunPhase.Playing) return;
            var hero = Arena.Get<IPlayerInfo>()?.Body;
            if (hero == null || !hero.IsAlive) return;
            var d = hero.Position - _target;
            if (new Vector2(d.x, d.y * 1.5f).magnitude < Arena.Config.Enemies.bottleHitRadius)
            {
                var combat = Arena.Get<ICombat>();
                if (combat == null) return;
                float dmg = combat.EnemyDamage(_damage);
                if (combat.HurtPlayer(dmg, false, _target) && _thrower != null) _thrower.HeroDamage += dmg;   // also after its death
            }
        }
    }
}
