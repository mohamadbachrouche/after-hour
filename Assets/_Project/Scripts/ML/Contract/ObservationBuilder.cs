using UnityEngine;
using AfterHour.Core;
using AfterHour.Enemies;
using AfterHour.Boss;
using AfterHour.Partner;

namespace AfterHour.ML
{
    /// <summary>
    /// Builds the fixed-size float observation vector of one agent role from the arena state.
    /// Layout (index -> meaning) is documented in docs/ML_CONTRACT.md; sizes are in <see cref="MLContract"/>.
    /// Everything is normalised to roughly -1..1 / 0..1. Nearest-entity blocks are sorted by distance
    /// and zero padded. Pure (reads the arena, never changes it) and independent of ML-Agents, so it
    /// is unit-testable. One instance per agent (it owns small scratch buffers, no per-call garbage).
    /// </summary>
    public sealed class ObservationBuilder
    {
        public readonly AgentRole Role;
        public int Size => MLContract.ObservationSize(Role);
        /// <summary>Number of floats the last Build wrote (must equal Size; checked by tests).</summary>
        public int Written { get; private set; }

        // scratch (nearest-K selection)
        readonly SimEntity[] _near = new SimEntity[8];
        readonly float[] _nearD = new float[8];
        float[] _dst; int _i;

        public ObservationBuilder(AgentRole role) { Role = role; }

        /// <summary>Allocating convenience overload (tests).</summary>
        public float[] Build(Arena arena, SimEntity self)
        {
            var v = new float[Size];
            Build(arena, self, v);
            return v;
        }

        /// <summary>Fills <paramref name="dst"/> (length >= Size) for <paramref name="self"/>. Missing data is 0.</summary>
        public void Build(Arena arena, SimEntity self, float[] dst)
        {
            _dst = dst; _i = 0;
            for (int k = 0; k < Size; k++) dst[k] = 0f;
            if (arena != null && self != null)
            {
                switch (Role)
                {
                    case AgentRole.Vampire: BuildVampire(arena, self as HostileBody); break;
                    case AgentRole.Boss: BuildBoss(arena, self as BossBody); break;
                    case AgentRole.Partner: BuildHero(arena, self as HeroBody, true); break;
                    default: BuildHero(arena, self as HeroBody, false); break;
                }
            }
            Written = _i;
            _dst = null;
        }

        // ============================================================ roles

        void BuildVampire(Arena a, HostileBody v)
        {
            if (v == null) { _i = Size; return; }
            var vb = v as VampireBody;
            Put(Pos(a, v.Position)); Put(Vel(v.Velocity));
            Put(Frac(v.Hp, v.MaxHp));
            var d = vb?.Def;
            Put(d != null && !d.ranged && !d.zigzag && !d.knock ? 1f : 0f);   // raver
            Put(d != null && d.zigzag ? 1f : 0f);                             // glow raver
            Put(d != null && d.knock ? 1f : 0f);                              // tank
            Put(d != null && d.ranged ? 1f : 0f);                             // thrower
            Put(v.Hypnotised(a.SimTime) ? 1f : 0f);
            // heroes: player, partner
            PutHeroSlot(a, v.Position, PlayerBody(a));
            PutHeroSlot(a, v.Position, PartnerBodyOf(a));
            // nearest allies (other vampires)
            int n = Nearest(a, EntityKind.Vampire, v.Position, MLContract.VampireAllySlots, v, false);
            for (int s = 0; s < MLContract.VampireAllySlots; s++)
            {
                if (s < n) { Put(Rel(_near[s].Position - v.Position)); Put(1f); }
                else { Put(0f); Put(0f); Put(0f); }
            }
            PutRays(a, v.Position, v.Radius);
            PutTempoWave(a, 3);
            // what the rules allow right now, and where the player is going / looking
            Put(vb == null || vb.HasAttackSlot ? 1f : 0f);
            Put(vb != null && vb.CanThrow ? 1f : 0f);
            Put(vb != null && vb.Elite ? 1f : 0f);
            Put(vb != null ? Mathf.Clamp01(vb.MoveSpeed / MLContract.VelScale) : 0f);
            var pl = PlayerBody(a);
            bool seen = pl != null && pl.IsAlive && !pl.Hidden;
            Put(seen ? Vel(pl.Velocity) : Vector2.zero);
            Put(seen ? pl.Facing.normalized : Vector2.zero);
        }

