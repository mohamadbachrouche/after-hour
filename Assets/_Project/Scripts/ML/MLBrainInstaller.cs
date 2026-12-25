using System.Collections.Generic;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.InferenceEngine;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Boss;
using AfterHour.Enemies;
using AfterHour.Partner;
using AfterHour.Player;

namespace AfterHour.ML
{
    /// <summary>
    /// Swaps the brains of spawned entities for ML agents when the arena's <see cref="TrainingConfig"/>
    /// says so (UseMl). It listens to <c>Events.EntitySpawned</c> and also re-checks the boss and partner
    /// every tick, because their directors assign the scripted brain after the entity was announced.
    /// The replaced scripted brain stays as the agent's fallback and as its heuristic.
    /// All vampire agents of the arena form one MA-POCA team (<see cref="SimpleMultiAgentGroup"/>): the team
    /// reward (hero damage, cleared waves, player died) is added once for the group, and the group ends the
    /// episode for every member together.
    /// </summary>
    public sealed class MLBrainSwapper : IArenaSystem
    {
        readonly Arena _a;
        readonly TrainingArena _training;
        readonly TrainingConfig _cfg;
        readonly MLModels _models;
        readonly List<VampireAgent> _vampires = new List<VampireAgent>();
        readonly SimpleMultiAgentGroup _vampireTeam;
        readonly VampireTeamReward _teamReward;

        readonly Dictionary<AgentRole, TeacherLog> _teachers = new Dictionary<AgentRole, TeacherLog>();

        public int Order => 1000;

        public MLBrainSwapper(Arena arena, TrainingArena training, TrainingConfig cfg)
        {
            _a = arena; _training = training; _cfg = cfg;
            _models = Resources.Load<MLModels>("ML/MLModels");
            if (cfg.MlVampires || cfg.GameMode)
            {
                _vampireTeam = new SimpleMultiAgentGroup();
                _teamReward = new VampireTeamReward(arena);
                if (training != null) training.EpisodeEnded += EndTeamEpisode;
            }
            if (cfg.GameMode) { ApplyGameSettings(); arena.Events.PhaseChanged += OnGamePhase; }
            arena.Events.EntitySpawned += TrySwap;
            foreach (var kind in new[] { EntityKind.Player, EntityKind.Partner, EntityKind.Vampire, EntityKind.Boss })
            {
                var list = arena.Roster.Of(kind);
                for (int i = 0; i < list.Count; i++) TrySwap(list[i]);
            }
        }

        // ------------------------------------------------------------------ game mode (AI build of the real game)

        /// <summary>Reads the AI settings (Settings.AiVampires / AiPartner / RecordPlay / PlayProfile) into the config.</summary>
        void ApplyGameSettings()
        {
            _cfg.UseMl = true;
            _cfg.MlVampires = AfterHour.UI.Settings.AiVampires && _models != null && _models.Vampire != null;
            _cfg.MlPartner = AfterHour.UI.Settings.AiPartner && _models != null && _models.Partner != null;
            _cfg.MlPlayer = AfterHour.UI.Settings.RecordPlay;
            _cfg.MlBoss = false;
            _cfg.RecordDemosDir = _cfg.MlPlayer
                ? System.IO.Path.Combine(Application.persistentDataPath, "demos", AfterHour.UI.Settings.PlayProfile)
                : null;
            if (!Application.isEditor)   // builds only: tests treat unexpected logs as failures
            Debug.Log($"[AfterHour] AI settings: vampires={_cfg.MlVampires} partner={_cfg.MlPartner} record={_cfg.MlPlayer}" +
                      (_cfg.MlPlayer ? " -> " + _cfg.RecordDemosDir : "") + $" (models: {(_models != null)})");
        }

