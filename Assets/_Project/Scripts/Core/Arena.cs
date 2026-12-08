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
        /// <summary>Simulated seconds of active play (only advances while Playing).</summary>
        public float SimTime { get; private set; }
        /// <summary>Fixed ticks executed since the run started.</summary>
        public long TickCount { get; private set; }
        /// <summary>Global game-speed multiplier (tempo / BPM preset). 1 = 130 BPM baseline.</summary>
        public float TimeScaleSim = 1f;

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
        public T Get<T>() where T : class => _services.TryGetValue(typeof(T), out var s) ? (T)s : null;

        // ---------- phase machine ----------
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

        /// <summary>Advances the simulation by one fixed step (scaled by the tempo multiplier).</summary>
        public void Step(float fixedDt)
        {
            if (Phase != RunPhase.Playing) return;
            float dt = fixedDt * TimeScaleSim;
            SimTime += dt; TickCount++;
            Roster.TickAll(dt);
            for (int i = 0; i < _systems.Count; i++) _systems[i].SimTick(dt);
            Roster.Cleanup();
        }

        void Update()
        {
            if (!_initialised) return;
            // interpolate views between fixed steps (purely visual)
            float alpha = Phase == RunPhase.Playing && Time.fixedDeltaTime > 0f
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