        void BuildBoss(Arena a, BossBody b)
        {
            if (b == null) { _i = Size; return; }
            Put(Pos(a, b.Position)); Put(Vel(b.Velocity));
            Put(b.HpFraction);
            Put(b.Mode == BossMode.Jumping ? 1f : 0f);
            Put(b.Mode == BossMode.Fighting ? 1f : 0f);
            Put(b.Mode == BossMode.Leaving ? 1f : 0f);
            Put(b.Mode == BossMode.Statue ? 1f : 0f);
            Put(b.Busy ? 1f : 0f); Put(b.Dashing ? 1f : 0f); Put(b.Invulnerable ? 1f : 0f);
            Put(a.SimTime >= b.AttackNotBefore ? 1f : 0f);
            PutHeroSlot(a, b.Position, PlayerBody(a));
            PutHeroSlot(a, b.Position, PartnerBodyOf(a));
            var f = a.Get<IVampireFactory>();
            var wi = a.Get<IWaveInfo>();
            Put(f != null && wi != null && wi.MaxAlive > 0 ? Mathf.Clamp01(f.AliveCount / (float)wi.MaxAlive) : 0f);
            int n = Nearest(a, EntityKind.Vampire, b.Position, MLContract.BossAddSlots, null, false);
            for (int s = 0; s < MLContract.BossAddSlots; s++)
            {
                if (s < n) { Put(Rel(_near[s].Position - b.Position)); Put(1f); }
                else { Put(0f); Put(0f); Put(0f); }
            }
            PutRays(a, b.Position, b.Radius);
            Put(Mathf.Clamp01(a.Run.Wave / 40f)); Put(Tempo(a)); Put(Mathf.Clamp01(b.Fight / 4f));
        }

        void BuildHero(Arena a, HeroBody me, bool partner)
        {
            if (me == null) { _i = Size; return; }
            Put(Pos(a, me.Position)); Put(Vel(me.Velocity)); Put(me.Facing.normalized);
            Put(Frac(me.Hp, me.MaxHp));
            // the other hero (partner sees the player and vice versa)
            HeroBody other = partner ? PlayerBody(a) : PartnerBodyOf(a);
            if (other != null && other.IsAlive && !(other is PartnerBody pb && pb.IsDown))
            { Put(Rel(other.Position - me.Position)); Put(Frac(other.Hp, other.MaxHp)); Put(1f); }
            else { Put(0f); Put(0f); Put(0f); Put(0f); }
            // nearest hostiles
            int n = NearestHostiles(a, me.Position, MLContract.HostileSlots);
            for (int s = 0; s < MLContract.HostileSlots; s++)
            {
                if (s >= n) { _i += MLContract.HostileFeatures; continue; }
                var h = (HostileBody)_near[s];
                var vb = h as VampireBody; var d = vb?.Def;
                Put(Rel(h.Position - me.Position));
                Put(Mathf.Clamp01(_nearD[s] / MLContract.RelScale));
                Put(Frac(h.Hp, h.MaxHp));
                Put(h.IsBoss ? 1f : 0f);
                Put(d != null && d.ranged ? 1f : 0f);
                Put(d != null && d.knock ? 1f : 0f);
                Put(d != null && d.zigzag ? 1f : 0f);
            }
            // nearest enemy projectiles
            int np = NearestProjectiles(a, me.Position, MLContract.ProjectileSlots, Team.Vampires);
            for (int s = 0; s < MLContract.ProjectileSlots; s++)
            {
                if (s < np) { Put(Rel(_near[s].Position - me.Position)); Put(Vel(_near[s].Velocity)); Put(1f); }
                else _i += MLContract.ProjectileFeatures;
            }
            PutRays(a, me.Position, me.Radius);
            var wi = a.Get<IWaveInfo>();
            Put(Mathf.Clamp01(a.Run.Wave / 40f)); Put(wi != null && wi.IsBossWave ? 1f : 0f);
            Put(wi != null && wi.Duration > 0f ? Mathf.Clamp01(wi.TimeLeft / wi.Duration) : 0f);
            Put(Tempo(a));
            var fac = a.Get<IVampireFactory>();
            Put(fac != null && wi != null && wi.MaxAlive > 0 ? Mathf.Clamp01(fac.AliveCount / (float)wi.MaxAlive) : 0f);

            var pi = a.Get<IPlayerInfo>();
            if (!partner)
            {
                Put(pi != null ? pi.SpaceCooldown01 : 0f);
                Put(pi != null ? pi.QCooldown01 : 0f);
                Put(pi != null && a.Run.Stats != null ? Mathf.Clamp01(pi.UltPoints / Mathf.Max(1f, a.Run.Stats.ultCost)) : 0f);
                Put(pi != null && pi.UsingKatana ? 1f : 0f);
            }
            else
            {
                var order = pi != null ? pi.PartnerOrder : PartnerOrder.None;
                Put(order == PartnerOrder.None ? 1f : 0f); Put(order == PartnerOrder.Follow ? 1f : 0f);
                Put(order == PartnerOrder.Hold ? 1f : 0f); Put(order == PartnerOrder.Focus ? 1f : 0f);
                var focus = pi?.FocusTarget;
                if (focus != null) { Put(Rel(focus.Position - me.Position)); Put(1f); }
                else { Put(0f); Put(0f); Put(0f); }
                PutPartnerThreats(a, me, PlayerBody(a));
                if (order == PartnerOrder.Hold && me is PartnerBody self) { Put(Rel(self.HoldPoint - me.Position)); Put(1f); }
                else { Put(0f); Put(0f); Put(0f); }
            }
        }

