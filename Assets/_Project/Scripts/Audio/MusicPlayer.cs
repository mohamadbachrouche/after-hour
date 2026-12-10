using AfterHour.Art.Original;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>
    /// Plays Philipp's rendered tracks the way ClubAudio does. Silent on the first title screen; the first run start
    /// (Title to any other phase) starts the track of the run's tempo (130 HardHouse, 140 Trance, 150 Acid, 160 HardTechno)
    /// and it then keeps playing until the app closes: pause, game over, win and the title screen after a quit do not stop it.
    /// A fixed tempo loops the same file seamlessly; "Original Tempo" plays a random track (never the same twice in a
    /// row) for exactly one arrangement pass, then the next one, scheduled gapless on the audio clock.
    /// The master level is the original's: 0.45 during a wave and 0.12 in the intermission/shop (the files already carry
    /// the 0.45 and the 4.8 kHz club low-pass, so the source volume is musicVol x 1 or x 0.12/0.45), eased with the same
    /// time constants (0.2 s for the duck, 0.05 s for mute and volume). Muting only silences it: the track and the beat
    /// clock keep running so the lights stay in time. Presentation only: never writes to the simulation.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        /// <summary>Ducked level relative to the wave level (original 0.12 / 0.45).</summary>
        public const float DuckedVolume = 0.12f / 0.45f;
        public const float DuckTimeConstant = 0.2f, VolumeTimeConstant = 0.05f;
        const double StartDelay = 0.1;          // ClubAudio: startTime = currentTime + 0.1
        const double NextTrackLookahead = 8.0;  // seconds before the end of a pass: pick the next track and queue it gapless

        sealed class Voice
        {
            public AudioSource Src;
            public AudioClip Clip;
            public MusicSidecar Sc;
            public double Start, Length;
            public int Index;                    // index into AudioLibrary.TrackBpms
        }

        public MusicClock Clock { get; } = new MusicClock();
        /// <summary>Tempo of the track that plays now (0 before the first run start).</summary>
        public int CurrentBpm => _cur != null ? _cur.Sc.bpm : 0;
        public bool Playing => _cur != null;
        /// <summary>The player's own songs (Philipp's "eigene Songs"): while one plays it replaces the club tracks for ears, lights and (Original Tempo) the game tempo.</summary>
        public OwnSongs Own { get; private set; }
        /// <summary>Tempo the game follows in Original Tempo: the own song's beat tempo while it plays, else the club track's.</summary>
        public float TempoBpm => Own != null && Own.Active ? (float)(System.Math.Floor(Own.BeatBpm * 10 + 0.5) / 10) : CurrentBpm;
        /// <summary>True when the current run uses Original Tempo (random track per pass).</summary>
        public bool OriginalTempo => _orig;
        /// <summary>The level the sources are at right now (0 when muted, 1 at the wave level and music volume 100 %).</summary>
        public float Level => _gain;

        AudioSource[] _src;
        Arena _arena;
        AudioLibrary _lib;
        Voice _cur, _next;   // _old: the previous pass of Original Tempo, kept loaded until it has finished
        int _srcFlip;
        bool _orig, _ducked;
        int _lastPick = -1, _prepared;
        float _gain = -1f, _tc = VolumeTimeConstant, _lastVol = -1f, _synthMix = 1f;
        Voice _old;

        void Awake()
        {
            _src = new AudioSource[2];
            _src[0] = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
            _src[1] = gameObject.AddComponent<AudioSource>();
            foreach (var s in _src) { s.playOnAwake = false; s.spatialBlend = 0f; s.loop = false; s.volume = 0f; }
            Own = gameObject.AddComponent<OwnSongs>();
        }

        public void Bind(Arena arena, AudioLibrary library)
        {
            if (_arena != null) { _arena.Events.PhaseChanged -= OnPhase; _arena.Events.WaveStarted -= OnWave; }
            _arena = arena; _lib = library;
            Clock.Bind(arena);
            if (_arena == null) return;
            _arena.Events.PhaseChanged += OnPhase;
            _arena.Events.WaveStarted += OnWave;
            if (_arena.Phase != RunPhase.Title) BeginRun();   // bound mid-run (tests, autoplay racing the boot)
        }

        void OnDestroy()
        {
            if (_arena != null) { _arena.Events.PhaseChanged -= OnPhase; _arena.Events.WaveStarted -= OnWave; }
        }

        // ---------------------------------------------------------------- game phases (ClubAudio call sites)

        void OnWave(int w) { SetDucked(false); }                                 // startWave: duck(false)

        void OnPhase(RunPhase from, RunPhase to)
        {
            if (from == RunPhase.Title && to != RunPhase.Title) BeginRun();      // go(): setTempo + start
            switch (to)
            {
                case RunPhase.Intermission: SetDucked(true); break;              // enterIntermission: duck(true)
                case RunPhase.Title: SetDucked(false); break;                    // abortRun / newRun: duck(false)
                case RunPhase.Playing: if (from != RunPhase.Paused) SetDucked(false); break;
                // Shop / Chest / LevelUp happen inside the intermission, Paused / GameOver / Win keep the level (the original never changes it there)
            }
        }

        void SetDucked(bool on)
        {
            if (_ducked == on) return;
            _ducked = on; _tc = DuckTimeConstant;
        }

        /// <summary>
        /// setTempo, step one: decides the tempo of the coming run before it starts so the game tempo can follow it.
        /// Original Tempo picks the random track now (pickOrigBpm); a fixed tempo returns itself. The next <see cref="BeginRun"/> uses it.
        /// </summary>
        public int PrepareRun(bool originalTempo, int fixedBpm)
        {
            _prepared = originalTempo ? AudioLibrary.TrackBpms[PickOrigIndex()] : 0;
            int bpm = originalTempo ? _prepared : fixedBpm;
            Own.SetRunTempo(originalTempo, bpm);                                  // own songs fit the run tempo (or keep theirs)
            return originalTempo && Own.Active ? Mathf.RoundToInt(TempoBpm) : bpm;   // Original Tempo + own song: the song's tempo (ClubAudio.tempo())
        }

        void BeginRun()
        {
            bool orig = AudioPrefs.OriginalTempo;
            int bpm = _prepared > 0 && orig ? _prepared : (orig ? AudioLibrary.TrackBpms[PickOrigIndex()] : NearestPreset(_arena != null && _arena.Run != null ? _arena.Run.BpmPreset : 140));
            _prepared = 0;
            // setTempo returns early when the same fixed tempo already plays: the music just carries on
            if (_cur != null && !orig && !_orig && _cur.Sc.bpm == bpm) return;
            _orig = orig;
            StartTrack(bpm);
        }

        // pickOrigBpm: random index, never the same as the track last played
        int PickOrigIndex() => PickOrig(_lastPick, n => Random.Range(0, n));

        /// <summary>pickOrigBpm: a random track index that differs from <paramref name="last"/> (-1 = none yet); <paramref name="next"/>(n) returns 0..n-1.</summary>
        public static int PickOrig(int last, System.Func<int, int> next)
        {
            int n = AudioLibrary.TrackBpms.Length, i;
            do { i = next(n); } while (i == last && n > 1);
            return i;
        }

        // ---------------------------------------------------------------- playback

        Voice MakeVoice(int bpm, double start)
        {
            AudioClip clip = null;
            MusicSidecar sc;
            if (_lib != null) _lib.TryGetMusic(bpm, out clip, out sc); else sc = MusicSidecar.Default(bpm);
            var v = new Voice { Clip = clip, Sc = sc, Start = start, Index = System.Array.IndexOf(AudioLibrary.TrackBpms, sc.bpm) };
            v.Length = clip != null ? (double)clip.samples / clip.frequency : sc.LoopSeconds;
            v.Src = _src[_srcFlip]; _srcFlip ^= 1;
            v.Src.Stop();
            v.Src.clip = clip;
            v.Src.loop = !_orig;
            v.Src.volume = Mathf.Max(0f, _gain);
            if (clip != null) v.Src.PlayScheduled(start);   // no clip: the clock still runs so the lights keep time
            return v;
        }

        void StartTrack(int bpm)
        {
            Release(_cur); Release(_next); Release(_old); _next = null; _old = null;
            _cur = MakeVoice(bpm, AudioSettings.dspTime + StartDelay);
            _lastPick = _cur.Index;
            Clock.Begin(_cur.Sc, _cur.Start);
        }

        void Release(Voice v)
        {
            if (v == null || v.Src == null) return;
            v.Src.Stop(); v.Src.clip = null;   // the clips stay decoded (preloaded by the importer): switching tracks never hitches
        }

        /// <summary>Moves Original Tempo on to the next track when a pass is over (gapless). Safe to call more than once per frame.</summary>
        void Advance(double dsp)
        {
            if (_cur == null || !_orig) return;
            double end = _cur.Start + _cur.Length;
            if (_next == null && dsp > end - NextTrackLookahead)
            {
                int i = PickOrigIndex();
                _next = MakeVoice(AudioLibrary.TrackBpms[i], end);
            }
            if (_next != null && dsp >= _next.Start)
            {
                var old = _cur;
                _cur = _next; _next = null;
                _lastPick = _cur.Index;
                Clock.Begin(_cur.Sc, _cur.Start);
                Release(_old); _old = old;
            }
        }

        /// <summary>The light show's view of the music right now (Running = false before the first run start).</summary>
        public MusicPos Sample()
        {
            if (Own.Active) return Own.Sample(AudioSettings.dspTime);
            if (_cur == null) return default;
            double dsp = AudioSettings.dspTime;
            Advance(dsp);
            return Clock.Sample(dsp);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float vol = AudioPrefs.MusicOn ? AudioPrefs.MusicVolume : 0f;     // mute / volume: 0.05 s, duck: 0.2 s (set where they change)
            if (!Mathf.Approximately(vol, _lastVol)) { _lastVol = vol; _tc = VolumeTimeConstant; }
            float target = vol * (_ducked ? DuckedVolume : 1f);
            if (_gain < 0f) _gain = target;
            else
            {
                _gain += (target - _gain) * (1f - Mathf.Exp(-dt / _tc));
                if (Mathf.Abs(target - _gain) < 1e-4f) _gain = target;
            }
            // an own song replaces the club track: its source plays, the track keeps running silently (synthBus fades with 0.05 s)
            float mixTarget = Own.Active ? 0f : 1f;
            _synthMix += (mixTarget - _synthMix) * (1f - Mathf.Exp(-dt / VolumeTimeConstant));
            if (Mathf.Abs(mixTarget - _synthMix) < 1e-3f) _synthMix = mixTarget;
            Own.Volume = Mathf.Max(0f, _gain);
            if (_cur != null && _cur.Src != null) _cur.Src.volume = _gain * _synthMix;
            if (_next != null && _next.Src != null) _next.Src.volume = _gain * _synthMix;

            if (Own.Active) Clock.TickExternal(Own.Sample(AudioSettings.dspTime), Own.SongSerial);
            if (_cur == null) return;
            double dsp = AudioSettings.dspTime;
            Advance(dsp);
            if (_old != null && dsp > _old.Start + _old.Length + 2.0) { Release(_old); _old = null; }
            if (!Own.Active) Clock.Tick(dsp);
        }

        /// <summary>The song map (Music.timeline()): per-bar part kinds and the current bar of the own song or of the club track; false before any music.</summary>
        public bool Timeline(out SongPart[] kinds, out double bar)
        {
            if (Own.Active && Own.Timeline(out kinds, out bar)) return true;
            kinds = null; bar = 0;
            if (_cur == null || _cur.Sc == null || _cur.Sc.parts == null) return false;
            int total = _cur.Sc.totalBars;
            kinds = new SongPart[total];
            foreach (var p in _cur.Sc.parts)
                for (int i = 0; i < p.bars && p.startBar + i < total; i++)
                    kinds[p.startBar + i] = p.kind == "breakdown" ? SongPart.Breakdown : p.kind == "buildup" ? SongPart.Buildup : p.kind == "drop" ? SongPart.Drop : SongPart.Normal;
            bar = Clock.Sample(AudioSettings.dspTime).Beat / 4.0 % total;
            return true;
        }

        public static int NearestPreset(int bpm)
        {
            var p = AudioLibrary.TrackBpms;
            int best = p[0], bd = int.MaxValue;
            for (int i = 0; i < p.Length; i++)
            {
                int d = Mathf.Abs(p[i] - bpm);
                if (d < bd) { bd = d; best = p[i]; }
            }
            return best;
        }
    }
}
