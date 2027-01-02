using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// A gameplay system that ticks inside one arena (wave director, economy, music clock...).
    /// Systems tick in ascending <see cref="Order"/> after all entities.
    /// </summary>
    public interface IArenaSystem
    {
        int Order { get; }
        void SimTick(float dt);
    }

    /// <summary>
    /// Root of one self-contained game world: its config, seeded RNG, events, collision geometry,
    /// roster of entities and systems, and the run phase state machine.
    /// It drives the whole simulation from FixedUpdate in a fixed order, so a run is deterministic
    /// for a given seed and identical at any Time.timeScale. Several arenas can exist side by side
    /// (ML training); nothing in here is static.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class Arena : MonoBehaviour
    {
        /// <summary>Length of one simulation step in the game (50 per second): project setting "Fixed Timestep", also used by tests and training.</summary>
        public const float FixedStep = 0.02f;

        [Tooltip("Seed for this arena's RNG; 0 = derive from time.")]
        public int Seed;
        [Tooltip("World units per web pixel (sim works in the original game's pixels).")]
        public float WorldScale = 0.025f;
        [Tooltip("If false the arena does not tick by itself (tests can call Step manually).")]
        public bool AutoTick = true;

        public GameConfig Config { get; private set; }
        public SimRandom Rng { get; private set; }
        public ArenaEvents Events { get; private set; }
        public ArenaGeometry Geometry { get; private set; }
        public Roster Roster { get; private set; }
        public RunPhase Phase { get; private set; } = RunPhase.Title;
        /// <summary>Simulated seconds (advances while Playing or in Intermission).</summary>
        public float SimTime { get; private set; }
        /// <summary>Fixed ticks executed since the run started.</summary>
        public long TickCount { get; private set; }
        /// <summary>
        /// Tempo multiplier from the BPM preset: 1 + (BPM-140)/100 (130→0.9 … 160→1.2).
        /// Like the original it only speeds up the vampires (walking, throwing), not the player.
        /// </summary>
        /// <remarks>Setting it applies at once (run start); use <see cref="TargetTempo"/> to change it during a run.</remarks>
        public float Tempo { get => _tempo; set => _tempo = TargetTempo = value; }
        float _tempo = 1f;
        /// <summary>
        /// Tempo the run eases towards. Input of the presentation (Original Tempo follows the music): it only names the goal,
        /// the change itself happens in the fixed steps, so it does not depend on the frame rate.
        /// </summary>
        public float TargetTempo { get; set; } = 1f;
        public RunState Run { get; private set; }
        /// <summary>Test mode of the original: 10x player damage, everything free, all rarities equally likely. Set through RunFlow.SetTestMode.</summary>
        public bool TestMode;
        public SimScheduler Scheduler { get; private set; }

        /// <summary>Diagnostics only: wall-clock ms spent in Step since the last read (see AutoplayDirector).</summary>
        public double StepMsAccum;
        public int StepCountAccum;
        readonly System.Diagnostics.Stopwatch _sw = new System.Diagnostics.Stopwatch();

        readonly List<IArenaSystem> _systems = new List<IArenaSystem>();
        readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();
        bool _initialised;

        /// <summary>Raised once after Initialise (so systems/UI can attach).</summary>
        public event Action<Arena> Initialised;

        public void Initialise(GameConfig config, int seed)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Seed = seed != 0 ? seed : Environment.TickCount;
            Rng = new SimRandom(Seed);
            Events = new ArenaEvents();
            Geometry = config.Arena.BuildGeometry();
            Roster = new Roster(this);
            _systems.Clear(); _services.Clear();
            Run = new RunState();
            Run.Bind(config, Events);
            Scheduler = new SimScheduler(this);
            Register(Scheduler);
            SimTime = 0f; TickCount = 0;
            Phase = RunPhase.Title;
            _initialised = true;
            Initialised?.Invoke(this);
        }

        public bool IsInitialised => _initialised;

        // ---------- services & systems (arena-scoped dependency lookup, no singletons) ----------
        public void Register<T>(T service) where T : class
        {
            _services[typeof(T)] = service;
            if (service is IArenaSystem sys && !_systems.Contains(sys))
            {
                _systems.Add(sys);
                _systems.Sort((a, b) => a.Order.CompareTo(b.Order));
            }
        }
        /// <summary>The service, or null if this arena has none (for optional parts).</summary>
        public T Get<T>() where T : class => _services.TryGetValue(typeof(T), out var s) ? (T)s : null;
        /// <summary>The service; a missing one is a setup mistake and throws instead of being ignored.</summary>
        public T Require<T>() where T : class
            => Get<T>() ?? throw new InvalidOperationException($"[AfterHour] {typeof(T).Name} is missing in arena '{name}'. Is its [ArenaInstaller] installed?");

        // ---------- phase machine ----------
        /// <summary>Tempo multiplier for a BPM preset (targetTempo in the original).</summary>
        public static float TempoForBpm(float bpm)
        {
            while (bpm < 100) bpm *= 2; while (bpm > 200) bpm /= 2;
            return Mathf.Clamp(1f + (bpm - 140f) / 100f, 0.7f, 1.5f);
        }

        /// <summary>Starts a fresh RunState (new run) keeping config/RNG.</summary>
        public void ResetRun()
        {
            Run = new RunState();
            Run.Bind(Config, Events);
            Scheduler.Clear();
            SimTime = 0f; TickCount = 0;
        }

        public void SetPhase(RunPhase next)
        {
            if (next == Phase) return;
            var old = Phase; Phase = next;
            Events.RaisePhase(old, next);
        }

        // ---------- simulation ----------
        void FixedUpdate()
        {
            if (!_initialised || !AutoTick) return;
            Step(Time.fixedDeltaTime);
        }

        /// <summary>Advances the simulation by one fixed step (only while Playing).</summary>
        public void Step(float fixedDt)
        {
            // Intermission also ticks: the player walks around (shop, chest) while no vampires exist.
            if (Phase != RunPhase.Playing && Phase != RunPhase.Intermission) return;
            float dt = fixedDt;
            _sw.Restart();
            SimTime += dt; TickCount++;
            if (_tempo != TargetTempo) _tempo += (TargetTempo - _tempo) * Mathf.Min(1f, dt / Config.Tuning.tempoEaseSeconds);   // updateTempo of the original
            Roster.TickAll(dt);
            for (int i = 0; i < _systems.Count; i++) _systems[i].SimTick(dt);
            Roster.Cleanup();
            StepMsAccum += _sw.Elapsed.TotalMilliseconds; StepCountAccum++;
        }

        void Update()
        {
            if (!_initialised) return;
            // interpolate views between fixed steps (purely visual)
            float alpha = (Phase == RunPhase.Playing || Phase == RunPhase.Intermission) && Time.fixedDeltaTime > 0f
                ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime) : 1f;
            Roster.SyncViews(alpha);
        }

        // ---------- coordinate mapping (sim pixels <-> world) ----------
        public Vector3 ToWorld(Vector2 p, float height = 0f)
            => transform.position + new Vector3(p.x * WorldScale, height, -p.y * WorldScale);

        public Vector2 ToSim(Vector3 world)
        {
            var local = world - transform.position;
            return new Vector2(local.x / WorldScale, -local.z / WorldScale);
        }
    }
}
