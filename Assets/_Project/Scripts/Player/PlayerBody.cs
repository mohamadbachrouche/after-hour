using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// The player hero: executes the <see cref="PlayerCommand"/> of its brain with the rules of the
    /// web game (movement, dash, knockback, damage intake, weapons, abilities, timed item effects).
    /// Split into partial files: Weapons, Abilities, Effects. Also implements <see cref="IPlayerInfo"/>
    /// so HUD, combat, partner and ML read player state through one interface.
    /// Sim position = body centre (the original's foot offsets are dropped).
    /// </summary>
    public sealed partial class PlayerBody : HeroBody, IPlayerInfo
    {
        public override EntityKind Kind => EntityKind.Player;
        public override string VisualKey => "player";
        public override Color VisualColor => Hidden ? new Color(1f, 1f, 1f, 0.35f) : Color.white;

        /// <summary>Decision maker (HumanInputBrain, BotPlayerBrain, ML...). Defaults to a bot.</summary>
        public IPlayerBrain Brain;

        PlayerCommand _cmd;
        PartnerOrder _order = PartnerOrder.Follow;
        HostileBody _focus;
        float _hurtUntil, _knockUntil, _shadowUntil, _speedBuffUntil, _batsUntil, _ultUntil;
        Vector2 _knockVel, _dashDir = Vector2.right, _decoy;

        GameConfig Cfg => Arena.Config;
        TuningConfig Tun => Arena.Config.Tuning;
        PlayerStats Stats => Arena.Run.Stats;
        float Now => Arena.SimTime;

        // ---------------------------------------------------------------- IPlayerInfo
        public HeroBody Body => this;
        public bool UsingKatana { get; private set; }
        public float UltPoints => Arena.Run.UltPoints;
        public Vector2 AimPoint => _cmd.AimPoint;
        public PartnerOrder PartnerOrder => _order;
        public HostileBody FocusTarget => _focus != null && _focus.IsAlive ? _focus : null;

        // ---------------------------------------------------------------- HeroBody
        public override bool Invulnerable => Now < _dashUntil || Now < _ultUntil || Now < _batsUntil || _surfActive;
        public override bool Hidden => Now < _shadowUntil;
        public override Vector2 DecoyPosition => _decoy;
        public override bool Untouchable => _surfActive;

        public override void Init(Arena arena, Vector2 pos)
        {
            base.Init(arena, pos);
            Radius = arena.Config.Tuning.playerRadius;
            ResetRunState();
            MaxHp = Stats.maxHp; Hp = MaxHp;
            _decoy = pos;
        }

        /// <summary>Puts all per-run player state back to a fresh run (weapon, cooldowns, effects).</summary>
        public void ResetRunState()
        {
            UsingKatana = false; _nextShot = _nextWaveShot = _nextSwitch = 0f; _leftHand = true; _swingCount = 0; _volley = 0;
            System.Array.Clear(_dashReady, 0, _dashReady.Length); _strobeSlowUntil = 0f; _dashUntil = 0f; _wasDashing = false;
            _spaceReady = _qReady = 0f; _batsUntil = _ultUntil = _shadowUntil = _speedBuffUntil = 0f;
            _hurtUntil = _knockUntil = 0f; _surfActive = false; VisualHeight = 0f;
            _order = PartnerOrder.Follow; _focus = null;
            _kingRed = true;
            (Brain as IRunResettable)?.ResetForRun();
            ResetForWave();
        }

        // ---------------------------------------------------------------- tick
        public override void SimTick(float dt)
        {
            var a = Arena;
            float now = a.SimTime;
            var st = Stats;
            MaxHp = st.maxHp;
            if (Hp > MaxHp) Hp = MaxHp;
            if (Hp <= 0f) return;
            if (Brain == null) Brain = new BotPlayerBrain();
            _cmd = Brain.Decide(this, dt);
            var toAim = _cmd.AimPoint - Position;
            if (toAim.sqrMagnitude > 0.01f) Facing = toAim.normalized;
            bool playing = a.Phase == RunPhase.Playing;

            if (_cmd.Order != PartnerOrder.None) GiveOrder(_cmd.Order);
            if (playing)
            {
                if (_cmd.Space) UseSpace(now, _cmd.Move);
                if (_cmd.Q) UseQ(now);
                if (_cmd.SwapWeapon) SwitchWeapon(false);
            }
            if (_surfActive) { UpdateSurf(now); return; }
            if (_batsUntil > 0f && now >= _batsUntil) _batsUntil = 0f;

            bool dashing = now < _dashUntil;
            if (_wasDashing && !dashing) OnDashEnd(now);
            _wasDashing = dashing;
            if (dashing)
            {
                Velocity = _dashDir * Tun.dashSpeed;
                if (st.dashCut) DashCut();
            }
            else if (now < _knockUntil) Velocity = _knockVel;
            else
            {
                float speed = PlayerMath.MoveSpeed(Tun.playerSpeed, st.speed, st.danceKing && !_kingRed && playing,
                    now < _speedBuffUntil, Tun.bloodMoonSpeed, PopMul(now), now < _batsUntil, Cfg.Abilities.batsSpeedMul, Tun.danceKingMul);
                var mv = Vector2.ClampMagnitude(_cmd.Move, 1f);
                Velocity = mv.sqrMagnitude > 0f ? mv.normalized * speed : Vector2.zero;
                if (now < _batsUntil) BatBite();
            }
            Position = a.Geometry.ResolveCircle(Position + Velocity * dt, Radius);

            if (playing) UpdateTimedEffects(now);
            if (!playing) return;

            if (_cmd.Fire) Attack(now);
            if (_cmd.AltFire) FireWaveShot(now);
        }

        // ---------------------------------------------------------------- orders
        void GiveOrder(PartnerOrder o)
        {
            _order = o;
            if (o == PartnerOrder.Focus)
            {
                var t = Arena.Roster.ClosestHostile(_cmd.AimPoint, 40f);
                _focus = t as HostileBody;
            }
            Arena.Events.RaisePartnerOrder(o);
        }

        // ---------------------------------------------------------------- damage intake (hurtPlayer)
        public override float TakeDamage(in DamageInfo hit)
        {
            float before = Hp;
            Hurt(hit.Amount, Position - hit.Direction, hit.Knockback > 0f);
            return before - Hp;
        }

        public override bool Hurt(float damage, Vector2 from, bool knockback)
        {
            var a = Arena;
            float now = a.SimTime;
            if (a.Phase != RunPhase.Playing || Hp <= 0f) return false;
            if (Invulnerable || now < _hurtUntil) return false;   // Darkroom (Hidden) only stops contact – callers check it, like the original
            var st = Stats; var t = Tun;
            if (a.Rng.Chance(st.dodge))
            {
                _hurtUntil = now + t.dodgeInvuln;
                a.Events.RaiseMessage("float.dodge");
                return false;
            }
            if (st.awareness && _shieldReady)
            {
                _shieldReady = false;
                _hurtUntil = now + t.blockInvuln;
                a.Events.RaiseMessage("float.block");
                return false;
            }
            bool still = st.standArmor > 0f && Velocity.magnitude < t.standStillSpeed;
            int dmg = StatsCalculator.PlayerDamageTaken(damage, st.armor + (still ? st.standArmor : 0f), t.armourHalfAt);
            Hp = Mathf.Max(0f, Hp - dmg);
            a.Run.DamageTaken += dmg;
            _hurtUntil = now + t.hurtInvuln;
            a.Events.RaiseDamage(this, DamageInfo.Simple(dmg, DamageSource.Enemy), dmg);
            bool secondLifeComing = Hp <= 0f && st.secondLife && !a.Run.UsedSecondLife;
            if (!secondLifeComing) a.Events.RaiseCue(Cue.PlayerHurt, Position);
            a.Events.RaiseShake(0.006f, 0.12f);
            if (knockback)
            {
                var d = Position - from;
                float ang = d.sqrMagnitude > 1e-6f ? Mathf.Atan2(d.y, d.x) : 0f;
                _knockVel = SimMath.FromAngle(ang, t.playerKnockSpeed);
                _knockUntil = now + t.playerKnockTime;
            }
            if (Hp <= 0f && st.unbreakable && !_unbreakUsed)
            {
                _unbreakUsed = true;
                Hp = 1f;
                _hurtUntil = now + t.unbreakableInvuln;
                a.Events.RaiseMessage("float.unbreakable");
                a.Events.RaiseStateFx(this, "unbreakable", t.unbreakableInvuln);   // presentation only
                a.Events.RaiseCue(Cue.SecondLife, Position);
                return true;
            }
            if (Hp <= 0f)
            {
                if (st.secondLife && !a.Run.UsedSecondLife)
                {
                    a.Run.UsedSecondLife = true;
                    Hp = Mathf.Ceil(MaxHp / 2f);
                    _hurtUntil = now + t.secondLifeInvuln;
                    a.Events.RaiseMessage("float.secondLife");
                    a.Events.RaiseCue(Cue.SecondLife, Position);   // presentation/audio only
                    a.Get<ICombat>()?.Blast(Position, t.secondLifeBlastRadius, t.secondLifeBlastDamage, 0.36f, false, HitKind.Blast);
                }
                else
                {
                    a.Events.RaiseCue(Cue.PlayerDeath, Position);
                    a.Get<IRunFlow>()?.GameOver();
                }
            }
            return true;
        }

        public override void Heal(float amount)
        {
            if (Hp >= MaxHp || Hp <= 0f) return;
            Hp = Mathf.Min(MaxHp, Hp + amount);
        }

        // ---------------------------------------------------------------- IPlayerInfo events
        public void OnKill(HostileBody victim)
        {
            if (Stats.bloodMoon) _speedBuffUntil = Now + Tun.bloodMoonTime;
        }

        /// <summary>Ult charge (addUlt): points x (1 + ultGain), capped at the cost.</summary>
        public void AddUlt(float points)
        {
            var run = Arena.Run;
            float cost = Stats.ultCost, before = run.UltPoints;
            run.UltPoints = Mathf.Min(cost, before + points * (1f + Stats.ultGain));
            if (run.AbilityQ == "ult" && before < cost && run.UltPoints >= cost)
                { Arena.Events.RaiseMessage("float.ultReady"); Arena.Events.RaiseCue(Cue.UltReady, Position); }
        }

        /// <summary>Wave start: reset timed item effects, shield flags and floor shards.</summary>
        public void ResetAbilityCooldown(string slot)
        {
            if (slot == "q") _qReady = 0f; else _spaceReady = 0f;
        }

        public void ResetForWave()
        {
            _dropBassAt = _strobeAt = _kingAt = _discoAt = _fogAt = _shardAt = _poppersAt = _poppersUntil = _laserAt = 0f;
            _shieldReady = true; _unbreakUsed = false;
            ClearShards();
        }

        /// <summary>Teleports to a spot and optionally heals fully (new run / loaded run).</summary>
        public void Reposition(Vector2 pos, bool fullHeal)
        {
            Position = pos; Velocity = Vector2.zero; _decoy = pos;
            _surfActive = false; VisualHeight = 0f;
            _dashUntil = _batsUntil = _ultUntil = _shadowUntil = _knockUntil = 0f;
            if (fullHeal) { MaxHp = Stats.maxHp; Hp = MaxHp; }
            SyncTransform(1f);
        }
    }
}
