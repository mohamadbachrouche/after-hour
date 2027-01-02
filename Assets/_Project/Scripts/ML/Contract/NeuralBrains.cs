using System;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Enemies;
using AfterHour.Partner;

namespace AfterHour.ML
{
    /// <summary>
    /// A vampire driven by the trained team network. Decides every <see cref="MLContract.DecisionPeriod"/> ticks and keeps the
    /// direction in between; the body still applies all rules (cooldown, attack slots, speed).
    /// </summary>
    public sealed class NeuralVampireBrain : IVampireBrain
    {
        readonly Arena _a; readonly PolicyNet _net;
        readonly ObservationBuilder _obs = new ObservationBuilder(AgentRole.Vampire);
        readonly float[] _in = new float[MLContract.VampireObs], _c = new float[MLContract.VampireContinuous];
        readonly int[] _d = new int[1];
        VampireCommand _cmd; int _wait;

        public NeuralVampireBrain(Arena arena, PolicyNet net) { _a = arena; _net = net; }

        public VampireCommand Decide(HostileBody body, float dt)
        {
            _cmd.Throw = false;   // a throw is asked for once per decision
            if (--_wait > 0) return _cmd;
            _wait = MLContract.DecisionPeriod(AgentRole.Vampire);
            bool canThrow = body is VampireBody v && v.CanThrow;
            _obs.Build(_a, body, _in);
            _net.Decide(_in, _c, out _d[0], canThrow);
            var hero = _a.Get<IPlayerInfo>()?.Body;
            var target = hero != null ? hero.Position + hero.Velocity * _a.Config.Enemies.bottleLead : body.Position;
            _cmd = ActionDecoder.DecodeVampire(_c, _d, target, canThrow);
            return _cmd;
        }
    }

    /// <summary>The AI partner driven by its trained network (follows the F/G/H orders, which are part of its inputs).</summary>
    public sealed class NeuralPartnerBrain : IPartnerBrain, IRunResettable, IDisposable
    {
        /// <summary>The scripted brain this one replaced (put back when the setting is switched off).</summary>
        public readonly IPartnerBrain Scripted;
        readonly Arena _a; readonly PolicyNet _net;
        readonly ObservationBuilder _obs = new ObservationBuilder(AgentRole.Partner);
        readonly float[] _in = new float[MLContract.PartnerObs], _c = new float[MLContract.PartnerContinuous];
        readonly int[] _d = new int[1];
        PartnerCommand _cmd; int _wait;

        public NeuralPartnerBrain(Arena arena, PolicyNet net, IPartnerBrain scripted) { _a = arena; _net = net; Scripted = scripted; }

        public PartnerCommand Decide(HeroBody partner, float dt)
        {
            if (--_wait > 0) return _cmd;
            _wait = MLContract.DecisionPeriod(AgentRole.Partner);
            _obs.Build(_a, partner, _in);
            _net.Decide(_in, _c, out _d[0]);
            _cmd = ActionDecoder.DecodePartner(_c, _d, partner.Position, partner.Facing);
            return _cmd;
        }

        public void ResetForRun() { _wait = 0; _cmd = default; (Scripted as IRunResettable)?.ResetForRun(); }
        public void Dispose() => (Scripted as IDisposable)?.Dispose();
    }

    /// <summary>
    /// Gives the vampires and the partner of an arena their trained networks. In the real game (arena under GameRoot) the
    /// settings "AI vampires" / "AI partner" decide at every run start; in a training/evaluation arena the
    /// <c>-afterhourInfer</c> roles do. Bare test arenas stay scripted.
    /// </summary>
    public sealed class NeuralBrainSystem : IArenaSystem
    {
        readonly Arena _a; readonly Func<AgentRole, bool> _wanted;
        readonly PolicyNet _vampire, _partner;
        readonly NeuralVampireTeam _team;      // plays the vampires when its network is there, otherwise NeuralVampireBrain
        bool _vampiresOn, _partnerOn;

        public int Order => 1001;

        public NeuralBrainSystem(Arena arena, Func<AgentRole, bool> wanted, string folder = null)
        {
            _a = arena; _wanted = wanted;
            _vampire = PolicyNet.Load(AgentRole.Vampire, folder); _partner = PolicyNet.Load(AgentRole.Partner, folder);
            var team = NeuralVampireTeam.LoadNet(folder);
            if (team != null) { _team = new NeuralVampireTeam(arena, team); arena.Register(_team); }
            ReadSettings();
            arena.Events.EntitySpawned += OnSpawned;
            arena.Events.PhaseChanged += OnPhase;
        }

        void ReadSettings()
        {
            _vampiresOn = (_team != null || _vampire != null) && _wanted(AgentRole.Vampire);
            _a.Config.Waves.NetworkVampires = _vampiresOn && _team != null;      // they need other danger values for the same death rate
            _partnerOn = _partner != null && _wanted(AgentRole.Partner);
            SyncPartner();
            // builds say who is playing (a silent fallback to the scripts must not go unnoticed); tests fail on unexpected logs
            if (!Application.isEditor && _a.GetComponent<TrainingArena>() == null)
                Debug.Log($"[AfterHour] Brains: vampires={(_vampiresOn ? "neural" : "scripted")} partner={(_partnerOn ? "neural" : "scripted")}");
        }

        void OnPhase(RunPhase from, RunPhase to)
        {
            if (RunPhases.StartsRun(from, to)) ReadSettings();
        }

        void OnSpawned(SimEntity e)
        {
            if (!_vampiresOn || !(e is VampireBody v) || !(v.Brain is ScriptedVampireBrain)) return;
            if (_team != null) _team.Join(v);
            else v.Brain = new NeuralVampireBrain(_a, _vampire);
        }

        public void SimTick(float dt) => SyncPartner();

        void SyncPartner()
        {
            var list = _a.Roster.Of(EntityKind.Partner);
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is PartnerBody p)) continue;
                if (_partnerOn && p.Brain is ScriptedPartnerBrain s) p.Brain = new NeuralPartnerBrain(_a, _partner, s);
                else if (!_partnerOn && p.Brain is NeuralPartnerBrain n) p.Brain = n.Scripted;
            }
        }

        [ArenaInstaller(95)]
        static void Install(Arena arena)
        {
            var cfg = arena.GetComponent<TrainingConfig>();
            if (arena.GetComponent<TrainingArena>() != null)
            {
                if (cfg != null && cfg.UseMl) arena.Register(new NeuralBrainSystem(arena, cfg.PlaysNatively, cfg.PolicyDir));
            }
            else if (arena.GetComponentInParent<AfterHour.UI.GameRoot>() != null)
                arena.Register(new NeuralBrainSystem(arena, r => r == AgentRole.Vampire ? AfterHour.UI.Settings.AiVampires : AfterHour.UI.Settings.AiPartner));
        }
    }
}
