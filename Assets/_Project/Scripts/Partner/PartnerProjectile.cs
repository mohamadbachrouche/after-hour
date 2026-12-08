using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Partner
{
    /// <summary>
    /// The partner's pistol bullet. Flies straight, stops at projectile-blocking geometry or after its
    /// range, and hits the first targetable vampire/boss through ICombat.DamageHostileByPartner (no pierce).
    /// A separate class from the player's bullet because the partner ignores player items and stats.
    /// </summary>
    public sealed class PartnerProjectile : SimEntity
    {
        public override EntityKind Kind => EntityKind.Projectile;
        public override Team Team => Team.Heroes;
        public override string VisualKey => "bullet.partner";
        public override Color VisualColor => new Color(0.35f, 0.9f, 1f);
        public override float VisualScale => 0.8f;

        float _damage, _angle, _left;

        public void Setup(float angle, float speed, float damage, float range)
        {
            _angle = angle; _damage = damage; _left = range;
            Radius = 4f;
            Facing = SimMath.FromAngle(angle);
            Velocity = Facing * speed;
        }

        public override void SimTick(float dt)
        {
            var step = Velocity * dt;
            Position += step;
            _left -= step.magnitude;
            if (_left <= 0f || Arena.Geometry.BlocksProjectile(Position, 0f)) { Remove(); return; }
            if (TryHit(EntityKind.Vampire) || TryHit(EntityKind.Boss)) Remove();
        }

        bool TryHit(EntityKind kind)
        {
            var list = Arena.Roster.Of(kind);
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is HostileBody h) || h.Removed || !h.Targetable) continue;
                float r = h.Radius + Radius;
                if ((h.Position - Position).sqrMagnitude > r * r) continue;
                Arena.Get<ICombat>()?.DamageHostileByPartner(h, _damage, _angle);
                return true;
            }
            return false;
        }
    }
}
