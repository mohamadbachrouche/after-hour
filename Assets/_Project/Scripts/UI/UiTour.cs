using System;
using System.Collections;
using System.IO;
using AfterHour.Core;
using AfterHour.Items;
using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// Debug aid for screenshots: with <c>-afterhourUiTour -afterhourShots &lt;dir&gt;</c> it walks through every
    /// screen of the HTML-style UI (start, settings, HUD, pause, level-up, intermission, shop, chest, boss HUD, test
    /// shop, game over, win) and saves one PNG per screen, then quits. Options: <c>-afterhourLang de|en</c>,
    /// <c>-afterhourTourWave n</c>. It drives the run like a player (IRunFlow) and only pokes run numbers
    /// (marks/xp/wave) to get interesting states. Never active without the flag.
    /// </summary>
    public sealed class UiTour : MonoBehaviour
    {
        public const string Flag = "-afterhourUiTour";
        public static bool Requested { get { foreach (var a in Environment.GetCommandLineArgs()) if (a == Flag) return true; return false; } }

        UIRoot _ui; Arena _a; string _dir; int _n;

        public static void Attach(UIRoot ui)
        {
            var t = ui.gameObject.AddComponent<UiTour>(); t._ui = ui; t._a = ui.Arena;
        }

        void Start()
        {
            _dir = AutoplayDirector.Arg("-afterhourShots") ?? Path.Combine(Application.persistentDataPath, "uitour");
            Directory.CreateDirectory(_dir);
            StartCoroutine(Run());
        }

        IEnumerator Shot(string name, float wait = 1.4f)
        {
            yield return new WaitForSecondsRealtime(wait);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"{_n++:00}_{name}.png"));
            yield return new WaitForSecondsRealtime(0.4f);
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            var flow = _a.Get<IRunFlow>(); var rf = _a.Get<RunFlow>();
            string lang = AutoplayDirector.Arg("-afterhourLang") ?? "en";
            int.TryParse(AutoplayDirector.Arg("-afterhourTourWave"), out int tourWave);
            Settings.Language = lang;
            yield return Shot("start");
            _ui.HoverDifficultyForTour(4); yield return Shot("start_hint", 0.6f);
            _ui.HoverDifficultyForTour(3); yield return Shot("start_hint_hard", 0.6f); _ui.HoverDifficultyForTour(-1);
            _ui.OpenSettingsForTour(true); yield return Shot("settings", 0.8f); _ui.OpenSettingsForTour(false);
            _ui.StartRunForTour();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("wave1", 2.5f);
            _a.Run.AddMarks(240); _a.Run.GainXp(_a.Run.XpNeeded + 1);
            flow.TogglePause(); yield return Shot("pause", 1.0f);
            Settings.TestMode = true; yield return Shot("pause_test", 0.6f);
            _ui.OpenTestShopForTour(true); yield return Shot("testshop", 1.0f); _ui.OpenTestShopForTour(false);
            Settings.TestMode = false;
            flow.TogglePause();
            if (tourWave > 0) _a.Run.Wave = tourWave;
            flow.WaveCleared(); yield return new WaitForSecondsRealtime(0.3f);
            if (_a.Phase == RunPhase.LevelUp) { yield return Shot("levelup"); for (int i = 0; i < 6 && _a.Phase == RunPhase.LevelUp; i++) { flow.PickLevelUp(0); yield return null; } }
            yield return Shot("intermission");
            flow.OpenShop(); yield return Shot("shop");
            flow.Buy(0); yield return Shot("shop_bought", 0.6f);
            flow.CloseShop();
            int bossWave = 0;
            for (int w = 1; w < 80; w++) if (_a.Config.Waves.IsBossWave(w)) { bossWave = w; break; }
            if (bossWave > 0)
            {
                _a.Run.Wave = bossWave - 1; flow.ContinueToNextWave();
                yield return Shot("boss", 5f);
                flow.TogglePause(); yield return Shot("pause_items", 1f); flow.TogglePause();
                flow.WaveCleared(); yield return new WaitForSecondsRealtime(0.3f);
                for (int i = 0; i < 6 && _a.Phase == RunPhase.LevelUp; i++) { flow.PickLevelUp(0); yield return null; }
                rf?.OpenChestNow(); yield return Shot("chest");
                flow.PickChest(-1);
            }
            flow.GameOver(); yield return Shot("gameover");
            _a.SetPhase(RunPhase.Win); yield return Shot("win");
            Application.Quit();
        }
    }
}