        /// <summary>
        /// Partner v6 block: what the scripted partner knows and the network did not. (1) the hostiles closest to the
        /// player: position relative to the partner, distance to the player, line of sight from the partner, present;
        /// (2) line of sight from the partner to its own nearest hostiles (same order as the hostile slots);
        /// (3) crowding around the player: hostiles within ThreatRadius / 10 and attack-slot holders / 4.
        /// </summary>
        void PutPartnerThreats(Arena a, HeroBody me, HeroBody player)
        {
            var geo = a.Geometry;
            bool hasPlayer = player != null && player.IsAlive;
            int n = hasPlayer ? NearestHostiles(a, player.Position, MLContract.ThreatSlots) : 0;
            for (int s = 0; s < MLContract.ThreatSlots; s++)
            {
                if (s >= n) { _i += MLContract.ThreatFeatures; continue; }
                var h = _near[s];
                Put(Rel(h.Position - me.Position));
                Put(Mathf.Clamp01(_nearD[s] / MLContract.RelScale));
                Put(geo != null && geo.HasLineOfSight(me.Position, h.Position) ? 1f : 0f);
                Put(1f);
            }
            int m = NearestHostiles(a, me.Position, MLContract.HostileSlots);
            for (int s = 0; s < MLContract.HostileSlots; s++)
                Put(s < m && geo != null && geo.HasLineOfSight(me.Position, _near[s].Position) ? 1f : 0f);
            int close = 0, holders = 0;
            if (hasPlayer)
            {
                float r2 = MLContract.ThreatRadius * MLContract.ThreatRadius;
                var vs = a.Roster.Of(EntityKind.Vampire);
                for (int i = 0; i < vs.Count; i++)
                {
                    if (!(vs[i] is HostileBody h) || !h.IsAlive) continue;
                    if ((h.Position - player.Position).sqrMagnitude <= r2)
                    {
                        close++;
                        if (h is VampireBody vb && vb.HasAttackSlot && vb.Def != null && !vb.Def.ranged) holders++;
                    }
                }
            }
            Put(Mathf.Clamp01(close / 10f)); Put(Mathf.Clamp01(holders / 4f));
        }

        // ============================================================ blocks

        void PutHeroSlot(Arena a, Vector2 from, HeroBody h)
        {
            bool ok = h != null && h.IsAlive && !(h is PartnerBody pb && pb.IsDown);
            if (!ok) { _i += MLContract.VampireHeroFeatures; return; }
            var d = h.ChasePoint - from;
            Put(Rel(d)); Put(Mathf.Clamp01(d.magnitude / MLContract.RelScale));
            Put(Frac(h.Hp, h.MaxHp)); Put(1f); Put(h.Hidden ? 1f : 0f);
        }

