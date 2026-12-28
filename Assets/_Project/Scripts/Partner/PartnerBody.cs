using System;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Partner
{
    /// <summary>
    /// The AI partner's body: HP that grows per wave, its own pistol, movement with wall collision,
    /// hurt/invulnerability, going down and respawning next to the player after respawnTime.
    /// It only executes the PartnerCommand of its brain (body + brain split, SPEC section 5).
    /// </summary>
    public sealed class PartnerBody : HeroBody
    {
        public override EntityKind Kind => EntityKind.Partner;
        public override string VisualKey => "partner";
        public override Color VisualColor => new Color(0.3f, 0.85f, 1f);
        public override float VisualScale => _down ? 0f : 1f;
        public override bool Invulnerable => _down || (Arena != null && Arena.SimTime < _invulnUntil);
        public override bool Untouchable => _down;

        public IPartnerBrain Brain;
        bool _down;
        float _invulnUntil, _nextShot, _respawnAt;
        Vector2 _knock;
        int _wave = 1;

        public bool IsDown => _down;
        /// <summary>Seconds until the respawn (0 when up).</summary>
        public float RespawnIn => _down ? Mathf.Max(0f, _respawnAt - Arena.SimTime) : 0f;
        public int Wave => _wave;
        public float Damage => PartnerLogic.DamageForWave(Arena.Config.Partner, _wave);

        public override void Init(Arena arena, Vector2 pos)
        {
            base.Init(arena, pos);
            Radius = arena.Config.Partner.radius;
            Arena.Events.WaveStarted += OnWaveStarted;
            Arena.Events.PartnerOrderGiven += OnOrder;
            ResetForRun(pos);
        }

        void OnDestroy()
        {
            if (Arena != null && Arena.Events != null) { Arena.Events.WaveStarted -= OnWaveStarted; Arena.Events.PartnerOrderGiven -= OnOrder; }
            (Brain as IDisposable)?.Dispose();
        }

        /// <summary>New run: wave 1 stats, full HP, standing at <paramref name="pos"/>.</summary>
        public void ResetForRun(Vector2 pos)
        {
            _wave = 1; _down = false; _knock = Vector2.zero; Velocity = Vector2.zero;
            _invulnUntil = 0f; _nextShot = 0f;
            Position = pos; HoldPoint = pos;
            (Brain as IRunResettable)?.ResetForRun();
            ApplyWaveStats();
        }

        /// <summary>Where the partner stood when the player last ordered "hold" (observations, rewards, evaluation).</summary>
        public Vector2 HoldPoint { get; private set; }

        void OnOrder(PartnerOrder o) { if (o == PartnerOrder.Hold) HoldPoint = Position; }

        void ApplyWaveStats()
        {
            MaxHp = PartnerLogic.MaxHpForWave(Arena.Config.Partner, _wave);
            Hp = MaxHp;
        }

        void OnWaveStarted(int wave)
        {
            _wave = Mathf.Max(1, wave);
            bool wasDown = _down;
            ApplyWaveStats();
            if (wasDown) Respawn();
        }

        public override void SimTick(float dt)
        {
            var phase = Arena.Phase;
            if (_down)
            {
                if (Arena.SimTime >= _respawnAt) Respawn();
                return;
            }
            // knockback decays quickly
            if (_knock.sqrMagnitude > 0.01f)
            {
                Position = Arena.Geometry.ResolveCircle(Position + _knock * dt, Radius);
                _knock *= Mathf.Max(0f, 1f - 10f * dt);
            }
            var cfg = Arena.Config.Partner;
            var cmd = Brain != null ? Brain.Decide(this, dt) : default;
            Velocity = Vector2.ClampMagnitude(cmd.Move, 1f) * cfg.speed;   // the body owns the top speed, whatever the brain asks
            if (Velocity.sqrMagnitude > 1e-4f)
                Position = Arena.Geometry.ResolveCircle(Position + Velocity * dt, Radius);
            var aim = cmd.AimPoint - Position;
            if (aim.sqrMagnitude > 1e-4f) Facing = aim.normalized;
            else if (Velocity.sqrMagnitude > 1e-4f) Facing = Velocity.normalized;
            // never shoots in the intermission
            if (cmd.Fire && phase == RunPhase.Playing && Arena.SimTime >= _nextShot) Shoot(cmd.AimPoint);
        }

        void Shoot(Vector2 aimPoint)
        {
            var cfg = Arena.Config.Partner;
            _nextShot = Arena.SimTime + cfg.cooldown;
            float angle = SimMath.Angle(Position, aimPoint) + Arena.Rng.Range(-cfg.spread, cfg.spread);
            var go = new GameObject("PartnerBullet");
            go.transform.SetParent(Arena.transform, false);
            var b = go.AddComponent<PartnerProjectile>();
            b.Init(Arena, Position + SimMath.FromAngle(angle, Radius + 2f));
            b.Setup(angle, cfg.bulletSpeed, Damage, cfg.range);
            Arena.Roster.Add(b);
            Arena.Events.RaiseCue(Cue.PartnerShot, Position);
        }

        public override float TakeDamage(in DamageInfo hit)
        {
            if (!IsAlive || Invulnerable || Arena.Phase != RunPhase.Playing) return 0f;
            var from = hit.Attacker != null ? hit.Attacker.Position : Position - hit.Direction;
            return Hurt(hit.Amount, from, hit.Knockback > 0f) ? hit.Amount : 0f;
        }

        public override bool Hurt(float damage, Vector2 from, bool knockback)
        {
            if (_down || Arena.Phase != RunPhase.Playing || Invulnerable || damage <= 0f) return false;
            Hp -= damage;
            _invulnUntil = Arena.SimTime + Arena.Config.Partner.hurtInvuln;
            if (knockback)
            {
                var d = Position - from;
                _knock = (d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.right) * Arena.Config.Tuning.knockback;
            }
            if (Hp <= 0f) GoDown();
            return true;
        }

        public override void Heal(float amount) { if (!_down) Hp = Mathf.Min(MaxHp, Hp + amount); }

        void GoDown()
        {
            Hp = 0f; _down = true; Velocity = Vector2.zero; _knock = Vector2.zero;
            _respawnAt = Arena.SimTime + Arena.Config.Partner.respawnTime;
            Arena.Events.RaiseCue(Cue.PartnerDown, Position);
        }

        void Respawn()
        {
            _down = false;
            ApplyWaveStats();
            var cfg = Arena.Config.Partner;
            var playerBody = Arena.Get<IPlayerInfo>()?.Body;
            Vector2 at = playerBody != null
                ? playerBody.Position + Arena.Rng.OnUnitCircle() * cfg.followMin
                : Arena.Config.Arena.partnerSpawn;
            Position = Arena.Geometry.ResolveCircle(at, Radius);
            _invulnUntil = Arena.SimTime + cfg.hurtInvuln;
            Arena.Events.RaiseCue(Cue.PartnerRespawn, Position);
        }
    }
}
