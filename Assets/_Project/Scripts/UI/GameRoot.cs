using System;
using System.Reflection;
using AfterHour.Art;
using AfterHour.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// The app shell placed in the game scene. Creates the Arena (WorldScale 0.05) from a GameConfigAsset,
    /// installs all gameplay features (ArenaBootstrap), then attaches the presentation: ArtDirector,
    /// CameraRig and UIRoot, plus an EventSystem if the scene has none. Also plugs in the human input brain
    /// (via <see cref="HumanBrainFactory"/>, set by the orchestrator) unless autoplay is on.
    /// Everything is null-safe: missing gameplay services never break the shell.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class GameRoot : MonoBehaviour
    {
        public const string AutoplayFlag = "-afterhourAutoplay";

        public GameConfigAsset Config;
        [Tooltip("0 = random seed")] public int Seed;
        [Tooltip("Bot plays, no human brain, run starts automatically. Also set by the -afterhourAutoplay flag.")]
        public bool Autoplay;
        [Tooltip("Create the Arena automatically in Start(). Tests may disable this and call Boot() themselves.")]
        public bool BootOnStart = true;

        /// <summary>
        /// Creates the human brain for the player body (the Player worker's HumanInputBrain); null until the
        /// orchestrator plugs it in (see docs/CORE_REQUESTS.md). The brain is assigned to the player body's
        /// "Brain" member (property or field of type IPlayerBrain) whenever a new player body appears.
        /// </summary>
        public Func<Arena, Camera, IPlayerBrain> HumanBrainFactory;

        public Arena Arena { get; private set; }
        public ArtDirector Art { get; private set; }
        public CameraRig Rig { get; private set; }
        public UIRoot UI { get; private set; }
        public bool Booted { get; private set; }

        HeroBody _brainBody;

        void Start() { if (BootOnStart && !Booted) Boot(); }

        public void Boot()
        {
            if (Booted) return;
            Booted = true;
            foreach (var a in Environment.GetCommandLineArgs()) if (a == AutoplayFlag) Autoplay = true;

            var cfg = Config != null ? Config.Build() : GameConfig.Defaults();
            var go = new GameObject("Arena");
            go.transform.SetParent(transform, false);
            Arena = go.AddComponent<Arena>();
            Arena.WorldScale = 0.05f;
            Arena.Initialise(cfg, Seed);
            ApplyStartSettings();
            ArenaBootstrap.InstallAll(Arena);

            var cam = Camera.main;
            if (cam == null)
            {
                var cgo = new GameObject("Main Camera") { tag = "MainCamera" };
                cgo.transform.SetParent(transform, false);
                cam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
            }
            Rig = cam.gameObject.GetComponent<CameraRig>() ?? cam.gameObject.AddComponent<CameraRig>();
            Rig.Attach(Arena);

            Art = new GameObject("Art").AddComponent<ArtDirector>();
            Art.transform.SetParent(transform, false);
            Art.Attach(Arena, Rig);

            EnsureEventSystem();
            UI = new GameObject("UI").AddComponent<UIRoot>();
            UI.transform.SetParent(transform, false);
            UI.BeforeStartRun = ApplyStartSettings;
            UI.Init(Arena);

            if (Autoplay) StartAutoplay();
        }

        /// <summary>Applies Settings that influence a new run: tempo from the difficulty BPM and the solo toggle.</summary>
        void ApplyStartSettings()
        {
            if (Arena == null) return;
            Arena.Tempo = Arena.TempoForBpm(Settings.Bpm);
            if (Arena.Run != null) Arena.Run.BpmPreset = Settings.Bpm;
            Arena.Config.Partner.enabledByDefault = !Settings.PlaySolo;
        }

        void StartAutoplay()
        {
            var flow = Arena.Get<IRunFlow>();
            if (flow != null) flow.StartNewRun();
            else Arena.SetPhase(RunPhase.Playing);     // no run flow installed: still tick the empty arena
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>();
        }

        void Update()
        {
            if (Arena == null || Autoplay || HumanBrainFactory == null) return;
            var body = Arena.Get<IPlayerInfo>()?.Body;
            if (body == null || body == _brainBody) return;
            _brainBody = body;
            IPlayerBrain brain = null;
            try { brain = HumanBrainFactory(Arena, Rig != null ? Rig.Camera : Camera.main); }
            catch (Exception e) { Debug.LogError("[AfterHour] human brain factory failed: " + e.Message); }
            if (brain != null) AssignBrain(body, brain);
        }

        /// <summary>Sets the "Brain" member of the player body (the only reflection in the shell, resolved once per body).</summary>
        static void AssignBrain(HeroBody body, IPlayerBrain brain)
        {
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var t = body.GetType();
            var p = t.GetProperty("Brain", F);
            if (p != null && p.CanWrite && p.PropertyType.IsAssignableFrom(brain.GetType())) { p.SetValue(body, brain); return; }
            var f = t.GetField("Brain", F);
            if (f != null && f.FieldType.IsAssignableFrom(brain.GetType())) { f.SetValue(body, brain); return; }
            Debug.LogWarning("[AfterHour] player body " + t.Name + " has no assignable 'Brain' member");
        }
    }
}
