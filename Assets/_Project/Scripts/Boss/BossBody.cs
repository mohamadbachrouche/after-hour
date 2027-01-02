using System;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Waves;

namespace AfterHour.Boss
{
    /// <summary>Lifecycle of the fighting boss body.</summary>
    public enum BossMode { Jumping, Fighting, Leaving, Statue }

    /// <summary>
    /// The boss "Count 909" while he is fighting: HP, contact damage, movement and the execution
    /// of the attacks (discs, scratch dash, bass drop, crowd call) that his <see cref="IBossBrain"/> chooses.
    /// Damage arrives through ICombat.DamageHostile (which does not kill bosses), so this body checks
    /// for HP 0 itself and tells the <see cref="BossDirector"/> via <see cref="Defeated"/>.
    /// </summary>
    public sealed class BossBody : HostileBody
    {
        const float ContactPad = 0f;

        public IBossBrain Brain;
        public BossMode Mode = BossMode.Jumping;
        public bool Invulnerable = true, Busy = true, Dashing;
        public int Fight, Wave;
        /// <summary>Boss damage multiplier of this fight (fight table x endless cycles).</summary>
        public float DmgMul = 1f;
        /// <summary>The brain may not start an attack before this sim time.</summary>
        public float AttackNotBefore;
        public Vector2 DashDir;
        /// <summary>Raised once when HP reaches 0.</summary>
        public event Action<BossBody> Defeated;

        bool _defeated;
        struct Tween { public bool Active; public Vector2 From, To; public float T0, Delay, Dur, Arc; public bool EaseIn; public Action Done; }
        Tween _tw;

        public override EntityKind Kind => EntityKind.Boss;
        public override bool IsBoss => true;
        public override bool KnockImmune => true;
        public override bool Targetable => IsAlive && Mode == BossMode.Fighting && !Invulnerable;
        public override string VisualKey => "boss";
        public float HpFraction => MaxHp > 0f ? Mathf.Clamp01(Hp / MaxHp) : 0f;
        public bool Live => Mode == BossMode.Fighting && !_defeated;
        public override float ContactDamage => SimMath.Round((Dashing ? Arena.Config.Boss.scratch : Arena.Config.Boss.contact) * DmgMul);

        BossConfig Cfg => Arena.Config.Boss;

        /// <summary>Creates a boss body for a wave (not yet jumping) and adds it to the roster.</summary>
        public static BossBody Spawn(Arena arena, Vector2 pos, int wave)
        {
            var go = new GameObject("Boss");
            go.transform.SetParent(arena.transform, false);
            var b = go.AddComponent<BossBody>();
            b.Init(arena, pos);
            var c = arena.Config.Boss;
            int bossEvery = arena.Config.Waves.bossEvery;
            b.Wave = wave;
            b.Fight = BossMath.FightIndex(wave, bossEvery);
            b.DmgMul = BossMath.DmgMul(c, wave, bossEvery) * arena.Config.Waves.DangerDamage(wave);
            b.MaxHp = b.Hp = SimMath.Round(BossMath.MaxHp(c, wave, bossEvery) * arena.Config.Waves.DangerHp(wave));
            b.Radius = c.radius;
            arena.Roster.Add(b);
            return b;
        }

        // ------------------------------------------------------------------ damage
        public override float TakeDamage(in DamageInfo hit)
        {
            if (!Targetable) return 0f;
            float applied = base.TakeDamage(hit);
            if (Hp <= 0f && !_defeated)
            {
                Hp = 0f; _defeated = true; Mode = BossMode.Leaving; Invulnerable = true; Busy = true; Dashing = false;
                Defeated?.Invoke(this);
            }
            return applied;
        }

        // ------------------------------------------------------------------ movement tweens (jump, flee)
        /// <summary>Moves the body to a point over time (jump arcs and the run to the coffin); no AI meanwhile.</summary>
        public void StartTween(Vector2 to, float delay, float duration, float arc, bool easeIn, Action done)
        {
            _tw = new Tween { Active = true, From = Position, To = to, T0 = Arena.SimTime, Delay = delay, Dur = Mathf.Max(0.01f, duration), Arc = arc, EaseIn = easeIn, Done = done };
        }

        public void StartJump(Vector2 to, float delay, float duration, Action done) => StartTween(to, delay, duration, Arena.Config.Boss.jumpArc, false, done);

        public void CancelTween() { _tw.Active = false; _tw.Done = null; VisualHeight = 0f; }

        void TickTween(float now)
        {
            float t = (now - _tw.T0 - _tw.Delay) / _tw.Dur;
            if (t < 0f) return;
            float k = Mathf.Clamp01(t);
            float e = _tw.EaseIn ? k * k : 0.5f - 0.5f * Mathf.Cos(Mathf.PI * k);
            Position = Vector2.Lerp(_tw.From, _tw.To, e);
            VisualHeight = Mathf.Sin(Mathf.PI * e) * _tw.Arc * Arena.WorldScale;
            if (k < 1f) return;
            _tw.Active = false; VisualHeight = 0f;
            var d = _tw.Done; _tw.Done = null;
            d?.Invoke();
        }

