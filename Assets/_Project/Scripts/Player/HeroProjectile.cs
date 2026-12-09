using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// A projectile of the player: pistol bullet, disco-ball bullet or the katana wave shot.
    /// Hits every hostile once (pierce, ricochet, range, wall rules ported from bulletHitsEnemy /
    /// bulletHitsWall / spawnWaveShot). All damage goes through ICombat.
    /// </summary>
    public sealed class HeroProjectile : SimEntity
    {
        public override EntityKind Kind => EntityKind.Projectile;
        public override Team Team => Team.Heroes;
        public override string VisualKey => IsWave ? "waveshot" : "bullet";
        public override Color VisualColor => Tint;
        public Color Tint = Color.white;

        /// <summary>Hit kind passed to combat ("pistol", "disco", "katana").</summary>
        public string HitKindId = HitKind.Pistol;
        /// <summary>Base damage; negative = pistol default read at hit time (2 + pistolDmg).</summary>
        public float Damage = -1f;
        public bool IsWave;
        public int Pierce;
        public int Bounces;
        public float ExpireAt;

        readonly HashSet<HostileBody> _hit = new HashSet<HostileBody>();

        /// <summary>Creates a projectile flying in direction <paramref name="angle"/> (radians).</summary>
        public static HeroProjectile Spawn(Arena a, Vector2 pos, float angle, float speed, float range, float radius, bool wave)
        {
            var go = new GameObject(wave ? "WaveShot" : "Bullet");
            go.transform.SetParent(a.transform, false);
            var p = go.AddComponent<HeroProjectile>();
            p.IsWave = wave;
            p.Init(a, pos);
            p.Radius = radius;
            p.Velocity = SimMath.FromAngle(angle, speed);
            p.Facing = SimMath.FromAngle(angle);
            p.ExpireAt = a.SimTime + range / Mathf.Max(1f, speed);
            a.Roster.Add(p);
            return p;
        }

        public override void SimTick(float dt)
        {
            var a = Arena;
            if (a.SimTime >= ExpireAt) { Remove(); return; }
            var step = Velocity * dt;
            var next = Position + step;
            if (a.Geometry.BlocksProjectile(next))
            {
                if (!IsWave) a.Events.RaiseSpark(Position, 0xc4cad6);   // presentation only (hitSpark at the wall)
                if (IsWave || Bounces <= 0) { Remove(); return; }
                Bounces--;
                bool bx = a.Geometry.BlocksProjectile(new Vector2(Position.x + step.x, Position.y));
                bool by = a.Geometry.BlocksProjectile(new Vector2(Position.x, Position.y + step.y));
                if (bx || !by) Velocity.x = -Velocity.x;   // blocked horizontally (or corner)
                if (by || !bx) Velocity.y = -Velocity.y;   // blocked vertically (or corner)
                Facing = Velocity.normalized;
                return;
            }
            Position = next;
            TestHits();
        }

        void TestHits()
        {
            var a = Arena;
            var combat = a.Get<ICombat>();
            if (combat == null) return;
            float ang = Mathf.Atan2(Velocity.y, Velocity.x);
            for (int k = 0; k < 2; k++)
            {
                var list = a.Roster.Of(k == 0 ? EntityKind.Vampire : EntityKind.Boss);
                int n = list.Count;
                for (int i = 0; i < n; i++)
                {
                    if (!(list[i] is HostileBody h) || !h.IsAlive || !h.Targetable || _hit.Contains(h)) continue;
                    float r = Radius + h.Radius;
                    if ((h.Position - Position).sqrMagnitude > r * r) continue;
                    _hit.Add(h);
                    bool destroy = false;
                    if (!IsWave) { if (Pierce > 0) Pierce--; else destroy = true; }
                    float dmg = Damage >= 0f ? Damage : a.Config.Tuning.pistolDamage + a.Run.Stats.pistolDmg;
                    combat.DamageHostile(h, dmg, HitKindId, ang);
                    if (destroy) { Remove(); return; }
                }
            }
        }
    }
}
