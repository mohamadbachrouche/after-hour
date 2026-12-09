using System;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Items;
using AfterHour.Player;

namespace AfterHour.ML
{
    /// <summary>
    /// Switches and limits of a training arena. Lives next to the <see cref="Arena"/> component and is
    /// read by the (AFTERHOUR_ML only) MLBrainInstaller, so a training scene can be authored and tested
    /// without ML-Agents. With <see cref="UseMl"/> off every brain stays scripted.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingConfig : MonoBehaviour
    {
        [Tooltip("Master switch: replace scripted brains with ML-Agents agents (needs the AFTERHOUR_ML define).")]
        public bool UseMl = false;
        public bool MlPlayer = true, MlPartner = true, MlVampires = true, MlBoss = true;
        [Tooltip("At most this many vampires per arena are agents (the rest stay scripted).")]
        public int MaxVampireAgents = 12;
        [Tooltip("Episode ends after this much simulated time (seconds).")]
        public float MaxEpisodeSeconds = 180f;
        [Tooltip("Episode ends (and a new run starts) after this many waves were cleared.")]
        public int EpisodeWaves = 3;
        [Tooltip("Run the bot (BotPlayerBrain) as player when MlPlayer is off or ML is disabled.")]
        public bool BotPlayer = true;
    }

    /// <summary>
    /// One self-contained training world: builds its arena from the GameConfig asset, installs every
    /// feature, plays runs forever (bot player + BotRunDecider for the menus) and raises
    /// <see cref="EpisodeEnded"/> whenever a run ends (player death, win, wave goal, time limit) before it
    /// restarts. Define-free so tests and the editor can use it. Many instances sit side by side in the
    /// Training scene, each with its own seed, RNG, events and roster (nothing static).
    /// </summary>
    [RequireComponent(typeof(Arena))]
    [DefaultExecutionOrder(-90)]
    public sealed class TrainingArena : MonoBehaviour
    {
        public GameConfigAsset ConfigAsset;
        [Tooltip("0 = derive from the object name hash.")]
        public int Seed;
        public bool AutoStart = true;

        public Arena Arena { get; private set; }
        public TrainingConfig Config { get; private set; }
        public int Episodes { get; private set; }
        public EpisodeEndReason LastReason { get; private set; }
        public bool Started { get; private set; }

        /// <summary>Raised right before the next run starts. Agents end their episode here.</summary>
        public event Action<EpisodeEndReason> EpisodeEnded;

        public IRunDecider Decider = new BotRunDecider { ContinueEndlessAfterWin = false };
        RunFlow _flow;
        int _wavesThisEpisode;
        bool _ended;

        void Start() { if (AutoStart && !Started) Begin(); }

        /// <summary>Initialises the arena, installs all features and starts the first run.</summary>
        public void Begin()
        {
            if (Started) return;
            Started = true;
            Arena = GetComponent<Arena>();
            Config = GetComponent<TrainingConfig>();
            if (Config == null) Config = gameObject.AddComponent<TrainingConfig>();
            var cfg = ConfigAsset != null ? ConfigAsset.Build() : GameConfig.Defaults();
            int seed = Seed != 0 ? Seed : Mathf.Abs(name.GetHashCode()) % 100000 + 1;
            Arena.Initialise(cfg, seed);
            ArenaBootstrap.InstallAll(Arena);
            _flow = (RunFlow)Arena.Get<IRunFlow>();
            _flow.Store = new MemoryRunStore();
            Arena.Events.WaveCleared += OnWaveCleared;
            bool mlPlayer = Config.UseMl && Config.MlPlayer;
            var pb = Arena.Get<IPlayerInfo>() as PlayerBody;
            if (pb != null && Config.BotPlayer && !mlPlayer && pb.Brain == null) pb.Brain = new BotPlayerBrain();
            StartRun();
        }

        void OnWaveCleared(int w) { _wavesThisEpisode++; }

        void StartRun()
        {
            _wavesThisEpisode = 0; _ended = false;
            _flow.StartNewRun();
        }

        void FixedUpdate()
        {
            if (!Started || !Arena.AutoTick) return;
            Think();
        }

        /// <summary>Manual step for tests: simulate one tick, then run the training logic.</summary>
        public void StepOnce(float dt)
        {
            Arena.Step(dt);
            Think();
        }

        /// <summary>Menus (bot decider), episode end detection and the automatic restart.</summary>
        public void Think()
        {
            if (!Started || _ended) return;
            if (Arena.Phase != RunPhase.Playing) Decider.Decide(Arena);
            EpisodeEndReason why;
            if (Arena.Phase == RunPhase.GameOver) why = EpisodeEndReason.PlayerDied;
            else if (Arena.Phase == RunPhase.Win) why = EpisodeEndReason.Won;
            else if (_wavesThisEpisode >= Config.EpisodeWaves) why = EpisodeEndReason.WaveGoal;
            else if (Arena.SimTime >= Config.MaxEpisodeSeconds) why = EpisodeEndReason.TimeLimit;
            else return;
            EndEpisode(why);
        }

        /// <summary>Ends the current episode (raises the event) and starts a fresh run.</summary>
        public void EndEpisode(EpisodeEndReason why)
        {
            _ended = true;
            LastReason = why;
            Episodes++;
            EpisodeEnded?.Invoke(why);
            // pass through GameOver so every feature resets like after a real death (partner respawn etc.)
            if (Arena.Phase == RunPhase.Win) Arena.SetPhase(RunPhase.GameOver);
            else if (Arena.Phase != RunPhase.GameOver) _flow.GameOver();
            StartRun();
        }

        void OnDrawGizmosSelected() { DrawBounds(); }

        void OnDrawGizmos()
        {
            // cheap editor view of the arena and its bodies (training scenes have no real visuals)
            var arena = Arena != null ? Arena : GetComponent<Arena>();
            if (arena == null || !arena.IsInitialised) return;
            DrawBounds();
            foreach (var kind in new[] { EntityKind.Player, EntityKind.Partner, EntityKind.Vampire, EntityKind.Boss })
            {
                Gizmos.color = kind == EntityKind.Player ? Color.white : kind == EntityKind.Partner ? Color.cyan : kind == EntityKind.Boss ? Color.magenta : Color.red;
                var list = arena.Roster.Of(kind);
                for (int i = 0; i < list.Count; i++)
                    if (list[i] != null) Gizmos.DrawWireSphere(arena.ToWorld(list[i].Position), Mathf.Max(0.1f, list[i].Radius * arena.WorldScale));
            }
        }

        void DrawBounds()
        {
            var arena = GetComponent<Arena>();
            if (arena == null) return;
            var size = new Vector3(640f * arena.WorldScale, 0.05f, 360f * arena.WorldScale);
            Gizmos.color = Color.gray;
            Gizmos.DrawWireCube(transform.position + new Vector3(size.x * 0.5f, 0f, -size.z * 0.5f), size);
        }

        void OnDestroy()
        {
            if (Arena != null && Arena.Events != null) Arena.Events.WaveCleared -= OnWaveCleared;
        }
    }
}