        void PutRays(Arena a, Vector2 pos, float radius)
        {
            for (int k = 0; k < MLContract.RayCount; k++)
            {
                float ang = k * Mathf.PI * 2f / MLContract.RayCount;
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                float dist = MLContract.RayLength;
                for (float t = MLContract.RayStep; t <= MLContract.RayLength; t += MLContract.RayStep)
                    if (!a.Geometry.IsFree(pos + dir * t, 0f)) { dist = t; break; }
                Put(Mathf.Clamp01(dist / MLContract.RayLength));
            }
        }

        void PutTempoWave(Arena a, int count)
        {
            Put(Tempo(a)); Put(Mathf.Clamp01(a.Run.Wave / 40f));
            var wi = a.Get<IWaveInfo>();
            Put(wi != null && wi.IsBossWave ? 1f : 0f);
        }

        // ============================================================ selection

        int NearestHostiles(Arena a, Vector2 p, int k)
        {
            int n = 0;
            n = Collect(a.Roster.Of(EntityKind.Vampire), p, k, n, null, true);
            n = Collect(a.Roster.Of(EntityKind.Boss), p, k, n, null, true);
            return n;
        }

        int Nearest(Arena a, EntityKind kind, Vector2 p, int k, SimEntity exclude, bool hostileOnly)
        {
            return Collect(a.Roster.Of(kind), p, k, 0, exclude, hostileOnly);
        }

        int NearestProjectiles(Arena a, Vector2 p, int k, Team team)
        {
            int n = 0;
            var list = a.Roster.Of(EntityKind.Projectile);
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e == null || e.Removed || e.Team != team) continue;
                n = Insert(e, (e.Position - p).magnitude, k, n);
            }
            return n;
        }

        int Collect(System.Collections.Generic.IReadOnlyList<SimEntity> list, Vector2 p, int k, int n, SimEntity exclude, bool hostileOnly)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e == null || e == exclude || e.Removed) continue;
                if (e is HostileBody h) { if (!h.IsAlive || h.Spawning) continue; }
                else if (hostileOnly) continue;
                n = Insert(e, (e.Position - p).magnitude, k, n);
            }
            return n;
        }

        /// <summary>Insertion into the sorted top-K scratch arrays; returns the new count.</summary>
        int Insert(SimEntity e, float d, int k, int n)
        {
            if (n == k && d >= _nearD[n - 1]) return n;
            int j = n < k ? n : n - 1;
            while (j > 0 && _nearD[j - 1] > d) { _near[j] = _near[j - 1]; _nearD[j] = _nearD[j - 1]; j--; }
            _near[j] = e; _nearD[j] = d;
            return n < k ? n + 1 : n;
        }

        // ============================================================ helpers

        static HeroBody PlayerBody(Arena a) => a.Get<IPlayerInfo>()?.Body;
        static HeroBody PartnerBodyOf(Arena a) => a.Roster.Of(EntityKind.Partner).Count > 0 ? a.Roster.Of(EntityKind.Partner)[0] as HeroBody : null;
        static float Tempo(Arena a) => Mathf.Clamp(a.Tempo - 1f, -1f, 1f);
        static float Frac(float v, float max) => max > 0f ? Mathf.Clamp01(v / max) : 0f;

        /// <summary>Position in -1..1 over the arena bounds.</summary>
        static Vector2 Pos(Arena a, Vector2 p)
        {
            var b = a.Geometry.Bounds;
            return new Vector2((p.x - b.center.x) / (b.width * 0.5f), (p.y - b.center.y) / (b.height * 0.5f));
        }

        static Vector2 Rel(Vector2 d) => new Vector2(Mathf.Clamp(d.x / MLContract.RelScale, -1f, 1f), Mathf.Clamp(d.y / MLContract.RelScale, -1f, 1f));
        static Vector2 Vel(Vector2 v) => new Vector2(Mathf.Clamp(v.x / MLContract.VelScale, -1f, 1f), Mathf.Clamp(v.y / MLContract.VelScale, -1f, 1f));

        void Put(float v) { if (_i < _dst.Length) _dst[_i] = v; _i++; }
        void Put(Vector2 v) { Put(v.x); Put(v.y); }
    }
}