        /// <summary>New run in the game: apply the settings, release or take over the partner/player brain, cut the recording.</summary>
        void OnGamePhase(RunPhase from, RunPhase to)
        {
            if (to != RunPhase.Playing || (from != RunPhase.Title && from != RunPhase.GameOver && from != RunPhase.Win)) return;
            ApplyGameSettings();
            foreach (var e in _a.Roster.Of(EntityKind.Partner))
                if (e is PartnerBody pb && pb.Brain is PartnerAgent pa && !_cfg.MlPartner) { pb.Brain = pa.Fallback; Detach(pa); }
            var player = _a.Get<IPlayerInfo>()?.Body as PlayerBody;
            if (player != null && player.Brain is PlayerAgent obs)
            {
                obs.EndEpisode();   // one run = one episode in the recording
                var rec = obs.GetComponent<Unity.MLAgents.Demonstrations.DemonstrationRecorder>();
                bool sameProfile = rec != null && rec.DemonstrationDirectory == _cfg.RecordDemosDir;
                if (!_cfg.MlPlayer || !sameProfile)
                {
                    player.Brain = obs.Fallback;
                    if (rec != null) Object.Destroy(rec);   // closes the .demo file
                    Detach(obs);
                }
            }
            foreach (var kind in new[] { EntityKind.Player, EntityKind.Partner })
            {
                var list = _a.Roster.Of(kind);
                for (int i = 0; i < list.Count; i++) TrySwap(list[i]);
            }
        }

        static void Detach(AfterHourAgent agent)
        {
            var go = agent.gameObject;
            var dr = go.GetComponent<DecisionRequester>();
            if (dr != null) Object.Destroy(dr);
            Object.Destroy(agent);
            var bp = go.GetComponent<BehaviorParameters>();
            if (bp != null) Object.Destroy(bp);
        }

        public void SimTick(float dt)
        {
            if (_vampireTeam != null && _a.Phase == RunPhase.Playing)
            {
                float r = _teamReward.Collect();
                if (r != 0f) _vampireTeam.AddGroupReward(r);
            }
            var boss = _a.Roster.Of(EntityKind.Boss);
            for (int i = 0; i < boss.Count; i++) TrySwap(boss[i]);
            var partner = _a.Roster.Of(EntityKind.Partner);
            for (int i = 0; i < partner.Count; i++) TrySwap(partner[i]);
        }

        void TrySwap(SimEntity e)
        {
            if (e == null || e.Removed) return;
            switch (e)
            {
                case PlayerBody p when _cfg.MlPlayer && !(p.Brain is PlayerAgent):
                {
                    if (_cfg.GameMode && p.GetComponent<PlayerAgent>() != null) break;   // old one still being destroyed
                    // in the game the player is only observed: the human keeps full control, the agent records it
                    var ag = Attach<PlayerAgent>(e, AgentRole.Player, _cfg.GameMode);
                    ag.ObserveOnly = _cfg.GameMode;
                    ag.Fallback = p.Brain ?? new BotPlayerBrain();
                    p.Brain = ag;
                    break;
                }
                case PartnerBody pb when _cfg.MlPartner && !(pb.Brain is PartnerAgent):
                {
                    if (_cfg.GameMode && pb.GetComponent<PartnerAgent>() != null) break;   // old one still being destroyed
                    var ag = Attach<PartnerAgent>(e, AgentRole.Partner);
                    ag.Fallback = pb.Brain;
                    pb.Brain = ag;
                    break;
                }
                case VampireBody v when _cfg.MlVampires && !(v.Brain is VampireAgent):
                {
                    _vampires.RemoveAll(x => x == null || !x.enabled);   // destroyed or left the team (died)
                    if (_vampires.Count >= _cfg.MaxVampireAgents) break;
                    var ag = Attach<VampireAgent>(e, AgentRole.Vampire);
                    ag.Fallback = v.Brain;
                    v.Brain = ag;
                    _vampires.Add(ag);
                    if (_vampireTeam != null && ag.Group == null) ag.JoinGroup(_vampireTeam);
                    break;
                }
                case BossBody b when _cfg.MlBoss && b.Brain != null && !(b.Brain is BossAgent):
                {
                    var ag = Attach<BossAgent>(e, AgentRole.Boss);
                    ag.Fallback = b.Brain;
                    b.Brain = ag;
                    break;
                }
            }
        }

        /// <summary>Episode over: last team reward + terminal (player died), then end it for the whole team.</summary>
        void EndTeamEpisode(EpisodeEndReason why)
        {
            _vampireTeam.AddGroupReward(_teamReward.Collect() + RewardSpec.Terminal(AgentRole.Vampire, why));
            foreach (var v in _vampires) if (v != null && v.enabled) v.FlushReward();
            _vampireTeam.EndGroupEpisode();
        }

