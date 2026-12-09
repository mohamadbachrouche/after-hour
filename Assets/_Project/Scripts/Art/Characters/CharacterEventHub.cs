using System.Collections.Generic;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// One per arena: subscribes once to the arena events (cues, attack fx, damage, kills, beat) and forwards them to the
    /// <see cref="CharacterAnimator"/> of the entity they belong to (matched by entity or by nearest position).
    /// Also keeps the beat clock (last beat time and period) for the procedural dancing. Listens only.
    /// </summary>
    public sealed class CharacterEventHub
    {
        readonly Arena _a;
        readonly List<CharacterAnimator> _list = new List<CharacterAnimator>(96);
        public float LastBeat = -100f;
        public float Period = 60f / 140f;

        public CharacterEventHub(Arena arena)
        {
            _a = arena;
            var ev = arena.Events;
            ev.CueRaised += OnCue;
            ev.AttackFx += OnAttackFx;
            ev.DamageDealt += OnDamage;
            ev.EntityKilled += OnKilled;
            ev.BeatTick += OnBeat;
        }

        public void Register(CharacterAnimator c)
        {
            // compact destroyed animators occasionally
            if (_list.Count > 0 && (_list.Count & 31) == 0)
                for (int i = _list.Count - 1; i >= 0; i--) if (_list[i] == null) { _list[i] = _list[_list.Count - 1]; _list.RemoveAt(_list.Count - 1); }
            _list.Add(c);
        }

        /// <summary>0..1 position inside the current beat (free-running at the default tempo if no beats arrive).</summary>
        public float BeatPhase(float now)
        {
            if (now - LastBeat > 2.5f * Period) return Mathf.Repeat(now / Period, 1f);
            return Mathf.Clamp01((now - LastBeat) / Period);
        }

        void OnBeat()
        {
            float now = Time.time;
            float d = now - LastBeat;
            if (d > 0.2f && d < 1.5f) Period = Mathf.Lerp(Period, d, 0.5f);
            LastBeat = now;
        }

        void OnKilled(SimEntity victim, DamageInfo hit)
        {
            for (int i = 0; i < _list.Count; i++) { var c = _list[i]; if (c != null && c.Entity == victim) { c.OnKilled(); return; } }
        }

        void OnDamage(SimEntity victim, DamageInfo hit, float applied)
        {
            for (int i = 0; i < _list.Count; i++) { var c = _list[i]; if (c != null && c.Entity == victim) { c.OnHit(applied); return; } }
        }

        void OnAttackFx(string id, Vector2 from, Vector2 to)
        {
            if (id == "katana" || id == "katana_whirl") Nearest(CharacterAnimator.Kind.Player, from, 60f)?.OnSlash();
        }

        void OnCue(Cue cue, Vector2 at)
        {
            switch (cue)
            {
                case Cue.PistolShot: Nearest(CharacterAnimator.Kind.Player, at, 12f)?.OnShoot(); break;
                case Cue.PartnerShot: Nearest(CharacterAnimator.Kind.Partner, at, 12f)?.OnShoot(); break;
                case Cue.KatanaSlash: Nearest(CharacterAnimator.Kind.Player, at, 60f)?.OnSlash(); break;
                case Cue.Dash: Nearest(CharacterAnimator.Kind.Player, at, 14f)?.OnDash(); break;
                case Cue.Ult: case Cue.Subwoofer: case Cue.Hypnose: case Cue.Bats:
                    Nearest(CharacterAnimator.Kind.Player, at, 20f)?.OnCast(); break;
                case Cue.BottleThrow: Nearest(CharacterAnimator.Kind.Thrower, at, 24f)?.OnPunch(); break;
                case Cue.TankStomp: Nearest(CharacterAnimator.Kind.Tank, at, 24f)?.OnAttack(); break;
                case Cue.BossDisc: Nearest(CharacterAnimator.Kind.Boss, at, 24f)?.OnPunch(); break;
                case Cue.BossScratch: Nearest(CharacterAnimator.Kind.Boss, at, 24f)?.OnSlash(); break;
                case Cue.BossBass: Nearest(CharacterAnimator.Kind.Boss, at, 24f)?.OnPunch(); break;
                case Cue.BossCrowd: Nearest(CharacterAnimator.Kind.Boss, at, 24f)?.OnClap(); break;
            }
        }

        CharacterAnimator Nearest(CharacterAnimator.Kind kind, Vector2 at, float maxDist)
        {
            CharacterAnimator best = null; float bd = maxDist * maxDist;
            for (int i = 0; i < _list.Count; i++)
            {
                var c = _list[i];
                if (c == null || c.Role != kind || c.Entity == null) continue;
                float d = (c.Entity.Position - at).sqrMagnitude;
                if (d <= bd) { bd = d; best = c; }
            }
            return best;
        }
    }
}
