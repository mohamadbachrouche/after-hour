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
    /// <c>-afterhourQuitAfter &lt;s&gt;</c>, <c>-afterhourTimeScale &lt;x&gt;</c>,
    /// <c>-afterhourStartWave &lt;n&gt;</c> (jump to a wave with a matching late-run build),
    /// <c>-afterhourGod</c> (player cannot die – for screenshots/benchmarks),
    /// <c>-afterhourBenchmark &lt;file.json&gt;</c> + <c>-afterhourBenchSeconds &lt;s&gt;</c> (fps average and 1 % low).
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
        bool _god, _jumped;
        int _startWave;
        string _benchFile;
        float _benchSeconds = 30f, _benchWarmup = 4f;
        readonly System.Collections.Generic.List<float> _frames = new System.Collections.Generic.List<float>(8192);
        long _aliveSum;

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
            _god = Array.IndexOf(Environment.GetCommandLineArgs(), "-afterhourGod") >= 0;
            int.TryParse(Arg("-afterhourStartWave"), out _startWave);
            _benchFile = Arg("-afterhourBenchmark");
            _benchSeconds = ArgF("-afterhourBenchSeconds", _benchSeconds);
            if (_benchFile != null) _god = true;
        }

        /// <summary>Gives the run a build roughly matching wave n, then starts that wave.</summary>
        void JumpToWave(int n)
        {
            var flow = Arena.Get<IRunFlow>() as RunFlow;
            if (flow == null || n <= 1) return;
            var run = Arena.Run;
            string[] ups = { "u_dmg", "u_atk", "u_hp", "u_pdmg", "u_armor", "u_range", "u_crit" };
            for (int i = 0; i < n; i++) run.Picks.Add(new UpgradePick(ups[i % ups.Length], Mathf.Min(4, n / 10)));
            run.Level = n; run.Recalc();
            var body = Arena.Get<IPlayerInfo>()?.Body;
            if (body != null) { body.MaxHp = run.Stats.maxHp; body.Hp = body.MaxHp; }
            foreach (var v in new System.Collections.Generic.List<SimEntity>(Arena.Roster.Of(EntityKind.Vampire))) Arena.Get<ICombat>()?.Kill((HostileBody)v, false);
            flow.StartWave(n);
        }

        void FinishBenchmark()
        {
            var sorted = new System.Collections.Generic.List<float>(_frames); sorted.Sort();
            float total = 0; foreach (var f in _frames) total += f;
            int worstCount = Mathf.Max(1, sorted.Count / 100);
            float worst = 0; for (int i = sorted.Count - worstCount; i < sorted.Count; i++) worst += sorted[i];
            var json = "{" + string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "\"wave\":{0},\"frames\":{1},\"avgFps\":{2:F1},\"onePercentLowFps\":{3:F1},\"avgAlive\":{4:F1},\"resolution\":\"{5}x{6}\",\"vSync\":{7}",
                Arena.Run.Wave, _frames.Count, _frames.Count / Mathf.Max(0.001f, total), worstCount / Mathf.Max(0.001f, worst),
                _aliveSum / (float)Mathf.Max(1, _frames.Count), Screen.width, Screen.height, QualitySettings.vSyncCount) + "}";
            File.WriteAllText(_benchFile, json);
            Debug.Log("[AfterHour] Benchmark " + json);
            Application.Quit();
        }

        void Update()
        {
            if (Arena == null || !Arena.IsInitialised) return;
            if (!_jumped && _startWave > 1 && Arena.Phase == RunPhase.Playing) { _jumped = true; JumpToWave(_startWave); }
            if (_god) { var b = Arena.Get<IPlayerInfo>()?.Body; if (b != null && b.Hp > 0) b.Hp = b.MaxHp; }
            if (_benchFile != null)
            {
                float bt = Time.realtimeSinceStartup - _start;
                if (bt > _benchWarmup && Arena.Phase == RunPhase.Playing) { _frames.Add(Time.unscaledDeltaTime); _aliveSum += Arena.Roster.Count(EntityKind.Vampire); }
                if (bt > _benchWarmup + _benchSeconds) { FinishBenchmark(); _benchFile = null; }
            }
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
