using UnityEngine;
using AfterHour.Core;
using AfterHour.Boss;
using AfterHour.Partner;

namespace AfterHour.ML
{
    /// <summary>
    /// ML vampire: also the <see cref="IVampireBrain"/> of its body (plugged into VampireBody.Brain).
    /// Actions: 2 continuous (move) + 1 discrete (throw bottle). Until the first decision arrives
    /// (and in Heuristic mode) it behaves like the scripted brain it replaced.
    /// </summary>
    public sealed class VampireAgent : AfterHourAgent, IVampireBrain
    {
        public override AgentRole Role => AgentRole.Vampire;
        public IVampireBrain Fallback;
        VampireCommand _cmd;
        float _lastDist = -1f;

        protected override void Apply()
        {
            var body = Entity as HostileBody;
            if (body == null) return;
            // bottles only hurt the player: aim at him with the same small lead as the scripted thrower
            var hero = ArenaRef.Get<IPlayerInfo>()?.Body;
            var target = hero != null ? hero.Position + hero.Velocity * ArenaRef.Config.Enemies.bottleLead : body.Position;
            bool canThrow = body is AfterHour.Enemies.VampireBody vb && vb.CanThrow;
            var cmd = ActionDecoder.DecodeVampire(Cont, Disc, target, canThrow);
            _cmd.MoveDir = cmd.MoveDir; _cmd.SpeedMul = cmd.SpeedMul; _cmd.ThrowTarget = cmd.ThrowTarget;
            _cmd.Throw |= cmd.Throw;     // one-shot, consumed by Decide
        }

        /// <summary>"Throw" is only on offer while the body would really do it, so the network learns when, not how often.</summary>
        public override void WriteDiscreteActionMask(Unity.MLAgents.Actuators.IDiscreteActionMask mask)
        {
            if (!(Entity is AfterHour.Enemies.VampireBody vb) || !vb.CanThrow) mask.SetActionEnabled(0, 1, false);
        }

        protected override float Shaping()
        {
            var body = Entity as HostileBody;
            if (body == null) return 0f;
            float d = Vector2.Distance(body.Position, NearestHeroPoint(body.Position));
            float r = _lastDist >= 0f ? RewardSpec.Approach(_lastDist, d) : 0f;
            _lastDist = d;
            return r;
        }

        protected override void Encode(float[] c, int[] d)
        {
            if (Fallback == null || Entity == null) return;
            var cmd = Fallback.Decide((HostileBody)Entity, Time.fixedDeltaTime * MLContract.DecisionPeriod(Role));
            ActionDecoder.EncodeVampire(cmd, c, d);
        }

        public VampireCommand Decide(HostileBody body, float dt)
        {
            if (!HasAction) return Fallback != null ? Fallback.Decide(body, dt) : new VampireCommand { SpeedMul = 1f };
            var cmd = _cmd;
            _cmd.Throw = false;
            if (cmd.SpeedMul <= 0f) cmd.SpeedMul = 1f;
            return cmd;
        }
    }

    /// <summary>
    /// ML boss (<see cref="IBossBrain"/>): 2 continuous (move) + 1 discrete (attack choice 0..4:
    /// none, discs, scratch, bass, crowd). The body still enforces cooldowns and "busy".
    /// </summary>
    public sealed class BossAgent : AfterHourAgent, IBossBrain
    {
        public override AgentRole Role => AgentRole.Boss;
        public IBossBrain Fallback;
        BossCommand _cmd;

        protected override void Apply()
        {
            var b = Entity as BossBody;
            if (b == null) return;
            var target = NearestHeroPoint(b.Position);
            var cmd = ActionDecoder.DecodeBoss(Cont, Disc, target, ArenaRef.Config.Boss.wanderSpeed);
            _cmd.MoveDir = cmd.MoveDir; _cmd.Speed = cmd.Speed; _cmd.AttackTarget = cmd.AttackTarget;
            if (cmd.Attack != BossAttack.None) _cmd.Attack = cmd.Attack;   // one-shot, consumed by Decide
        }

        protected override void Encode(float[] c, int[] d)
        {
            if (Fallback == null || Entity == null) return;
            var cmd = Fallback.Decide((HostileBody)Entity, Time.fixedDeltaTime * MLContract.DecisionPeriod(Role));
            ActionDecoder.EncodeBoss(cmd, c, d);
        }

        public BossCommand Decide(HostileBody boss, float dt)
        {
            if (!HasAction) return Fallback != null ? Fallback.Decide(boss, dt) : default;
            var b = boss as BossBody;
            var cmd = _cmd;
            // keep the attack pending until the body can start it (not busy, cooldown over)
            if (b != null && (!b.Live || b.Busy || b.Dashing || ArenaRef.SimTime < b.AttackNotBefore)) cmd.Attack = BossAttack.None;
            else _cmd.Attack = BossAttack.None;
            return cmd;
        }
    }

    /// <summary>
    /// ML partner (<see cref="IPartnerBrain"/>): 2 move + 2 aim (continuous) + fire (discrete).
    /// </summary>
    public sealed class PartnerAgent : AfterHourAgent, IPartnerBrain
    {
        public override AgentRole Role => AgentRole.Partner;
        public IPartnerBrain Fallback;
        protected override object FallbackBrain => Fallback;
        PartnerCommand _cmd;

