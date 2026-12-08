using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Boss
{
    /// <summary>
    /// A boomerang record thrown by the boss: flies out for a set time, then steers back to the boss
    /// and vanishes near him (or after the max life). Hurts the player once on touch.
    /// Ported from bossDiscs / updateDiscs.
    /// </summary>
    public sealed class DiscProjectile : SimEntity
    {
        const float CatchRadius = 14f;   // TODO(config): distance to the boss at which a returning disc disappears
        BossBody _owner;
        Vector2 _homeFallback;
        float _out, _age, _damage;
        bool _back, _hit;
        public override EntityKind Kind => EntityKind.Projectile;
        public override Team Team => Team.Vampires;
        public override string VisualKey => "boss_disc";
        /// <summary>Visual spin in degrees (900 deg/s in the original).</summary>
        public float SpinDegrees => _age * 900f;
        public bool Returning => _back;

        public void Setup(BossBody owner, Vector2 velocity, float outTime, float damage)
        {
            _owner = owner; Velocity = velocity; _out = outTime; _damage = damage; Radius = Arena.Config.Boss.discHitRadius;
            _homeFallback = Arena.Config.Boss.home - new Vector2(0, 24);
        }

        public override void SimTick(float dt)
        {
            var c = Arena.Config.Boss;
            _age += dt;
            if (!_back && _age > _out) _back = true;
            if (_back)
            {
                var target = _owner != null && !_owner.Removed && _owner.IsAlive ? _owner.Position : _homeFallback;
                float a = SimMath.Angle(Position, target);
                float k = Mathf.Min(1f, dt * c.discSteer);
                Velocity += (SimMath.FromAngle(a, c.discReturnSpeed) - Velocity) * k;
                if (Vector2.Distance(Position, target) < CatchRadius || _age > c.discMaxLife) { Remove(); return; }
            }
            Position += Velocity * dt;
            if (_hit) return;
            var p = Arena.Roster.Player as HeroBody;
            if (p == null || !p.IsAlive) return;
            if (Vector2.Distance(p.Position + new Vector2(0, 4), Position) < c.discHitRadius)
                if (Arena.Get<ICombat>()?.HurtPlayer(_damage, false, Position) == true) _hit = true;
        }
    }
}
