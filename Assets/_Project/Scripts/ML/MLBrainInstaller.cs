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
    /// Optional trained models, one per role. Create it with Assets > Create > AfterHour > ML Models and
    /// save it as <c>Assets/_Project/Resources/ML/MLModels.asset</c>: roles with a model run in
    /// InferenceOnly mode, the others stay trainable / heuristic. No models are shipped.
    /// </summary>
    [CreateAssetMenu(menuName = "AfterHour/ML Models")]
    public sealed class MLModels : ScriptableObject
    {
        public ModelAsset Vampire, Boss, Partner, Player;

        public ModelAsset For(AgentRole r)
        {
            switch (r)
            {
                case AgentRole.Vampire: return Vampire;
                case AgentRole.Boss: return Boss;
                case AgentRole.Partner: return Partner;
                default: return Player;
            }
        }
    }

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

        public int Order => 1000;

        public MLBrainSwapper(Arena arena, TrainingArena training, TrainingConfig cfg)
        {
            _a = arena; _training = training; _cfg = cfg;
            _models = Resources.Load<MLModels>("ML/MLModels");
            if (cfg.MlVampires)
            {
                _vampireTeam = new SimpleMultiAgentGroup();
                _teamReward = new VampireTeamReward(arena);
                if (training != null) training.EpisodeEnded += EndTeamEpisode;
            }
            arena.Events.EntitySpawned += TrySwap;
            foreach (var kind in new[] { EntityKind.Player, EntityKind.Partner, EntityKind.Vampire, EntityKind.Boss })
            {
                var list = arena.Roster.Of(kind);
                for (int i = 0; i < list.Count; i++) TrySwap(list[i]);
            }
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
                    var ag = Attach<PlayerAgent>(e, AgentRole.Player);
                    ag.Fallback = p.Brain ?? new BotPlayerBrain();
                    p.Brain = ag;
                    break;
                }
                case PartnerBody pb when _cfg.MlPartner && !(pb.Brain is PartnerAgent):
                {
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

        T Attach<T>(SimEntity e, AgentRole role) where T : AfterHourAgent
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
            if (model != null) { bp.Model = model; bp.BehaviorType = BehaviorType.InferenceOnly; }
            else bp.BehaviorType = BehaviorType.Default;
            // The agent must exist BEFORE the DecisionRequester: DecisionRequester has
            // [RequireComponent(typeof(Agent))], so adding it first makes Unity add a plain base Agent that
            // then receives every decision (0 observations, no actions, no episode ends) instead of ours.
            var agent = go.AddComponent<T>();
            agent.Setup(_a, _training, e);
            var dr = go.AddComponent<DecisionRequester>();
            dr.DecisionPeriod = MLContract.DecisionPeriod(role);
            dr.TakeActionsBetweenDecisions = false;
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
            if (cfg == null || !cfg.UseMl) return;
            arena.Register(new MLBrainSwapper(arena, arena.GetComponent<TrainingArena>(), cfg));
        }
    }
}
