using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>
    /// Plays the pre-rendered club loop for the run's BPM preset (130/140/150/160), ducks it with a
    /// lowpass in Title/Intermission/Shop/Chest/LevelUp/Pause (original: music level 0.12 vs 0.45 and a
    /// dull filter), does a record-scratch stop on game over, and drives the <see cref="MusicClock"/>.
    /// The music keeps running silently when switched off so lights and beats stay in sync.
    /// Presentation only: never writes to the simulation.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class MusicPlayer : MonoBehaviour
    {
        public const float NormalCutoff = 22000f, DuckedCutoff = 900f;
        /// <summary>Ducked volume relative to normal (original 0.12 / 0.45).</summary>
        public const float DuckedVolume = 0.27f;
        const float DuckFadeSeconds = 0.6f, ScratchSeconds = 0.9f;
        static readonly int[] Presets = { 130, 140, 150, 160 };

        enum State { Idle, Playing, Scratching }

        public MusicClock Clock { get; } = new MusicClock();
        /// <summary>Section of the playing track (for lights / shake).</summary>
        public SectionInfo CurrentSection => Clock.CurrentSection;
        public int CurrentBpm => _bpm;

        AudioSource _src;
        AudioLowPassFilter _lp;
        Arena _arena;
        AudioLibrary _lib;
        string _selection;
        // the Neon loops are mastered ~1.5 dB quieter than the Bunker loops (measured, tools/audio/analyse_music.py):
        // level-match so switching styles does not change the loudness
        const float NeonGain = 1.19f;
        static float ThemeGain => ThemePrefs.IsNeon ? NeonGain : 1f;
        static string CurrentTheme => ThemePrefs.IsNeon ? AudioLibrary.NeonTheme : AudioLibrary.BunkerTheme;
        State _state;
        int _bpm;
        float _duck, _duckTarget;
        float _scratchT;

        void Awake()
        {
            _src = GetComponent<AudioSource>();
            _src.playOnAwake = false; _src.loop = true; _src.spatialBlend = 0f;
            _lp = GetComponent<AudioLowPassFilter>();
            if (_lp == null) _lp = gameObject.AddComponent<AudioLowPassFilter>();
            _lp.cutoffFrequency = NormalCutoff;
        }

        public void Bind(Arena arena, AudioLibrary library)
        {
            if (_arena != null) _arena.Events.PhaseChanged -= OnPhase;
            _arena = arena; _lib = library;
            Clock.Bind(arena);
            if (_arena == null) return;
            _arena.Events.PhaseChanged += OnPhase;
            ApplyPhase(_arena.Phase, RunPhase.Title);
        }

        void OnDestroy() { if (_arena != null) _arena.Events.PhaseChanged -= OnPhase; }

        void OnPhase(RunPhase from, RunPhase to) => ApplyPhase(to, from);

        void ApplyPhase(RunPhase to, RunPhase from)
        {
            switch (to)
            {
                case RunPhase.GameOver:
                    if (_state == State.Playing) { _state = State.Scratching; _scratchT = 0f; }
                    break;
                case RunPhase.Playing:
                case RunPhase.Win:
                    _duckTarget = 0f; EnsurePlaying();
                    break;
                default: // Title, LevelUp, Intermission, Shop, Chest, Paused
                    _duckTarget = 1f; EnsurePlaying();
                    break;
            }
        }

        void EnsurePlaying()
        {
            int want = NearestPreset(_arena != null ? _arena.Run.BpmPreset : 140);
            if (_state == State.Playing && want == _bpm) return;
            StartTrack(want);
        }

        void StartTrack(int bpm)
        {
            _bpm = bpm;
            MusicSidecar sc;
            AudioClip clip = null;
            // club theme picks the set (Neon = overnight sounds, Bunker = techno), the player picks one of its 3 tracks,
            // the difficulty picks the BPM version
            string theme = CurrentTheme, track = AudioPrefs.Track(theme);
            _selection = theme + "/" + track;
            if (_lib != null) _lib.TryGetMusic(bpm, theme, track, out clip, out sc); else sc = MusicSidecar.Default(bpm);
            double start = UnityEngine.AudioSettings.dspTime + 0.1;
            _src.Stop();
            _src.pitch = 1f;
            _src.clip = clip;
            double loop = sc.loopSeconds;
            if (clip != null)
            {
                _src.PlayScheduled(start);
                loop = (double)clip.samples / clip.frequency;
            }
            Clock.Begin(sc, start, loop);   // no clip -> the clock still runs so lights keep time
            _state = State.Playing;
        }

        void Update()
        {
            if (_arena == null) return;
            float dt = Time.unscaledDeltaTime;

            if (_state == State.Playing)
            {
                // switching difficulty on the title screen swaps the track
                int want = NearestPreset(_arena.Run.BpmPreset);
                if (want != _bpm && (_arena.Phase == RunPhase.Title || _arena.Phase == RunPhase.Playing)) StartTrack(want);
                // club style or track changed in the settings (also mid-run): swap right away, same tempo
                else if (_selection != CurrentTheme + "/" + AudioPrefs.Track(CurrentTheme)) StartTrack(_bpm);
            }

            _duck = Mathf.MoveTowards(_duck, _duckTarget, dt / DuckFadeSeconds);
            float vol = AudioPrefs.MusicOn ? AudioPrefs.MusicVolume * ThemeGain * Mathf.Lerp(1f, DuckedVolume, _duck) : 0f;
            _lp.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(NormalCutoff), Mathf.Log(DuckedCutoff), _duck));

            if (_state == State.Scratching)
            {
                _scratchT += dt;
                float k = Mathf.Clamp01(_scratchT / ScratchSeconds);
                _src.pitch = Mathf.Lerp(1f, 0.05f, k * k);   // record slows to a halt
                vol *= 1f - k;
                if (k >= 1f) { _src.Stop(); _src.pitch = 1f; Clock.Stop(); _state = State.Idle; }
            }
            _src.volume = vol;

            if (_state != State.Idle) Clock.Tick(UnityEngine.AudioSettings.dspTime);
        }

        public static int NearestPreset(int bpm)
        {
            int best = Presets[0], bd = int.MaxValue;
            for (int i = 0; i < Presets.Length; i++)
            {
                int d = Mathf.Abs(Presets[i] - bpm);
                if (d < bd) { bd = d; best = Presets[i]; }
            }
            return best;
        }
    }
}