        // ------------------------------------------------------------------ simulation
        public override void SimTick(float dt)
        {
            float now = Arena.SimTime;
            if (_tw.Active) { TickTween(now); return; }
            if (!Live) return;
            ContactCheck();
            var cmd = Brain != null ? Brain.Decide(this, dt) : default;
            if (Dashing) { Step(DashDir * Cfg.scratchSpeed, dt); return; }
            if (Busy) return;
            if (cmd.MoveDir.sqrMagnitude > 1e-6f)
            {
                var dir = cmd.MoveDir.normalized;
                Facing = dir;
                Step(dir * cmd.Speed, dt);
            }
            if (cmd.Attack != BossAttack.None) StartAttack(cmd.Attack, cmd.AttackTarget);
        }

        void Step(Vector2 v, float dt) => Position = Arena.Geometry.ResolveCircle(Position + v * dt, Radius);

        void ContactCheck()
        {
            if (Invulnerable) return;
            var p = Arena.Roster.Player as HeroBody;
            if (p == null || !p.IsAlive || p.Hidden || p.Untouchable) return;
            if (Vector2.Distance(p.Position, Position) > Radius + p.Radius + ContactPad) return;
            Arena.Get<ICombat>()?.HurtPlayer(ContactDamage, false, Position);
        }

        // ------------------------------------------------------------------ attacks
        void StartAttack(BossAttack a, Vector2 target)
        {
            switch (a)
            {
                case BossAttack.Discs: DoDiscs(target); break;
                case BossAttack.Scratch: DoScratch(target); break;
                case BossAttack.Bass: DoBass(); break;
                case BossAttack.Crowd: DoCrowd(); break;
            }
        }

        void After(float delay, Action act) => Arena.Scheduler.After(delay, act, SchedTag.Boss);

        void DoDiscs(Vector2 target)
        {
            var c = Cfg;
            Arena.Events.RaiseCue(Cue.BossDisc, Position);
            float baseA = SimMath.Angle(Position, target);
            var style = (DiscStyle)Arena.Rng.Range(0, 4);
            int n = BossMath.DiscCount(c, style, Fight);
            float spread = BossMath.DiscSpread(c, style), sp = BossMath.DiscSpeed(c, style);
            float dmg = SimMath.Round(c.disc * DmgMul);
            for (int k = 0; k < n; k++)
            {
                float ang = baseA + (k - (n - 1) / 2f) * spread;
                var go = new GameObject("BossDisc");
                go.transform.SetParent(Arena.transform, false);
                var d = go.AddComponent<DiscProjectile>();
                d.Init(Arena, Position + new Vector2(14f, -6f));
                d.Setup(this, SimMath.FromAngle(ang, sp), BossMath.DiscOut(c, style, k), dmg);
                Arena.Roster.Add(d);
            }
        }

        void DoScratch(Vector2 target)
        {
            var c = Cfg;
            Busy = true;
            DashDir = SimMath.FromAngle(SimMath.Angle(Position, target));
            float time = BossMath.ScratchTime(c, Fight);
            var from = Position + new Vector2(0, 10);
            Arena.Events.RaiseAttackFx("scratch_line", from, from + DashDir * (c.scratchSpeed * time));
            After(c.scratchTelegraph, () =>
            {
                if (!Live) return;
                Dashing = true;
                Arena.Events.RaiseCue(Cue.BossScratch, Position);
                After(time, () => { if (!Live) return; Dashing = false; Busy = false; });
            });
        }

        void DoBass()
        {
            var c = Cfg;
            Busy = true;
            Arena.Events.RaiseCue(Cue.BossBass, Position);
            var centre = Position + new Vector2(0, 24);
            Arena.Events.RaiseAttackFx("bass_warn", centre, centre);
            After(c.bassTelegraph, () =>
            {
                if (!Live) return;
                Busy = false;
                Arena.Events.RaiseShake(0.012f, 0.3f);
                SpawnRing(centre);
                if (Fight >= 3) After(c.bassSecondRingDelay, () => { if (Live) SpawnRing(centre); });
            });
        }

        void SpawnRing(Vector2 centre)
        {
            var go = new GameObject("BassRing");
            go.transform.SetParent(Arena.transform, false);
            var r = go.AddComponent<BassRing>();
            r.Init(Arena, centre);
            r.Setup(SimMath.Round(Cfg.bass * DmgMul));
            Arena.Roster.Add(r);
        }

        void DoCrowd()
        {
            var exits = Arena.Config.Arena.exits;
            int n = Cfg.crowdBase + Fight;
            Arena.Events.RaiseMessage("boss.crowd");
            Arena.Events.RaiseCue(Cue.BossCrowd, Position);
            foreach (var exit in exits)
            {
                var e = exit;
                Arena.Events.RaiseAttackFx("exit_flash", e, e);
                After(1f, () =>
                {
                    if (!Live || Arena.Phase != RunPhase.Playing) return;
                    var f = Arena.Get<IVampireFactory>();
                    if (f == null) return;
                    for (int k = 0; k < n; k++)
                        f.SpawnVampire(CrowdType(), e + new Vector2(Arena.Rng.Range(-14f, 14f), Arena.Rng.Range(-4f, 4f)), VampireSpawnOptions.Default);
                });
            }
        }

        /// <summary>A random type unlocked in this wave, like the regular spawns (pickType of the original).</summary>
        string CrowdType()
        {
            var cfg = Arena.Config; int wave = Arena.Run.Wave;
            return cfg.Enemies.types[SpawnRoller.PickType(cfg, wave, WaveMath.ActiveEvents(cfg.Waves, wave), Arena.Rng)].id;
        }
    }
}