        T Attach<T>(SimEntity e, AgentRole role, bool heuristicOnly = false) where T : AfterHourAgent
        {
            var go = e.gameObject;
            var existing = go.GetComponent<T>();
            if (existing != null) return existing;   // already an agent: never stack a second one
            bool wasActive = go.activeSelf;
            go.SetActive(false);   // configure before Agent.OnEnable initialises the policy
            var bp = go.AddComponent<BehaviorParameters>();
            bp.BehaviorName = MLContract.BehaviorName(role);
            bp.BrainParameters.VectorObservationSize = MLContract.ObservationSize(role);
            bp.BrainParameters.ActionSpec = new ActionSpec(MLContract.ContinuousSize(role), MLContract.Branches(role));
            var model = _models != null && _cfg.UseModelFor(role) ? _models.For(role) : null;
            if (_cfg.GameMode && role == AgentRole.Player) model = null;   // the human plays; never a model
            bp.DeterministicInference = _cfg.Deterministic;
            if (model != null) { bp.Model = model; bp.BehaviorType = BehaviorType.InferenceOnly; }
            else bp.BehaviorType = heuristicOnly ? BehaviorType.HeuristicOnly : BehaviorType.Default;
            // The agent must exist BEFORE the DecisionRequester: DecisionRequester has
            // [RequireComponent(typeof(Agent))], so adding it first makes Unity add a plain base Agent that
            // then receives every decision (0 observations, no actions, no episode ends) instead of ours.
            var agent = go.AddComponent<T>();
            agent.Setup(_a, _training, e);
            if (!string.IsNullOrEmpty(_cfg.TeacherLogDir))
            {
                if (!_teachers.TryGetValue(role, out var log)) _teachers[role] = log = new TeacherLog(_cfg.TeacherLogDir, role, _a.Seed);
                agent.Teacher = log;
            }
            var dr = go.AddComponent<DecisionRequester>();
            dr.DecisionPeriod = MLContract.DecisionPeriod(role);
            dr.TakeActionsBetweenDecisions = false;
            // demonstrations of the scripted brain (heuristic) for behaviour cloning; after the agent (RequireComponent)
            if (!string.IsNullOrEmpty(_cfg.RecordDemosDir) && model == null && (!_cfg.GameMode || role == AgentRole.Player))
            {
                System.IO.Directory.CreateDirectory(_cfg.RecordDemosDir);
                var rec = go.AddComponent<Unity.MLAgents.Demonstrations.DemonstrationRecorder>();
                // game: one file per session in the profile folder; training app: one per arena
                rec.DemonstrationName = _cfg.GameMode ? "Play" + System.DateTime.Now.ToString("MMddHHmm") : role + "_" + (_a.Seed % 100000);
                rec.DemonstrationDirectory = _cfg.RecordDemosDir;
                rec.Record = true;
            }
            go.SetActive(wasActive);
            return agent;
        }
    }

    /// <summary>Registers the brain swapper in arenas that opted into ML (TrainingConfig.UseMl).</summary>
    public static class MLBrainInstaller
    {
        [ArenaInstaller(90)]
        public static void Install(Arena arena)
        {
            var cfg = arena.GetComponent<TrainingConfig>();
            if (cfg == null && arena.GetComponent<TrainingArena>() == null)
            {
                // the real game (an arena under GameRoot): the AI settings decide per run what plays. Bare arenas (tests) stay scripted.
                if (arena.GetComponentInParent<AfterHour.UI.GameRoot>() == null) return;
                cfg = arena.gameObject.AddComponent<TrainingConfig>();
                cfg.GameMode = true; cfg.UseMl = true;
                cfg.Deterministic = true;               // play as evaluated: best action, no sampling noise
                cfg.MaxVampireAgents = int.MaxValue;   // every vampire is neural in the game (the cap only limits training cost)
                arena.Register(new MLBrainSwapper(arena, null, cfg));
                return;
            }
            if (cfg == null || !cfg.UseMl) return;
            arena.Register(new MLBrainSwapper(arena, arena.GetComponent<TrainingArena>(), cfg));
        }
    }
}
