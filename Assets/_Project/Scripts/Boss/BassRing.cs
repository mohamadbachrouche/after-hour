using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Boss
{
    /// <summary>
    /// Expanding blue bass-drop ring (an ellipse, y squashed to 0.65). Hurts the player once when the
    /// ring edge passes the player's feet, unless a pillar covers the line (behindPillar).
    /// Ported from bossBass / updateBassRings.
    /// </summary>
    public sealed class BassRing : SimEntity
    {
        float _age, _damage;
        bool _hit;
        public override EntityKind Kind => EntityKind.Hazard;
        public override Team Team => Team.Vampires;
        public override string VisualKey => "boss_bass_ring";
        /// <summary>0..1 progress of the ring (for fading the visual).</summary>
        public float Progress => Mathf.Clamp01(_age / Arena.Config.Boss.bassRingTime);
        /// <summary>Current ring radius in px (x axis).</summary>
        public float CurrentRadius => Arena.Config.Boss.bassRingRadius * Progress;

        public void Setup(float damage) { _damage = damage; Radius = 0f; }

        public override void SimTick(float dt)
        {
            var c = Arena.Config.Boss;
            _age += dt;
            float rad = CurrentRadius;
            Radius = rad;
            if (!_hit)
            {
                var p = Arena.Roster.Player as HeroBody;
                if (p != null && p.IsAlive)
                {
                    var feet = p.Position + new Vector2(0, 14);
                    float dd = SimMath.EllipseDist(feet, Position, Arena.Config.Tuning.blastEllipseY);
                    if (Mathf.Abs(dd - rad) < c.bassRingWidth && !BossMath.BehindPillar(Arena.Config.Arena.pillars, Position.x, Position.y, feet.x, feet.y))
                        if (Arena.Get<ICombat>()?.HurtPlayer(_damage, false, Position) == true) _hit = true;
                }
            }
            if (_age >= c.bassRingTime) Remove();
        }
    }
}
