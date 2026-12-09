using AfterHour.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// Builds the whole uGUI (canvas 1920x1080, HUD + screens) for one arena and shows the right screens
    /// for the current <see cref="RunPhase"/>. Also handles the UI hotkeys (E shop, Esc pause/close, Space
    /// next wave, M mute music). Presentation only: it reads the arena and calls <see cref="IRunFlow"/>.
    /// </summary>
    public sealed class UIRoot : MonoBehaviour
    {
        public Arena Arena { get; private set; }
        /// <summary>Set by GameRoot: called right before a run starts (apply difficulty / solo setting).</summary>
        public System.Action BeforeStartRun;

        UiContext _ctx;
        Canvas _canvas;
        HudScreen _hud; StartScreen _start; IntermissionScreen _inter; ShopScreen _shop; LevelScreen _level;
        ChestScreen _chest; PauseScreen _pause; GameOverScreen _over; WinScreen _win; SettingsScreen _settings;
        UiScreen[] _all;
        bool _settingsOpen;
        float _nextRefresh;

        public bool SettingsOpen => _settingsOpen;
        public Canvas Canvas => _canvas;

        public void Init(Arena arena)
        {
            Arena = arena;
            _ctx = new UiContext { Arena = arena, OpenSettings = OpenSettings, StartRun = StartRun, QuitRun = QuitRun };
            Loc.Fallback = _ctx.ConfigFallback;

            var cgo = new GameObject("Canvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();

            _hud = new HudScreen(); _start = new StartScreen(); _inter = new IntermissionScreen(); _shop = new ShopScreen();
            _level = new LevelScreen(); _chest = new ChestScreen(); _pause = new PauseScreen(); _over = new GameOverScreen();
            _win = new WinScreen(); _settings = new SettingsScreen();
            _settings.Closed = CloseSettings;
            _all = new UiScreen[] { _hud, _start, _inter, _shop, _level, _chest, _pause, _over, _win, _settings };
            var t = cgo.transform;
            foreach (var s in _all) s.Init(_ctx, t);
            _hud.Hook(arena.Events);
            arena.Events.PhaseChanged += (a, b) => ApplyPhase();
            Settings.Changed += OnSettingsChanged;
            ApplyPhase();
            if (UiTour.Requested) UiTour.Attach(this);
            if (_reopenSettings) { _reopenSettings = false; OpenSettings(); }
        }

        // set before a theme reload so the player lands back in the settings screen they were using
        static bool _reopenSettings;

        /// <summary>
        /// The club style is built once per scene. When the player picked another style, reload the scene as soon as
        /// it is safe (title screen), so a running game is never thrown away.
        /// </summary>
        void ReloadForThemeIfPending()
        {
            if (!ThemePrefs.Pending || Arena.Phase != RunPhase.Title) return;
            _reopenSettings = _settingsOpen;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Debug tour hooks (UiTour only).</summary>
        public void OpenSettingsForTour(bool open) { _settingsOpen = open; ApplyPhase(); }
        public void StartRunForTour() { StartRun(); }

        void OnDestroy() { Settings.Changed -= OnSettingsChanged; }

        void OnSettingsChanged() { if (Arena != null) RefreshVisible(); }

        void StartRun()
        {
            BeforeStartRun?.Invoke();
            _ctx.Flow?.StartNewRun();
            Arena.Run.BpmPreset = Settings.Bpm;
        }

        void QuitRun()
        {
            // Abort = game over -> back to a fresh title via the flow; if the flow is missing, go to Title directly.
            var f = _ctx.Flow;
            if (f != null) f.GameOver(); else Arena.SetPhase(RunPhase.Title);
        }

        void OpenSettings() { _settingsOpen = true; ApplyPhase(); }
        void CloseSettings() { _settingsOpen = false; ApplyPhase(); }

        void ApplyPhase()
        {
            var p = Arena.Phase;
            bool run = p == RunPhase.Playing || p == RunPhase.Intermission || p == RunPhase.LevelUp || p == RunPhase.Shop || p == RunPhase.Chest || p == RunPhase.Paused;
            _hud.SetVisible(run);
            _start.SetVisible(p == RunPhase.Title);
            _inter.SetVisible(p == RunPhase.Intermission);
            _shop.SetVisible(p == RunPhase.Shop);
            _level.SetVisible(p == RunPhase.LevelUp);
            _chest.SetVisible(p == RunPhase.Chest);
            _pause.SetVisible(p == RunPhase.Paused);
            _over.SetVisible(p == RunPhase.GameOver);
            _win.SetVisible(p == RunPhase.Win);
            _settings.SetVisible(_settingsOpen);
        }

        void RefreshVisible() { foreach (var s in _all) if (s.Visible) s.Refresh(); }

        void Update()
        {
            if (Arena == null || !Arena.IsInitialised) return;
            ReloadForThemeIfPending();
            _hud.Tick(Time.unscaledDeltaTime, Arena.Phase);
            if (Time.unscaledTime >= _nextRefresh) { _nextRefresh = Time.unscaledTime + 0.1f; RefreshVisible(); }
            HandleKeys();
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            var flow = _ctx.Flow; var p = Arena.Phase;
            if (kb.mKey.wasPressedThisFrame) { Settings.MusicMuted = !Settings.MusicMuted; }
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_settingsOpen) CloseSettings();
                else if (p == RunPhase.Shop) flow?.CloseShop();
                else if (p == RunPhase.Playing || p == RunPhase.Paused) flow?.TogglePause();
            }
            if (kb.eKey.wasPressedThisFrame && !_settingsOpen)
            {
                if (p == RunPhase.Intermission) flow?.OpenShop();
                else if (p == RunPhase.Shop) flow?.CloseShop();
            }
            if (kb.spaceKey.wasPressedThisFrame && !_settingsOpen && p == RunPhase.Intermission) flow?.ContinueToNextWave();
        }
    }
}
