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
        /// <summary>Rules preset this arena was built with.</summary>
        public RulesPreset Preset { get; private set; }

        /// <summary>A new rules preset needs a fresh config: reload the scene (only from menus, never mid-fight).</summary>
        void ReloadForPreset()
        {
            Settings.PresetChanged -= ReloadForPreset;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (Application.isPlaying && scene.buildIndex >= 0) UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
        }

        void OnDestroy() { Settings.PresetChanged -= ReloadForPreset; }

        HeroBody _brainBody;

        void Start() { if (BootOnStart && !Booted) Boot(); }

        public void Boot()
        {
            if (Booted) return;
            Booted = true;
            foreach (var a in Environment.GetCommandLineArgs()) if (a == AutoplayFlag) Autoplay = true;
            if (WebLaunch.Autoplay) Autoplay = true;   // WebGL: ?autoplay=1

            var cfg = Config != null ? Config.Build() : GameConfig.Defaults();
            Preset = Settings.Preset;
            RulesPresets.Apply(cfg, Preset);   // Classic = the original web-game rules
            Settings.PresetChanged += ReloadForPreset;
            var go = new GameObject("Arena");
            go.transform.SetParent(transform, false);
            Arena = go.AddComponent<Arena>();
            Arena.WorldScale = 0.05f;
            Arena.Initialise(cfg, Seed);
            ApplyStartSettings();
            ArenaBootstrap.InstallAll(Arena);
            if (Preset == RulesPreset.Classic) { var ps = Arena.Get<AfterHour.Partner.PartnerSpawner>(); if (ps != null) ps.ForceEnabled = false; }   // Classic: no partner on the title screen either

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

            // audio listens to events only (music clock raises presentation-only beat/drop events)
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterhourNoAudio") < 0)   // A/B perf switch
            {
                Audio = new GameObject("Audio").AddComponent<AfterHour.Audio.AudioDirector>();
                Audio.transform.SetParent(transform, false);
                Audio.Bind(Arena);
                WireMusic();
            }

            EnsureEventSystem();
            UI = new GameObject("UI").AddComponent<UIRoot>();
            UI.Rig = Rig;
            UI.Songs = Audio != null ? Audio.Music : null;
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

        // the light show reads the music position from the audio layer (OriginalStage.Music); without audio it uses its own clock
        AfterHour.Art.Original.OriginalStage _stage;

        void WireMusic()
        {
            if (Audio == null || Art == null) return;
            _stage = Art.GetComponentInChildren<AfterHour.Art.Original.OriginalStage>();
            if (_stage != null) _stage.Music = Audio.SampleMusic;
            var own = Audio.Music.Own;
            if (own != null && !_ownWired) { _ownWired = true; own.FilesChosen += _ => { if (Settings.MusicMuted) Settings.MusicMuted = false; }; }   // setFiles: if (!music) setMusic(true)
        }
        bool _ownWired;

        /// <summary>
        /// Original Tempo: the tempo of the playing track becomes the HUD BPM and the game tempo eases towards it
        /// (ClubScene.updateTempo: tempo += (target - tempo) * min(1, dt / 1.5 s)).
        /// </summary>
        void FollowMusicTempo()
        {
            if (Audio == null || Arena == null) return;
            if (_stage == null) WireMusic();
            var m = Audio.Music;
            // own songs fit the run tempo: the difficulty BPM, or in Original Tempo the club track's (setTempo)
            if (m.Own != null) m.Own.SetRunTempo(Settings.OriginalTempo, Settings.OriginalTempo ? (m.Playing ? m.CurrentBpm : Settings.LiveBpm) : Settings.FixedBpm);
            if (!m.Playing || !m.OriginalTempo || Arena.Phase == RunPhase.Title) return;
            Settings.LiveBpm = Mathf.RoundToInt(m.TempoBpm);   // an own song in Original Tempo sets its own tempo
            float target = Arena.TempoForBpm(m.TempoBpm);
            Arena.Tempo += (target - Arena.Tempo) * Mathf.Min(1f, Time.unscaledDeltaTime / 1.5f);
        }

        /// <summary>Applies Settings that influence a new run: tempo from the difficulty BPM and the solo toggle.</summary>
        void ApplyStartSettings()
        {
            if (Arena == null) return;
            // setTempo: the audio layer decides the tempo first (Original Tempo picks a random track) so the run starts at it
            if (Audio != null) { int b = Audio.Music.PrepareRun(Settings.OriginalTempo, Settings.FixedBpm); if (Settings.OriginalTempo) Settings.LiveBpm = b; }
            Arena.Tempo = Arena.TempoForBpm(Settings.Bpm);
            if (Arena.Run != null) Arena.Run.BpmPreset = Settings.Bpm;
            var flow = Arena.Get<AfterHour.Items.RunFlow>();
            if (flow != null) flow.Bpm = Settings.Bpm;                       // RunFlow applies tempo on StartNewRun
            Arena.Get<AfterHour.Partner.PartnerSpawner>()?.SetEnabled(!Settings.PlaySolo && Preset != RulesPreset.Classic);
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

        void Update()
        {
            FollowMusicTempo();
            if (Arena == null || Autoplay) return;
            var body = Arena.Get<IPlayerInfo>()?.Body;
            if (body == null || body == _brainBody) return;
            _brainBody = body;
            // the human plays: the only place the keyboard/mouse brain is plugged in
            if (body is AfterHour.Player.PlayerBody pb)
                AfterHour.Player.HumanInputBrain.Attach(pb, Rig != null ? (System.Func<Vector2, Vector2>)Rig.ScreenToSim : null);
        }
    }
}
