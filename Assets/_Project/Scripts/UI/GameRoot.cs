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
    /// (HumanInputBrain on the player body) unless autoplay is on.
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

        public Arena Arena { get; private set; }
        public ArtDirector Art { get; private set; }
        public AfterHour.Audio.AudioDirector Audio { get; private set; }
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
            if (WebLaunch.Autoplay) Autoplay = true;   // WebGL: ?autoplay=1
            WebLaunch.ApplyTheme();                    // WebGL: ?theme=neon|bunker

            var cfg = Config != null ? Config.Build() : GameConfig.Defaults();
            var go = new GameObject("Arena");
            go.transform.SetParent(transform, false);
            Arena = go.AddComponent<Arena>();
            Arena.WorldScale = 0.05f;
            Arena.Initialise(cfg, Seed);
            ApplyStartSettings();
            ThemePrefs.ApplyPreferred();   // art + music below are built for this club theme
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

            CaptureRenderDefaults();
            ThemePrefs.Changed += RebuildArt;
            Art = new GameObject("Art").AddComponent<ArtDirector>();
            Art.transform.SetParent(transform, false);
            Art.Attach(Arena, Rig);

            // audio listens to events only (music clock raises presentation-only beat/drop events)
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterhourNoAudio") < 0)   // A/B perf switch
            {
                Audio = new GameObject("Audio").AddComponent<AfterHour.Audio.AudioDirector>();
                Audio.transform.SetParent(transform, false);
                Audio.Bind(Arena);
            }

            EnsureEventSystem();
            UI = new GameObject("UI").AddComponent<UIRoot>();
            UI.transform.SetParent(transform, false);
            UI.BeforeStartRun = ApplyStartSettings;
            UI.Init(Arena);

            if (Autoplay)
            {
                var ap = gameObject.AddComponent<AutoplayDirector>();
                ap.Arena = Arena;
                StartAutoplay();
            }
        }

        /// <summary>Applies Settings that influence a new run: tempo from the difficulty BPM and the solo toggle.</summary>
        void ApplyStartSettings()
        {
            if (Arena == null) return;
            Arena.Tempo = Arena.TempoForBpm(Settings.Bpm);
            if (Arena.Run != null) Arena.Run.BpmPreset = Settings.Bpm;
            var flow = Arena.Get<AfterHour.Items.RunFlow>();
            if (flow != null) flow.Bpm = Settings.Bpm;                       // RunFlow applies tempo on StartNewRun
            Arena.Get<AfterHour.Partner.PartnerSpawner>()?.SetEnabled(!Settings.PlaySolo);
        }

        void StartAutoplay()
        {
            ApplyStartSettings();   // the run flow is installed now (the first call in Boot ran before InstallAll)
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

        // ---- live club-theme switch -------------------------------------------------------------------
        // Global render state the club lighting modules change (fog, ambient, sun); restored before the other
        // theme is built so nothing of the previous club leaks into the new one.
        bool _fog; FogMode _fogMode; float _fogDensity; Color _fogColor, _ambient; UnityEngine.Rendering.AmbientMode _ambientMode; Light _sun;

        void CaptureRenderDefaults()
        {
            _fog = RenderSettings.fog; _fogMode = RenderSettings.fogMode; _fogDensity = RenderSettings.fogDensity; _fogColor = RenderSettings.fogColor;
            _ambientMode = RenderSettings.ambientMode; _ambient = RenderSettings.ambientLight; _sun = RenderSettings.sun;
        }

        void RestoreRenderDefaults()
        {
            RenderSettings.fog = _fog; RenderSettings.fogMode = _fogMode; RenderSettings.fogDensity = _fogDensity; RenderSettings.fogColor = _fogColor;
            RenderSettings.ambientMode = _ambientMode; RenderSettings.ambientLight = _ambient; RenderSettings.sun = _sun;
        }

        /// <summary>
        /// Swaps the whole art layer (club, lights, post, VFX, character models) for the newly active theme while the
        /// arena keeps running: the simulation, the run, the UI and the audio stay as they are (the music player swaps
        /// its track set itself on the same event).
        /// </summary>
        void RebuildArt()
        {
            if (Arena == null || Art == null) return;
            Art.Detach();
            RestoreRenderDefaults();
            Art = new GameObject("Art").AddComponent<ArtDirector>();
            Art.transform.SetParent(transform, false);
            Art.Attach(Arena, Rig);
            Resources.UnloadUnusedAssets();   // procedural textures/meshes of the old club
        }

        void OnDestroy() { ThemePrefs.Changed -= RebuildArt; }

        void Update()
        {
            if (Arena == null || Autoplay) return;
            var body = Arena.Get<IPlayerInfo>()?.Body;
            if (body == null || body == _brainBody) return;
            _brainBody = body;
            // the human plays: the only place the keyboard/mouse brain is plugged in
            if (body is AfterHour.Player.PlayerBody pb)
                AfterHour.Player.HumanInputBrain.Attach(pb, Rig != null ? Rig.Camera : Camera.main);
        }
    }
}