        protected override void Apply()
        {
            var h = Entity as HeroBody;
            if (h == null) return;
            _cmd = ActionDecoder.DecodePartner(Cont, Disc, h.Position, h.Facing);
        }

        /// <summary>
        /// Partner v10: rewarded for standing where the scripted partner would (PartnerLogic.FollowPoint: ~50 px behind the
        /// player, away from the vampire closest to him). v8 used a plain distance band (PartnerProximity).
        /// </summary>
        protected override float Shaping()
        {
            var h = Entity as HeroBody; var info = ArenaRef.Get<IPlayerInfo>(); var p = info?.Body;
            if (h == null || p == null || !p.IsAlive || (h is PartnerBody down && down.IsDown)) return 0f;
            // orders (2026-12-24): hold = stay on the spot, focus = the damage bonus of RewardTracker pays, no position reward
            if (info.PartnerOrder == PartnerOrder.Hold && h is PartnerBody pb)
                return RewardSpec.PartnerHold(Vector2.Distance(h.Position, pb.HoldPoint));
            if (info.PartnerOrder == PartnerOrder.Focus && info.FocusTarget != null) return 0f;
            bool hasThreat = false; Vector2 threat = Vector2.zero; float best = float.MaxValue;
            var vs = ArenaRef.Roster.Of(EntityKind.Vampire);
            for (int i = 0; i < vs.Count; i++)
            {
                if (!(vs[i] is HostileBody v) || !v.IsAlive) continue;
                float sq = (v.Position - p.Position).sqrMagnitude;
                if (sq < best) { best = sq; threat = v.Position; hasThreat = true; }
            }
            var cfg = ArenaRef.Config.Partner;
            var goal = AfterHour.Partner.PartnerLogic.FollowPoint(p.Position, h.Position, hasThreat, threat, cfg.followMin, cfg.followMax);
            return RewardSpec.PartnerPosition(Vector2.Distance(h.Position, goal));
        }

        protected override void Encode(float[] c, int[] d)
        {
            if (Fallback == null || Entity == null) return;
            var cmd = Fallback.Decide((HeroBody)Entity, Time.fixedDeltaTime * MLContract.DecisionPeriod(Role));
            ActionDecoder.EncodePartner(cmd, Entity.Position, c, d);
        }

        public PartnerCommand Decide(HeroBody partner, float dt)
        {
            if (!HasAction) return Fallback != null ? Fallback.Decide(partner, dt) : default;
            return _cmd;
        }
    }

    /// <summary>
    /// ML player (<see cref="IPlayerBrain"/>): 2 move + 2 aim (continuous), fire/space/q/swap (4 binary
    /// discrete branches). Menus (level-up, shop, chest) are still decided by BotRunDecider.
    /// </summary>
    public sealed class PlayerAgent : AfterHourAgent, IPlayerBrain
    {
        public override AgentRole Role => AgentRole.Player;
        public IPlayerBrain Fallback;
        protected override object FallbackBrain => Fallback;
        /// <summary>
        /// Play recording in the real game: the human (Fallback = HumanInputBrain) keeps full control; the agent only
        /// remembers what the human did and hands it to the DemonstrationRecorder as its "heuristic" action.
        /// </summary>
        public bool ObserveOnly;
        PlayerCommand _cmd, _seen;

        protected override void Apply()
        {
            if (ObserveOnly) return;
            var h = Entity as HeroBody;
            if (h == null) return;
            var cmd = ActionDecoder.DecodePlayer(Cont, Disc, h.Position, h.Facing);
            _cmd.Move = cmd.Move; _cmd.AimPoint = cmd.AimPoint; _cmd.Fire = cmd.Fire;
            _cmd.Space |= cmd.Space; _cmd.Q |= cmd.Q; _cmd.SwapWeapon |= cmd.SwapWeapon;   // one-shots, consumed by Decide
        }

        protected override void Encode(float[] c, int[] d)
        {
            if (Entity == null) return;
            if (ObserveOnly)
            {
                ActionDecoder.EncodePlayer(_seen, Entity.Position, c, d);
                _seen.Space = _seen.Q = _seen.SwapWeapon = false;   // one-shots counted once
                return;
            }
            if (Fallback == null) return;
            var cmd = Fallback.Decide((HeroBody)Entity, Time.fixedDeltaTime * MLContract.DecisionPeriod(Role));
            ActionDecoder.EncodePlayer(cmd, Entity.Position, c, d);
        }

        public PlayerCommand Decide(HeroBody body, float dt)
        {
            if (ObserveOnly)
            {
                var human = Fallback != null ? Fallback.Decide(body, dt) : new PlayerCommand { AimPoint = body.Position + body.Facing * 50f };
                _seen.Move = human.Move; _seen.AimPoint = human.AimPoint; _seen.Fire = human.Fire;
                _seen.Space |= human.Space; _seen.Q |= human.Q; _seen.SwapWeapon |= human.SwapWeapon;
                return human;
            }
            if (ArenaRef == null || ArenaRef.Phase != RunPhase.Playing)
                return new PlayerCommand { AimPoint = body.Position + body.Facing * 50f };
            if (!HasAction) return Fallback != null ? Fallback.Decide(body, dt) : new PlayerCommand { AimPoint = body.Position + body.Facing * 50f };
            var cmd = _cmd;
            _cmd.Space = _cmd.Q = _cmd.SwapWeapon = false;
            return cmd;
        }
    }
}
