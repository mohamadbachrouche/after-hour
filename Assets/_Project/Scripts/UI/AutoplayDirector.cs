using System;
using System.IO;
using AfterHour.Core;
using AfterHour.Items;
using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// Autoplay driver for the built game (SPEC §6): when the game is started with
    /// <c>-afterhourAutoplay</c> the bot brain plays and this component makes the menu decisions
    /// (level-up, shop, chest, next wave) with <see cref="BotRunDecider"/>. Optional flags:
    /// <c>-afterhourShots &lt;dir&gt;</c> (periodic screenshots), <c>-afterhourShotEvery &lt;s&gt;</c>,
    /// <c>-afterhourQuitAfter &lt;s&gt;</c>, <c>-afterhourTimeScale &lt;x&gt;</c>.
    /// Presentation-side only: it calls IRunFlow like a player would.
    /// </summary>
    public sealed class AutoplayDirector : MonoBehaviour
    {
        public Arena Arena;
        public string ShotDir;
        public float ShotEvery = 0f, QuitAfter = 0f, TimeScale = 1f;
        readonly BotRunDecider _decider = new BotRunDecider { ContinueEndlessAfterWin = true };
        float _nextShot, _start;
        int _shotIndex;

        public static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        static float ArgF(string name, float d) => float.TryParse(Arg(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;

        void Start()
        {
            ShotDir = Arg("-afterhourShots") ?? ShotDir;
            ShotEvery = ArgF("-afterhourShotEvery", ShotEvery > 0 ? ShotEvery : 5f);
            QuitAfter = ArgF("-afterhourQuitAfter", QuitAfter);
            TimeScale = ArgF("-afterhourTimeScale", TimeScale);
            Time.timeScale = TimeScale;
            if (!string.IsNullOrEmpty(ShotDir)) Directory.CreateDirectory(ShotDir);
            _start = Time.realtimeSinceStartup;
            _nextShot = 2f;
        }

        void Update()
        {
            if (Arena == null || !Arena.IsInitialised) return;
            if (Arena.Phase != RunPhase.Playing && Arena.Phase != RunPhase.Title && Arena.Phase != RunPhase.GameOver)
                _decider.Decide(Arena);
            float t = Time.realtimeSinceStartup - _start;
            if (!string.IsNullOrEmpty(ShotDir) && ShotEvery > 0 && t >= _nextShot)
            {
                _nextShot = t + ShotEvery;
                var name = $"{_shotIndex++:000}_w{Arena.Run.Wave:00}_{Arena.Phase}.png";
                ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, name));
            }
            if (QuitAfter > 0 && t >= QuitAfter) Application.Quit();
        }
    }
}
