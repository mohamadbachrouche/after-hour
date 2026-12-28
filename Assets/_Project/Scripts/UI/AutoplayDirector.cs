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
    /// <c>-afterhourShowcase</c> (all vampire types + elites lined up),
    /// <c>-afterhourBenchmark &lt;file.json&gt;</c> + <c>-afterhourBenchSeconds &lt;s&gt;</c> (fps average and 1 % low),
    /// <c>-afterhourAudioProbe</c> (logs the loudness of the final audio mix every 2 s, to prove the build is not silent).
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
        bool _god, _jumped, _showcase, _showcaseDone, _diag;
        float _nextDiag;
        readonly FrameTiming[] _ft = new FrameTiming[1];
        static readonly string[] Markers = { "PlayerLoop", "FixedUpdate.ScriptRunBehaviourFixedUpdate", "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate",
            "PreLateUpdate.DirectorUpdateAnimationBegin", "PostLateUpdate.UpdateAllRenderers", "PostLateUpdate.FinishFrameRendering", "Gfx.WaitForPresentOnGfxThread", "GC.Collect",
            "PreLateUpdate.UpdateCanvasRectTransform", "PostLateUpdate.PlayerUpdateCanvases", "UGUI.Rendering.UpdateBatches", "Canvas.SendWillRenderCanvases", "PostLateUpdate.UpdateAudio",
            "Update.DirectorUpdate", "PreUpdate.PhysicsUpdate", "FixedUpdate.PhysicsFixedUpdate", "Physics.Processing", "Physics2D.Simulate", "PostLateUpdate.UpdateSubstance", "Initialization.PlayerUpdateTime",
            "WaitForTargetFPS", "Semaphore.WaitForSignal", "Gfx.WaitForGfxCommandsFromMainThread", "PostLateUpdate.PresentAfterDraw", "Inl_RenderCameraStack", "RenderPipelineManager.DoRenderLoop_Internal()" };
        Unity.Profiling.ProfilerRecorder[] _rec;
        float _showcaseAt;
        int _startWave;
        string _benchFile;   // null = log the result only (browser)
        bool _bench;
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
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterhourNoVsync") >= 0) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }
            if (!string.IsNullOrEmpty(ShotDir)) Directory.CreateDirectory(ShotDir);
            _start = Time.realtimeSinceStartup;
            _nextShot = 2f;
            _god = Array.IndexOf(Environment.GetCommandLineArgs(), "-afterhourGod") >= 0;
            int.TryParse(Arg("-afterhourStartWave"), out _startWave);
            _benchFile = Arg("-afterhourBenchmark");
            _benchSeconds = ArgF("-afterhourBenchSeconds", _benchSeconds);
            if (_benchFile != null) { _bench = true; _god = true; }
            _diag = Array.IndexOf(Environment.GetCommandLineArgs(), "-afterhourDiag") >= 0;
            _showcase = Array.IndexOf(Environment.GetCommandLineArgs(), "-afterhourShowcase") >= 0;
            if (_showcase) _god = true;
            ReadWebOptions();
            _audioProbe = Array.IndexOf(Environment.GetCommandLineArgs(), "-afterhourAudioProbe") >= 0;
        }

        /// <summary>
        /// Browser twin of the command-line flags (needs ?autoplay=1): <c>&amp;wave=29</c>, <c>&amp;god=1</c>,
        /// <c>&amp;bench=30</c> (seconds; the result goes to the browser console, there is no file to write).
        /// </summary>
        void ReadWebOptions()
        {
            if (int.TryParse(WebLaunch.Query("wave"), out var wave)) _startWave = wave;
            var god = WebLaunch.Query("god");
            if (god != null && god != "0") _god = true;
            if (float.TryParse(WebLaunch.Query("bench"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var secs) && secs > 0f)
            {
                _benchSeconds = secs; _bench = true; _god = true;
            }
        }

        bool _audioProbe; float _nextProbe = 2f;
        readonly float[] _probeBuf = new float[1024];

        /// <summary>Logs RMS and peak of the listener's output (both channels) – presentation-only diagnostics.</summary>
        void ProbeAudio()
        {
            float now = Time.realtimeSinceStartup - _start;
            if (now < _nextProbe) return;
            _nextProbe = now + 2f;
            double sum = 0; float peak = 0;
            for (int ch = 0; ch < 2; ch++)
            {
                AudioListener.GetOutputData(_probeBuf, ch);
                for (int i = 0; i < _probeBuf.Length; i++) { float v = _probeBuf[i]; sum += v * v; if (Mathf.Abs(v) > peak) peak = Mathf.Abs(v); }
            }
            float rms = Mathf.Sqrt((float)(sum / (2 * _probeBuf.Length)));
            int playing = 0; string music = "-";
            foreach (var src in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (src.isPlaying) playing++;
            }
            var ad = FindFirstObjectByType<AfterHour.Audio.AudioDirector>();
            if (ad != null && ad.Music.Playing)
            {
                var mp = ad.Music.Clock.Current;
                music = $"{AfterHour.Audio.AudioLibrary.TrackNameOf(ad.Music.CurrentBpm)}@{ad.Music.CurrentBpm} level={ad.Music.Level:F2} part={mp.PartName}({mp.PartKind}) beat={mp.Beat:F1}{(ad.Music.OriginalTempo ? " orig" : "")} {ad.Music.Own.DebugLine()} arenaTempo={Arena.Tempo:F2}";
            }
            else if (ad != null && ad.Music.Own.Active) music = ad.Music.Own.DebugLine();
            Debug.Log($"[AfterHour] AudioProbe t={now:F0}s rms={rms:F4} peak={peak:F3} sourcesPlaying={playing} music={music} sfxPlayed={ad?.PlayCount} phase={Arena.Phase}");
        }

        /// <summary>Gives the run a build roughly matching wave n, then starts that wave.</summary>
        void JumpToWave(int n)
        {
            (Arena.Get<IRunFlow>() as RunFlow)?.JumpToWave(n);
        }

        /// <summary>
        /// Report helper (-afterhourShowcase): clears the floor and lines up every vampire type, normal
        /// and elite, hypnotised (they dance) so one screenshot shows all silhouettes side by side.
        /// </summary>
        void Showcase()
        {
            var factory = Arena.Get<IVampireFactory>();
            if (factory == null) return;
            foreach (var v in new System.Collections.Generic.List<SimEntity>(Arena.Roster.Of(EntityKind.Vampire))) Arena.Get<ICombat>()?.Kill((HostileBody)v, false);
            string[] types = { "raver", "raver_glow", "raver_tank", "raver_thrower" };
            for (int i = 0; i < types.Length; i++)
                for (int e = 0; e < 2; e++)
                {
                    var o = VampireSpawnOptions.Default;
                    if (e == 1) { o.Elite = true; o.Scale = Arena.Config.Waves.eliteScale; o.HpMul = 50; }
                    else o.HpMul = 50;
                    var pos = new Vector2(200 + i * 80, 160 + e * 70);
                    var h = factory.SpawnVampire(types[i], pos, o);
                    if (h != null) h.HypnoUntil = Arena.SimTime + 999f;
                }
            var body = Arena.Get<IPlayerInfo>()?.Body;
            if (body != null) body.Position = new Vector2(320, 300);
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
            Debug.Log("[AfterHour] Benchmark " + json);
            if (_benchFile == null) return;   // browser: keep playing
            File.WriteAllText(_benchFile, json);
            Application.Quit();
        }

        void Update()
        {
            if (Arena == null || !Arena.IsInitialised) return;
            if (_audioProbe) ProbeAudio();
            if (!_jumped && _startWave > 1 && Arena.Phase == RunPhase.Playing) { _jumped = true; JumpToWave(_startWave); }
            if (_diag)
            {
                FrameTimingManager.CaptureFrameTimings();
                uint n = FrameTimingManager.GetLatestTimings(1, _ft);
                double step = Arena.StepMsAccum; int steps = Arena.StepCountAccum; Arena.StepMsAccum = 0; Arena.StepCountAccum = 0;
                if (_rec == null)
                {
                    _rec = new Unity.Profiling.ProfilerRecorder[Markers.Length];
                    for (int i = 0; i < Markers.Length; i++) _rec[i] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, Markers[i]);
                }
                if (Time.unscaledDeltaTime > 0.04f && Time.realtimeSinceStartup - _start > 3f)
                {
                    var sbm = new System.Text.StringBuilder("[AfterHour] MARKERS");
                    for (int i = 0; i < _rec.Length; i++) if (_rec[i].Valid && _rec[i].LastValue > 2_000_000) sbm.Append(' ').Append(Markers[i]).Append('=').Append((_rec[i].LastValue / 1e6).ToString("F1"));
                    Debug.Log(sbm.ToString());
                }
                if (Time.unscaledDeltaTime > 0.04f && Time.realtimeSinceStartup - _start > 3f)
                    Debug.Log($"[AfterHour] HITCH {Time.unscaledDeltaTime * 1000f:F0} ms t={Time.realtimeSinceStartup - _start:F1} alive={Arena.Roster.Count(EntityKind.Vampire)} sim={step:F1}ms/{steps} steps " +
                              (n > 0 ? $"cpuMain={_ft[0].cpuMainThreadFrameTime:F1} cpuRender={_ft[0].cpuRenderThreadFrameTime:F1} gpu={_ft[0].gpuFrameTime:F1}" : "no-frametiming"));
            }
            if (_diag && Time.realtimeSinceStartup > _nextDiag)
            {
                _nextDiag = Time.realtimeSinceStartup + 5f;
                var sb = new System.Text.StringBuilder("[AfterHour] DIAG ");
                sb.Append("t=").Append((int)(Time.realtimeSinceStartup - _start)).Append(" phase=").Append(Arena.Phase).Append(" wave=").Append(Arena.Run.Wave);
                foreach (EntityKind k in Enum.GetValues(typeof(EntityKind))) sb.Append(' ').Append(k).Append('=').Append(Arena.Roster.Count(k));
                sb.Append(" gos=").Append(FindObjectsByType<Transform>(FindObjectsSortMode.None).Length);
                sb.Append(" sched=").Append(Arena.Scheduler.Pending);
                sb.Append(" monoMB=").Append(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / (1024 * 1024));
                sb.Append(" dt=").Append((Time.unscaledDeltaTime * 1000f).ToString("F1"));
                Debug.Log(sb.ToString());
            }
            if (_showcase && !_showcaseDone && Arena.Phase == RunPhase.Playing && Arena.SimTime > 2.5f) { _showcaseDone = true; Showcase(); }
            if (_god) { var b = Arena.Get<IPlayerInfo>()?.Body; if (b != null && b.Hp > 0) b.Hp = b.MaxHp; }
            if (_bench)
            {
                float bt = Time.realtimeSinceStartup - _start;
                if (bt > _benchWarmup && Arena.Phase == RunPhase.Playing) { _frames.Add(Time.unscaledDeltaTime); _aliveSum += Arena.Roster.Count(EntityKind.Vampire); }
                if (bt > _benchWarmup + _benchSeconds) { FinishBenchmark(); _bench = false; }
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
