using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.ML
{
    /// <summary>
    /// Shared part of the four role agents: builds observations with <see cref="ObservationBuilder"/>,
    /// copies the received actions into plain arrays (decoded by <see cref="ActionDecoder"/> in the role
    /// subclass), adds the rewards of <see cref="RewardTracker"/> and ends its episode when the
    /// <see cref="TrainingArena"/> ends the run. The heuristic is the scripted brain of the same role,
    /// encoded back into actions, so "Heuristic Only" plays like the normal game.
    /// Vampires train as a team (MA-POCA): they join one <see cref="SimpleMultiAgentGroup"/> per arena, the
    /// group gets the shared reward and ends the episode for all of them; a vampire that dies leaves the team.
    /// </summary>
    public abstract class AfterHourAgent : Agent, IRunResettable
    {
        public abstract AgentRole Role { get; }

        protected Arena ArenaRef;
        protected TrainingArena Training;
        protected SimEntity Entity;
        protected ObservationBuilder Obs;
        protected RewardTracker Tracker;
        protected readonly float[] Cont = new float[8];
        protected readonly int[] Disc = new int[8];
        protected bool HasAction;
        /// <summary>Team of this agent (vampires only, set by the brain swapper), or null.</summary>
        public SimpleMultiAgentGroup Group { get; private set; }
        float[] _obsBuf;
        /// <summary>Imitation samples of the scripted brain (training app with -afterhourTeacherLog), or null.</summary>
        public TeacherLog Teacher;
        readonly float[] _teachC = new float[8];
        readonly int[] _teachD = new int[8];

        /// <summary>Called right after AddComponent (the object is still inactive).</summary>
        public void Setup(Arena arena, TrainingArena training, SimEntity entity)
        {
            ArenaRef = arena; Training = training; Entity = entity;
            Obs = new ObservationBuilder(Role);
            _obsBuf = new float[Obs.Size];
            Tracker = new RewardTracker(arena, Role, entity);
            if (training != null) training.EpisodeEnded += OnEpisodeEnded;
            if (arena != null) arena.Events.EntityKilled += OnKilled;
        }

        /// <summary>Joins a MA-POCA team: team terms then go to the group reward, not to this agent.</summary>
        public void JoinGroup(SimpleMultiAgentGroup group)
        {
            Group = group;
            if (Tracker != null) Tracker.TeamTermsExternal = true;
            group.RegisterAgent(this);
        }

        /// <summary>Adds this agent's own reward that is still pending (the group calls it before ending the episode).</summary>
        public void FlushReward()
        {
            if (Tracker != null) AddReward(Tracker.Collect());
            HasAction = false;
        }

        /// <summary>The scripted brain behind this agent (fallback until the first decision, heuristic).</summary>
        protected virtual object FallbackBrain => null;
        /// <summary>New run: drop the last action and reset the scripted brain behind the agent.</summary>
        public void ResetForRun() { HasAction = false; (FallbackBrain as IRunResettable)?.ResetForRun(); }

        protected abstract void Apply();
        protected abstract void Encode(float[] c, int[] d);
        /// <summary>Extra per-decision shaping (distance deltas).</summary>
        protected virtual float Shaping() => 0f;

        public override void CollectObservations(VectorSensor sensor)
        {
            if (ArenaRef == null) { for (int i = 0; i < _obsBuf.Length; i++) _obsBuf[i] = 0f; }
            else Obs.Build(ArenaRef, Entity, _obsBuf);
            if (Teacher != null && ArenaRef != null && ArenaRef.Phase == RunPhase.Playing)
            {
                System.Array.Clear(_teachC, 0, _teachC.Length); System.Array.Clear(_teachD, 0, _teachD.Length);
                Encode(_teachC, _teachD);
                Teacher.Write(_obsBuf, _obsBuf.Length, _teachC, MLContract.ContinuousSize(Role), _teachD, MLContract.Branches(Role).Length);
            }
            sensor.AddObservation(_obsBuf);
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            var c = actions.ContinuousActions; var d = actions.DiscreteActions;
            for (int i = 0; i < c.Length && i < Cont.Length; i++) Cont[i] = c[i];
            for (int i = 0; i < d.Length && i < Disc.Length; i++) Disc[i] = d[i];
            float r = Tracker != null ? Tracker.Collect() : 0f;
            if (ArenaRef != null && ArenaRef.Phase == RunPhase.Playing) r += Shaping();
            if (r != 0f) AddReward(r);
            Apply();
            HasAction = true;
        }

        public override void Heuristic(in ActionBuffers actionsOut)
        {
            var c = actionsOut.ContinuousActions; var d = actionsOut.DiscreteActions;
            System.Array.Clear(Cont, 0, Cont.Length); System.Array.Clear(Disc, 0, Disc.Length);
            Encode(Cont, Disc);
            for (int i = 0; i < c.Length && i < Cont.Length; i++) c[i] = Cont[i];
            for (int i = 0; i < d.Length && i < Disc.Length; i++) d[i] = Disc[i];
        }

        void OnEpisodeEnded(EpisodeEndReason why)
        {
            if (Group != null) return;   // the team's EndGroupEpisode ends it (see MLBrainSwapper)
            if (Tracker != null) AddReward(Tracker.Collect() + RewardSpec.Terminal(Role, why));
            EndEpisode();
            HasAction = false;
        }

        void OnKilled(SimEntity victim, DamageInfo hit)
        {
            if (victim != Entity || ArenaRef.Phase != RunPhase.Playing) return;
            if (Role == AgentRole.Vampire) AddReward(RewardSpec.VampireOwnDeath);
            if (Role != AgentRole.Vampire && Role != AgentRole.Boss) return;
            AddReward(Tracker.Collect());
            if (Group == null) { EndEpisode(); return; }
            // team member: do not end its episode (that would cut the team's), just leave. Disabling the agent
            // sends its last step and unregisters it from the group; the team reward still reaches it (MA-POCA).
            var dr = GetComponent<DecisionRequester>();
            if (dr != null) dr.enabled = false;
            enabled = false;
        }

        protected override void OnDisable()
        {
            if (Training != null) Training.EpisodeEnded -= OnEpisodeEnded;
            if (ArenaRef != null && ArenaRef.Events != null) ArenaRef.Events.EntityKilled -= OnKilled;
            Tracker?.Dispose(); Tracker = null;
            base.OnDisable();
        }

        /// <summary>Position of the first living hero (player preferred), or the arena centre.</summary>
        protected Vector2 NearestHeroPoint(Vector2 from)
        {
            var best = Vector2.zero; float bd = float.MaxValue; bool any = false;
            var p = ArenaRef.Get<IPlayerInfo>()?.Body;
            if (p != null && p.IsAlive) { best = p.ChasePoint; bd = (best - from).sqrMagnitude; any = true; }
            var pl = ArenaRef.Roster.Of(EntityKind.Partner);
            if (pl.Count > 0 && pl[0] is HeroBody h && h.IsAlive)
            {
                float d = (h.ChasePoint - from).sqrMagnitude;
                if (!any || d < bd) { best = h.ChasePoint; any = true; }
            }
            return any ? best : from;
        }
    }
}
