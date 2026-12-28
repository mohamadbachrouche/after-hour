using AfterHour.Art;
using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// Builds the whole uGUI for one arena: a screen-space canvas (1 canvas unit = 1 pixel) with a <see cref="CqwRoot"/>
    /// that follows the letterboxed game rect, and below it the HUD and all screens of the original's HTML overlay.
    /// Shows the right screens for the current <see cref="RunPhase"/> and handles the UI hotkeys (E shop, Esc pause/close,
    /// Space next wave, M music). Presentation only: it reads the arena and calls <see cref="IRunFlow"/>.
    /// </summary>
    public sealed class UIRoot : MonoBehaviour
    {
        public Arena Arena { get; private set; }
        /// <summary>The camera rig whose GameRect the UI tracks (set by GameRoot before Init).</summary>
        public CameraRig Rig;
        /// <summary>Set by GameRoot: called right before a run starts (apply difficulty / solo setting).</summary>
        public System.Action BeforeStartRun;
        /// <summary>Set by GameRoot: the music player with the own-songs feature (null without audio).</summary>
        public AfterHour.Audio.MusicPlayer Songs;

        UiContext _ctx;
        Canvas _canvas;
        CqwRoot _game;
        HudScreen _hud; StartScreen _start; IntermissionScreen _inter; ShopScreen _shop; LevelScreen _level;
        ChestScreen _chest; PauseScreen _pause; GameOverScreen _over; WinScreen _win; TestShopScreen _testShop;
        UiScreen[] _all;
        bool _settingsOpen, _testShopOpen;
        float _nextRefresh;

        public bool SettingsOpen => _settingsOpen;
        /// <summary>True while the menu is open or a text field is edited: keys and clicks belong to the UI, not to the hero.</summary>
        public bool InputBlocked => _settingsOpen || Typing();
        /// <summary>False for autoplay: a run of the bot does not change the player's best wave. Set before <see cref="Init"/>.</summary>
        public bool KeepRecords = true;
        public Canvas Canvas => _canvas;
        public HudScreen Hud => _hud;

        public void Init(Arena arena)
        {
            Arena = arena;
            _ctx = new UiContext { Arena = arena, OpenSettings = OpenSettings, CloseSettings = CloseSettings, ToggleMenu = ToggleMenu, StartRun = StartRun, ContinueRun = ContinueRun, QuitRun = QuitRun, ToTitle = ToTitle };
            _ctx.SettingsOnly = () => RunPhases.OutsideRun(Arena.Phase);
            _ctx.Music = Songs;
            _ctx.KeepRecords = KeepRecords;
            Loc.Fallback = _ctx.ConfigFallback;

            var cgo = new GameObject("Canvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.scaleFactor = 1f;
            cgo.AddComponent<GraphicRaycaster>();

            var groot = new GameObject("Game", typeof(RectTransform));
            groot.transform.SetParent(cgo.transform, false);
            _game = groot.AddComponent<CqwRoot>(); _game.Rig = Rig; _game.Canvas = _canvas; _game.Apply();
            var t = groot.transform;
            _ctx.Tip = OrigTooltip.Create(t);

            _hud = new HudScreen(); _start = new StartScreen(); _inter = new IntermissionScreen(); _shop = new ShopScreen();
            _level = new LevelScreen(); _chest = new ChestScreen(); _pause = new PauseScreen(); _over = new GameOverScreen();
            _win = new WinScreen(); _testShop = new TestShopScreen();
            _pause.OpenTestShop = () => { _testShopOpen = true; ApplyPhase(); };
            _testShop.Back = () => { _testShopOpen = false; ApplyPhase(); };
            // DOM order = z-order of the original: hud, inter, chest, level, shop, over, win, pause, testshop, start
            _all = new UiScreen[] { _hud, _inter, _chest, _level, _shop, _over, _win, _pause, _testShop, _start };
            foreach (var s in _all) s.Init(_ctx, t);
            _ctx.Tip.transform.SetAsLastSibling();
            _hud.Hook(arena.Events); _inter.Hook(arena.Events);
            arena.Events.PhaseChanged += (a, b) => { _settingsOpen = false; if (b != RunPhase.Paused) _testShopOpen = false; ApplyPhase(); };
            Settings.Changed += OnSettingsChanged;
            ApplyPhase();
            if (UiTour.Requested) UiTour.Attach(this);
        }

        /// <summary>Debug tour hooks (UiTour only).</summary>
        public void OpenSettingsForTour(bool open) { _settingsOpen = open; ApplyPhase(); }
        /// <summary>UI tour: show the difficulty hover hint of button <paramref name="index"/> on the title screen (-1 hides it).</summary>
        public void HoverDifficultyForTour(int index) => _start.HoverForTour(index);
        public void OpenTestShopForTour(bool open) { _testShopOpen = open; ApplyPhase(); }
        public void StartRunForTour() { StartRun(); }
        public void PauseConfirmForTour() { _pause.TourShowConfirm(); }
        public void MuschelPasswordForTour() { _pause.TourShowMuschelPassword(); }

        void OnDestroy() { Settings.Changed -= OnSettingsChanged; }

        void OnSettingsChanged() { if (Arena != null) RefreshVisible(); }

        void StartRun()
        {
            _settingsOpen = false;
            BeforeStartRun?.Invoke();
            _ctx.Flow?.StartNewRun();
            Arena.Run.BpmPreset = Settings.Bpm;
        }

        /// <summary>"Weiterspielen": the saved run keeps its own tempo, so the difficulty setting follows it before the run starts.</summary>
        public void ContinueRun()
        {
            var flow = Arena.Get<AfterHour.Items.RunFlow>();
            if (flow == null || !flow.PeekSavedTempo(out int bpm, out bool original)) { StartRun(); return; }
            if (original) Settings.OriginalTempo = true; else Settings.Bpm = bpm;
            _settingsOpen = false;
            BeforeStartRun?.Invoke();
            if (!flow.ContinueSavedRun()) StartRun();
        }

        void QuitRun()
        {
            // Abort = game over -> back to a fresh title via the flow; if the flow is missing, go to Title directly.
            var f = _ctx.Flow;
            if (f != null) f.GameOver(); else Arena.SetPhase(RunPhase.Title);
        }

        /// <summary>From game over / win back to the title screen (difficulty, continue).</summary>
        void ToTitle() { _settingsOpen = false; Arena.SetPhase(RunPhase.Title); ApplyPhase(); }

        void OpenSettings() { _settingsOpen = true; ApplyPhase(); }
        /// <summary>Closes the menu: a paused wave goes on, otherwise only the overlay disappears (closeSettings).</summary>
        void CloseSettings()
        {
            _settingsOpen = _testShopOpen = false;
            if (Arena.Phase == RunPhase.Paused) _ctx.Flow?.TogglePause();
            ApplyPhase();
        }

        /// <summary>Gear / Esc (toggleSettings): pauses a running wave; between waves the menu opens on top without stopping anything.</summary>
        void ToggleMenu()
        {
            var p = Arena.Phase;
            if (_settingsOpen || p == RunPhase.Paused) CloseSettings();
            else if (p == RunPhase.Playing) _ctx.Flow?.TogglePause();
            else if (p == RunPhase.Intermission) OpenSettings();
        }

        void ApplyPhase()
        {
            var p = Arena.Phase;
            _hud.SetVisible(true);   // the original keeps the HUD under every overlay, also under the title
            _start.SetVisible(p == RunPhase.Title);
            _inter.SetVisible(p == RunPhase.Intermission);
            _shop.SetVisible(p == RunPhase.Shop);
            _level.SetVisible(p == RunPhase.LevelUp);
            _chest.SetVisible(p == RunPhase.Chest);
            _pause.SetVisible(p == RunPhase.Paused || _settingsOpen);
            _over.SetVisible(p == RunPhase.GameOver);
            _win.SetVisible(p == RunPhase.Win);
            _testShop.SetVisible(_testShopOpen && (p == RunPhase.Paused || (_settingsOpen && !RunPhases.OutsideRun(p))));
        }

        void RefreshVisible() { foreach (var s in _all) if (s.Visible) s.Refresh(); }

        void Update()
        {
            if (Arena == null || !Arena.IsInitialised) return;
            _hud.Tick(Time.unscaledDeltaTime, Arena.Phase);
            if (Time.unscaledTime >= _nextRefresh) { _nextRefresh = Time.unscaledTime + 0.1f; RefreshVisible(); }
            HandleKeys();
        }

        static bool Typing()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            var go = es != null ? es.currentSelectedGameObject : null;
            var inp = go != null ? go.GetComponent<TMP_InputField>() : null;
            return inp != null && inp.isFocused;
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || Typing()) return;
            var flow = _ctx.Flow; var p = Arena.Phase;
            if (kb.mKey.wasPressedThisFrame) { Settings.MusicMuted = !Settings.MusicMuted; }
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_testShopOpen) { _testShopOpen = false; ApplyPhase(); }
                else if (p == RunPhase.Shop) flow?.CloseShop();
                else ToggleMenu();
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
