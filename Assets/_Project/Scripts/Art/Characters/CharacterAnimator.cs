using AfterHour.Boss;
using AfterHour.Core;
using AfterHour.Enemies;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>Logical animation clips; mapped to the imported clip names of each rig (Quaternius human / zombie / suit rigs).</summary>
    public enum Clip { Idle, Walk, Run, Death, Hit, Shoot, RunShoot, Slash, Roll, Punch, Attack, Clap, Dance, Jump, Cast, Count }

    /// <summary>
    /// Drives the legacy Animation of a character "Visual" from the simulation (read-only): locomotion from the
    /// position delta, facing, one-shot actions from arena events (shots, katana, dash, hits, deaths, boss attacks),
    /// procedural dance on the beat for hypnotised vampires / game-over / the DJ booth, spawn pop-in and death sink.
    /// Cross-fades ~0.12 s; no per-frame allocations (clip names are resolved once in Setup).
    /// </summary>
    public sealed class CharacterAnimator : MonoBehaviour
    {
        public enum Kind { Player, Partner, Vampire, Thrower, Tank, Boss, Decor }

        const float Fade = 0.12f;
        public Kind Role { get; private set; }
        public SimEntity Entity => _e;
        public bool Dead => _dead;

        SimEntity _e; Arena _a; CharacterEventHub _hub;
        Animation _anim; Transform _pivot; CharacterModel _model;
        readonly string[] _clip = new string[(int)Clip.Count];
        readonly AnimationState[] _state = new AnimationState[(int)Clip.Count];
        string _current; Clip _currentClip = Clip.Count;

        Vector3 _lastPos; float _speed; Vector2 _moveDir;
        float _actionUntil, _hitCooldown, _aimUntil, _deadAt, _nextMelee;
        bool _dead, _stone, _first = true;
        float _yaw;

        // ------------------------------------------------------------------ setup
        public void Setup(CharacterModel m, SimEntity e, Arena a, CharacterEventHub hub, Kind kind)
        {
            _model = m; _e = e; _a = a; _hub = hub; Role = kind;
            _anim = m.Anim; _pivot = m.Pivot;
            MapClips();
            _yaw = 180f;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            hub?.Register(this);
            if (e != null) _lastPos = e.transform.position;
            Play(Clip.Idle, 0f, 1f);
        }

        void MapClips()
        {
            if (_anim == null) return;
            foreach (AnimationState s in _anim)
            {
                string n = s.name;
                int p = n.LastIndexOf('|'); if (p >= 0) n = n.Substring(p + 1);
                if (n.StartsWith("Man_")) n = n.Substring(4);
                Clip c;
                switch (n)
                {
                    case "Idle": case "Idle_Neutral": c = Clip.Idle; break;
                    case "Walk": c = Clip.Walk; break;
                    case "Run": c = Clip.Run; break;
                    case "Death": c = Clip.Death; break;
                    case "HitRecieve": c = Clip.Hit; break;
                    case "Gun_Shoot": c = Clip.Shoot; break;
                    case "Run_Shoot": c = Clip.RunShoot; break;
                    case "Sword_Slash": case "SwordSlash": c = Clip.Slash; break;
                    case "Roll": c = Clip.Roll; break;
                    case "Punch_Right": case "Punch": c = Clip.Punch; break;
                    case "Attack": c = Clip.Attack; break;
                    case "Clapping": c = Clip.Clap; break;
                    case "Wave": c = Clip.Dance; break;
                    case "Jump": c = Clip.Jump; break;
                    case "Interact": c = Clip.Cast; break;
                    default: continue;
                }
                if (n == "Idle_Neutral" && _clip[(int)Clip.Idle] != null) continue;   // prefer plain Idle
                _clip[(int)c] = s.name; _state[(int)c] = s;
            }
            // fallbacks for rigs without a clip
            Fallback(Clip.Punch, Clip.Attack); Fallback(Clip.Attack, Clip.Punch);
            Fallback(Clip.Walk, Clip.Run); Fallback(Clip.Run, Clip.Walk);
            Fallback(Clip.Shoot, Clip.Punch); Fallback(Clip.RunShoot, Clip.Shoot);
            Fallback(Clip.Slash, Clip.Punch); Fallback(Clip.Roll, Clip.Jump); Fallback(Clip.Cast, Clip.Punch);
            Fallback(Clip.Dance, Clip.Clap); Fallback(Clip.Clap, Clip.Dance); Fallback(Clip.Hit, Clip.Idle);
            for (int i = 0; i < _state.Length; i++)
            {
                if (_state[i] == null) continue;
                bool loop = i == (int)Clip.Idle || i == (int)Clip.Walk || i == (int)Clip.Run || i == (int)Clip.Dance || i == (int)Clip.Clap;
                _state[i].wrapMode = loop ? WrapMode.Loop : (i == (int)Clip.Death ? WrapMode.ClampForever : WrapMode.Once);
                _state[i].layer = 0;
            }
        }

        void Fallback(Clip c, Clip with)
        {
            if (_clip[(int)c] == null && _clip[(int)with] != null) { _clip[(int)c] = _clip[(int)with]; _state[(int)c] = _state[(int)with]; }
        }

        // ------------------------------------------------------------------ event entry points (called by the hub)
        public void OnShoot() { _aimUntil = Time.time + 0.45f; DoAction(_speed > 1.2f && _clip[(int)Clip.RunShoot] != null ? Clip.RunShoot : Clip.Shoot, 0.3f); }
        public void OnSlash() { _aimUntil = Time.time + 0.5f; DoAction(Clip.Slash, 0.34f); }
        public void OnDash() { DoAction(Clip.Roll, 0.32f, true); }
        public void OnCast() { DoAction(Clip.Cast, 0.6f); }
        public void OnPunch() { DoAction(Clip.Punch, 0.4f); }
        public void OnAttack() { DoAction(Clip.Attack, 0.45f); }
        public void OnClap() { DoAction(Clip.Clap, 1.2f); }

        public void OnHit(float applied)
        {
            if (_dead || applied < 0.5f) return;
            float now = Time.time;
            if (now < _actionUntil || now < _hitCooldown) return;
            _hitCooldown = now + 0.5f;
            DoAction(Clip.Hit, 0.26f);
        }

        public void OnKilled()
        {
            if (_dead || Role == Kind.Boss) return;       // the boss flees alive; his EntityKilled is the defeat
            _dead = true; _deadAt = Time.time;
            float len = _state[(int)Clip.Death] != null ? _state[(int)Clip.Death].length : 1f;
            Play(Clip.Death, 0.05f, Mathf.Max(1f, len / 0.34f));
        }

        void DoAction(Clip c, float duration, bool force = false)
        {
            if (_dead || _anim == null || _state[(int)c] == null || _stone) return;
            float now = Time.time;
            if (!force && now < _actionUntil && c != Clip.Hit && _currentClip == Clip.Slash) return;
            var st = _state[(int)c];
            st.time = 0f;
            st.speed = st.length / Mathf.Max(0.05f, duration);
            _actionUntil = now + duration;
            _current = _clip[(int)c]; _currentClip = c;
            _anim.CrossFade(_current, 0.07f, PlayMode.StopSameLayer);
        }

        void Play(Clip c, float fade, float speed)
        {
            if (_anim == null || _state[(int)c] == null) return;
            var st = _state[(int)c];
            if (_currentClip != c)
            {
                st.time = 0f;
                _current = _clip[(int)c]; _currentClip = c;
                if (fade <= 0f) _anim.Play(_current, PlayMode.StopAll); else _anim.CrossFade(_current, fade, PlayMode.StopSameLayer);
            }
            st.speed = speed;
        }

        // ------------------------------------------------------------------ per frame
        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float now = Time.time;
            bool decor = Role == Kind.Decor;
            if (!decor)
            {
                if (_e == null) return;
                UpdateMotion(dt);
            }

            bool dancing = decor || IsDancing();
            if (!decor && !dancing && !_dead && now >= _nextMelee && (Role == Kind.Vampire || Role == Kind.Tank)) MeleeCheck(now);
            if (!_dead && now >= _actionUntil && !_stone)
            {
                if (dancing) Play(Role == Kind.Boss || decor ? Clip.Clap : Clip.Dance, Fade, decor ? 1f : 1.5f);
                else if (!decor && _e.VisualHeight > 0.15f && _state[(int)Clip.Jump] != null) Play(Clip.Jump, Fade, 1f);
                else if (_speed > 2.4f) Play(Clip.Run, Fade, Mathf.Clamp(_speed / 4.4f, 0.8f, 1.7f));
                else if (_speed > 0.35f) Play(Clip.Walk, Fade, Mathf.Clamp(_speed / 1.6f, 0.7f, 1.6f));
                else Play(Clip.Idle, Fade, 1f);
            }
            if (!decor) UpdateFacing(dt, dancing);
            else FaceCamera(dt);
            UpdatePivot(now, dancing, decor);
        }

        /// <summary>Melee swing when touching a hero (contact damage has no event of its own).</summary>
        void MeleeCheck(float now)
        {
            var heroes = _a.Roster.Of(EntityKind.Player);
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                if (h == null) continue;
                float r = (_e.Radius + h.Radius) * 1.2f;
                if ((h.Position - _e.Position).sqrMagnitude > r * r) continue;
                _nextMelee = now + 0.9f;
                if (Role == Kind.Tank) OnAttack(); else OnPunch();
                return;
            }
            _nextMelee = now + 0.15f;
        }

        void UpdateMotion(float dt)
        {
            Vector3 p = _e.transform.position;
            Vector3 d = p - _lastPos; _lastPos = p;
            d.y = 0f;
            float inst = d.magnitude / dt;
            if (inst > 30f || _first) { inst = 0f; _first = false; }       // teleport / respawn: ignore
            _speed = Mathf.Lerp(_speed, inst, 1f - Mathf.Exp(-14f * dt));
            if (d.sqrMagnitude > 1e-8f) _moveDir = new Vector2(d.x, d.z).normalized;
        }

        bool IsDancing()
        {
            if (_dead || _a == null) return false;
            if (Role == Kind.Partner || Role == Kind.Player || Role == Kind.Boss) return false;
            if (_a.Phase == RunPhase.GameOver || _a.Phase == RunPhase.Win) return true;
            return _e is HostileBody h && h.Hypnotised(_a.SimTime);
        }

        void UpdateFacing(float dt, bool dancing)
        {
            Vector2 dir;
            if (dancing) { FaceCamera(dt); return; }
            bool hero = Role == Kind.Player || Role == Kind.Partner;
            if (hero)
            {
                if (Time.time < _aimUntil || _speed < 0.3f) { var f = _e.Facing; dir = new Vector2(f.x, -f.y); }
                else dir = _moveDir;
            }
            else if (Role == Kind.Boss && _a != null)
            {
                var pl = _a.Roster.Player;
                if (pl != null && !(_e is BossBody bb && bb.Dashing)) { var to = pl.Position - _e.Position; dir = new Vector2(to.x, -to.y); }
                else { var f = _e.Facing; dir = new Vector2(f.x, -f.y); }
            }
            else { var f = _e.Facing; dir = new Vector2(f.x, -f.y); }
            if (dir.sqrMagnitude < 1e-6f) return;
            float target = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            _yaw = Mathf.MoveTowardsAngle(_yaw, target, 900f * dt);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        void FaceCamera(float dt)
        {
            _yaw = Mathf.MoveTowardsAngle(_yaw, 180f, 600f * dt);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        void UpdatePivot(float now, bool dancing, bool decor)
        {
            float scale = 1f;
            if (!decor)
            {
                scale = _e.VisualScale;
                if (_e is VampireBody vb && vb.Spawning) scale *= Mathf.Lerp(0.35f, 1f, vb.SpawnProgress);
                if (_e is BossBody boss && boss.Mode == BossMode.Statue && !_stone) { _stone = true; CharacterModels.MakeStone(_model.Renderers); if (_anim != null) _anim.enabled = false; }
                if (_dead) { float k = Mathf.Clamp01((now - _deadAt) / 0.4f); scale *= 1f - 0.45f * k * k; }
            }
            bool show = scale > 0.02f;
            if (_pivot.gameObject.activeSelf != show) _pivot.gameObject.SetActive(show);
            if (!show) return;
            _pivot.localScale = Vector3.one * scale;

            float bounce = 0f, sway = 0f;
            if (dancing && !_stone)
            {
                float ph = _hub != null ? _hub.BeatPhase(now) : Mathf.Repeat(now * 2.3f, 1f);
                float amp = decor ? 0.1f : 0.12f;
                bounce = amp * Mathf.Abs(Mathf.Sin(Mathf.PI * Mathf.Min(1f, ph)));
                float period = _hub != null ? _hub.Period : 0.43f;
                sway = Mathf.Sin(now * Mathf.PI / period) * 7f;
            }
            _pivot.localPosition = new Vector3(0f, bounce * scale, 0f);
            _pivot.localRotation = Quaternion.Euler(0f, 0f, sway);
        }

        /// <summary>Boss booth decor: grey stone.</summary>
        public void SetStone(bool stone)
        {
            if (stone == _stone) return;
            _stone = stone;
            if (stone) { CharacterModels.MakeStone(_model.Renderers); if (_anim != null) _anim.enabled = false; }
        }
    }
}
