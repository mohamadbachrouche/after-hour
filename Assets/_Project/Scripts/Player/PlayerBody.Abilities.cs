using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// Space-slot (dash, bats, mist, surf) and Q-slot (ult, subwoofer, hypnose) abilities of the player,
    /// ported from tryDash / abBats / abMist / abSurf / fireUlt / abSubwoofer / abHypnose (L3835-4177).
    /// </summary>
    public sealed partial class PlayerBody
    {
        readonly float[] _dashReady = new float[4];
        float _dashUntil, _spaceReady, _qReady;
        bool _wasDashing, _surfActive;
        Vector2 _surfStart, _surfTarget;
        float _surfT0;
        readonly HashSet<HostileBody> _dashHits = new HashSet<HostileBody>();
        readonly HashSet<HostileBody> _batHits = new HashSet<HostileBody>();

        AbilitiesConfig Abil => Cfg.Abilities;

        float AbilityBaseCd(string id)
        {
            var c = Abil;
            switch (id)
            {
                case "subwoofer": return c.subwooferCd;
                case "hypnose": return c.hypnoseCd;
                case "bats": return c.batsCd;
                case "mist": return c.mistCd;
                case "surf": return c.surfCd;
                default: return 0f;
            }
        }

        float SpaceCd() => PlayerMath.SpaceCooldown(AbilityBaseCd(Arena.Run.AbilitySpace), Stats.dashCd, Tun.dashCooldown);
        float QCd() => PlayerMath.QCooldown(AbilityBaseCd(Arena.Run.AbilityQ), Stats.ultGain);

        /// <summary>0 = ready .. 1 = just used (HUD).</summary>
        public float SpaceCooldown01
        {
            get
            {
                if (Arena.Run.AbilitySpace == "dash")
                {
                    return Mathf.Clamp01(SpaceCooldownLeft / PlayerMath.DashCooldown(Stats.dashCd, Tun.dashMinCooldown));
                }
                float cd = SpaceCd();
                return cd <= 0f ? 0f : Mathf.Clamp01(SpaceCooldownLeft / cd);
            }
        }

        /// <summary>0 = ready .. 1; for the ult the bar is 1 - points/cost.</summary>
        public float QCooldown01
        {
            get
            {
                if (Arena.Run.AbilityQ == "ult") return 1f - Mathf.Clamp01(Arena.Run.UltPoints / Mathf.Max(1f, Stats.ultCost));
                float cd = QCd();
                return cd <= 0f ? 0f : Mathf.Clamp01(QCooldownLeft / cd);
            }
        }

        /// <summary>Seconds until the Space ability (with several dash charges: the next one) is ready.</summary>
        public float SpaceCooldownLeft
        {
            get
            {
                float ready = _spaceReady;
                if (Arena.Run.AbilitySpace == "dash")
                {
                    ready = _dashReady[0];
                    for (int i = 1, slots = DashSlots(); i < slots; i++) ready = Mathf.Min(ready, _dashReady[i]);
                }
                return Mathf.Max(0f, ready - Now);
            }
        }

        /// <summary>Seconds until the Q ability is ready; 0 for the ult, which charges with points instead.</summary>
        public float QCooldownLeft => Arena.Run.AbilityQ == "ult" ? 0f : Mathf.Max(0f, _qReady - Now);

        int DashSlots() => Mathf.Clamp(Mathf.RoundToInt(Stats.dashCharges), 1, _dashReady.Length);

        // ------------------------------------------------------------------ slot dispatch
        void UseQ(float now)
        {
            string id = Arena.Run.AbilityQ;
            if (id == "ult") { FireUlt(now); return; }
            if (now < _qReady) return;
            _qReady = now + QCd();
            if (id == "subwoofer") AbSubwoofer();
            else if (id == "hypnose") AbHypnose(now);
        }

        void UseSpace(float now, Vector2 move)
        {
            string id = Arena.Run.AbilitySpace;
            if (id == "dash") { TryDash(now, move); return; }
            if (now < _spaceReady || _surfActive) return;
            _spaceReady = now + SpaceCd();
            if (id == "bats") AbBats(now);
            else if (id == "mist") AbMist(now);
            else if (id == "surf") AbSurf(now);
        }

        // ------------------------------------------------------------------ dash
        void TryDash(float now, Vector2 move)
        {
            int slots = DashSlots();
            int slot = -1;
            for (int i = 0; i < slots; i++)
                if (now >= _dashReady[i] && (slot < 0 || _dashReady[i] < _dashReady[slot])) slot = i;
            if (slot < 0) return;
            _dashReady[slot] = now + PlayerMath.DashCooldown(Stats.dashCd, Tun.dashMinCooldown);
            _dashUntil = now + Tun.dashDuration * Stats.dashDist;
            _dashDir = move.sqrMagnitude > 0f ? move.normalized : SimMath.FromAngle(AimAngle(Position));
            _dashHits.Clear();
            _decoy = Position;
            Arena.Events.RaiseCue(Cue.Dash, Position);
            Arena.Events.RaiseStateFx(this, "dash", Tun.dashDuration * Stats.dashDist);   // presentation only
        }

        void DashCut()
        {
            var combat = Arena.Get<ICombat>();
            float r = Tun.dashCutRadius;
            for (int k = 0; k < 2; k++)
            {
                var list = Arena.Roster.Of(k == 0 ? EntityKind.Vampire : EntityKind.Boss);
                for (int i = 0, n = list.Count; i < n; i++)
                {
                    if (!(list[i] is HostileBody e) || !e.IsAlive || _dashHits.Contains(e)) continue;
                    if ((e.Position - Position).magnitude >= (k == 0 ? r : r + 6f)) continue;
                    _dashHits.Add(e);
                    combat.DamageHostile(e, Tun.dashCutDamage, HitKind.Dash, Mathf.Atan2(_dashDir.y, _dashDir.x));
                }
            }
        }

        void OnDashEnd(float now)
        {
            var st = Stats;
            if (st.bassDash) Arena.Get<ICombat>()?.Blast(Position, Tun.bassDashRadius, Tun.bassDashDamage, 0.22f, false, HitKind.Blast);
            if (st.shadow) _shadowUntil = now + Tun.shadowTime;
        }

        // ------------------------------------------------------------------ ult & Q abilities
        void FireUlt(float now)
        {
            var run = Arena.Run; var st = Stats;
            if (run.UltPoints < st.ultCost) return;
            run.UltPoints = 0f;
            float dur = Tun.ultDuration;
            _ultUntil = now + dur;
            float R = Tun.ultRadius * st.ultRadius, D = Tun.ultDamage * st.ultDmg;
            Arena.Get<ICombat>()?.Blast(Position, R, D, dur, true, HitKind.Ult);
            if (st.ultEcho)
                Arena.Scheduler.After(Tun.ultEchoDelay, () =>
                {
                    if (Arena.Phase == RunPhase.Playing && Hp > 0f)
                        Arena.Get<ICombat>()?.Blast(Position, R * 0.8f, D / 2f, dur, false, HitKind.Ult);
                }, SchedTag.Player);
        }

        void AbSubwoofer()
        {
            var at = Position;
            var st = Stats; var c = Abil;
            Arena.Events.RaiseCue(Cue.Subwoofer, at);
            Arena.Events.RaiseAttackFx("subwoofer_box", at, new Vector2((c.subwooferPulses - 1) * c.subwooferPulseGap + 0.3f, c.subwooferPulses));   // presentation only: box lifetime, pulse count
            for (int k = 0; k < c.subwooferPulses; k++)
                Arena.Scheduler.After(k * c.subwooferPulseGap, () =>
                {
                    if (Arena.Phase != RunPhase.Playing) return;
                    Arena.Events.RaiseAttackFx("subwoofer_pulse", at, at);   // presentation only
                    Arena.Get<ICombat>()?.Blast(at, c.subwooferRadius * st.ultRadius, c.subwooferDamage * st.ultDmg, 0.26f, false, HitKind.Sub);
                }, SchedTag.Player);
        }

        void AbHypnose(float now)
        {
            float R = Abil.hypnoseRadius * Stats.ultRadius;
            Arena.Events.RaiseCue(Cue.Hypnose, Position);
            Arena.Events.RaiseBlast(Position, R, 0.45f, false, "hypnose");
            var list = Arena.Roster.Of(EntityKind.Vampire);
            for (int i = 0, n = list.Count; i < n; i++)
            {
                if (!(list[i] is HostileBody e) || !e.IsAlive || e.Spawning) continue;
                if ((e.Position - Position).magnitude >= R) continue;
                e.HypnoUntil = now + Abil.hypnoseTime;
                Arena.Events.RaiseStateFx(e, "hypnose", Abil.hypnoseTime);   // presentation only
                e.Velocity = Vector2.zero;
            }
        }

        // ------------------------------------------------------------------ bats
        void AbBats(float now)
        {
            _batsUntil = now + Abil.batsTime;
            _batHits.Clear();
            Arena.Events.RaiseCue(Cue.Bats, Position);
            Arena.Events.RaiseStateFx(this, "bats", Abil.batsTime);   // presentation only
        }

        void BatBite()
        {
            var combat = Arena.Get<ICombat>();
            var list = Arena.Roster.Of(EntityKind.Vampire);
            for (int i = 0, n = list.Count; i < n; i++)
            {
                if (!(list[i] is HostileBody e) || !e.IsAlive || _batHits.Contains(e)) continue;
                if ((e.Position - Position).magnitude >= Abil.batsRadius) continue;
                _batHits.Add(e);
                combat.DamageHostile(e, Abil.batsDamage, HitKind.Bats);
            }
        }

        // ------------------------------------------------------------------ mist
        void AbMist(float now)
        {
            var origin = Position;
            var target = AbilityTarget(Abil.mistRange);
            Arena.Events.RaiseBlast(origin, Abil.mistRadius, 1.6f, false, "fog");
            Arena.Events.RaiseCue(Cue.Mist, origin);
            ApplyFog(origin, Abil.mistRadius, now + Abil.mistSlowTime);
            Position = target; Velocity = Vector2.zero;
            Arena.Events.RaiseStateFx(this, "mist", 0.2f);   // presentation only
        }

        void ApplyFog(Vector2 at, float radius, float until)
        {
            var list = Arena.Roster.Of(EntityKind.Vampire);
            for (int i = 0, n = list.Count; i < n; i++)
                if (list[i] is HostileBody e && e.IsAlive && (e.Position - at).magnitude < radius) e.FogUntil = until;
        }

        /// <summary>Aim point, at most maxD away and not inside a wall (abilityTarget).</summary>
        Vector2 AbilityTarget(float maxD)
        {
            float a = AimAngle(Position);
            float dist = (_cmd.AimPoint - Position).magnitude;
            float d = Mathf.Min(maxD, dist > 0f ? dist : maxD);
            var clamp = Cfg.Arena.abilityClamp;
            for (; d > 0f; d -= 6f)
            {
                var p = Position + SimMath.FromAngle(a, d);
                p.x = Mathf.Clamp(p.x, clamp.xMin, clamp.xMax); p.y = Mathf.Clamp(p.y, clamp.yMin, clamp.yMax);
                if (Arena.Geometry.IsFree(p, Radius)) return p;
            }
            return Position;
        }

        // ------------------------------------------------------------------ crowdsurf
        void AbSurf(float now)
        {
            _surfStart = Position;
            _surfTarget = AbilityTarget(Abil.surfRange);
            _surfT0 = now;
            _surfActive = true;
            Velocity = Vector2.zero;
            Arena.Events.RaiseCue(Cue.Surf, Position);
        }

        void UpdateSurf(float now)
        {
            float k = Mathf.Min(1f, (now - _surfT0) / Mathf.Max(0.01f, Abil.surfTime));
            Position = Vector2.Lerp(_surfStart, _surfTarget, k);
            VisualHeight = Mathf.Sin(k * Mathf.PI) * 26f * Arena.WorldScale;
            if (k < 1f) return;
            _surfActive = false; VisualHeight = 0f;
            Position = _surfTarget;
            Arena.Get<ICombat>()?.Blast(Position, Abil.surfRadius, Abil.surfDamage, 0.25f, false, HitKind.Surf);
            Arena.Events.RaiseShake(0.006f, 0.14f);
        }
    }
}
