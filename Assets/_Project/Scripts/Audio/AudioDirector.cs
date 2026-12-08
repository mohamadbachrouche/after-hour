using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>
    /// Entry point of the audio layer. The shell adds it to a GameObject and calls <see cref="Bind"/>
    /// with the arena. It turns <c>arena.Events.CueRaised</c>, phase and wave events into one-shot SFX
    /// through a small pool of AudioSources (per-sound voice limit, minimum gap, pitch jitter, no
    /// allocations per play), owns the <see cref="MusicPlayer"/> and exposes the beat clock.
    /// Listens only; never changes the simulation. Mutes itself while Time.timeScale is far above 1
    /// (ML training / fast simulation) so nothing machine-guns.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public const int PoolSize = 24;
        const float PitchJitter = 0.05f;
        const float ArenaWidthPx = 640f;   // TODO(config): sim arena width in px (web game: 640)
        const float PanAmount = 0.5f;
        const float MaxTimeScale = 1.5f;
        const float DedupeGapSeconds = 0.12f;   // same sound from two sources (cue + event) within this window plays once

        public MusicPlayer Music { get; private set; }
        public MusicClock Clock => Music != null ? Music.Clock : null;
        /// <summary>Section of the playing music for the lights (kind + progress).</summary>
        public SectionInfo CurrentSection => Music != null ? Music.CurrentSection : default;

        Arena _arena;
        AudioLibrary _lib;
        AudioSource[] _pool;
        int[] _poolSlot;
        float[] _poolStart, _poolEnd;
        AudioClip[] _clips;          // by SfxMap slot
        float[] _lastPlay;           // by slot (unscaled seconds)
        int _slotWin, _slotGameOver, _slotLevelUp, _slotWaveStart, _slotWaveClear, _slotPhase2;

        // ---- settings (static hook, see AudioPrefs) -------------------------------------------------
        public static void SetMusicVolume(float v) => AudioPrefs.SetMusicVolume(v);
        public static void SetSfxVolume(float v) => AudioPrefs.SetSfxVolume(v);
        public static void SetMusicOn(bool on) => AudioPrefs.SetMusicOn(on);

        void Awake()
        {
            _lib = AudioLibrary.Load();
            int n = SfxMap.Defs.Length;
            _clips = new AudioClip[n];
            _lastPlay = new float[n];
            for (int i = 0; i < n; i++) { _lastPlay[i] = -10f; if (_lib != null) _clips[i] = _lib.FindSfx(SfxMap.Defs[i].Id); }
            _slotWin = SfxMap.SlotOf("win"); _slotGameOver = SfxMap.SlotOf("gameover");
            _slotLevelUp = SfxMap.SlotOf("levelup"); _slotWaveStart = SfxMap.SlotOf("wavestart");
            _slotWaveClear = SfxMap.SlotOf("waveclear"); _slotPhase2 = SfxMap.SlotOf("phase2");

            _pool = new AudioSource[PoolSize];
            _poolSlot = new int[PoolSize]; _poolStart = new float[PoolSize]; _poolEnd = new float[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Sfx" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0f; s.loop = false;
                _pool[i] = s; _poolSlot[i] = -1;
            }

            var mgo = new GameObject("Music");
            mgo.transform.SetParent(transform, false);
            mgo.AddComponent<AudioSource>();
            Music = mgo.AddComponent<MusicPlayer>();
        }

        /// <summary>Connects to an arena (call once from the shell; calling again re-binds).</summary>
        public void Bind(Arena arena)
        {
            Unbind();
            _arena = arena;
            if (_arena == null) return;
            var e = _arena.Events;
            e.CueRaised += OnCue;
            e.PhaseChanged += OnPhase;
            e.WaveStarted += OnWaveStarted;
            e.WaveCleared += OnWaveCleared;
            e.LevelUp += OnLevelUp;
            e.BossPhaseChanged += OnBossPhase;
            Music.Bind(arena, _lib);
        }

        void Unbind()
        {
            if (_arena == null) return;
            var e = _arena.Events;
            e.CueRaised -= OnCue;
            e.PhaseChanged -= OnPhase;
            e.WaveStarted -= OnWaveStarted;
            e.WaveCleared -= OnWaveCleared;
            e.LevelUp -= OnLevelUp;
            e.BossPhaseChanged -= OnBossPhase;
            _arena = null;
        }

        void OnDestroy() { Unbind(); }

        // ---- event handlers --------------------------------------------------------------------------
        void OnCue(Cue cue, Vector2 at)
        {
            int slot = _cueSlots[(int)cue];
            if (slot >= 0) Play(slot, at.x);
        }

        void OnPhase(RunPhase from, RunPhase to)
        {
            if (to == RunPhase.GameOver) Play(_slotGameOver, ArenaWidthPx * 0.5f);
            else if (to == RunPhase.Win) Play(_slotWin, ArenaWidthPx * 0.5f);
        }

        void OnWaveStarted(int w) => Play(_slotWaveStart, ArenaWidthPx * 0.5f);
        void OnWaveCleared(int w) => Play(_slotWaveClear, ArenaWidthPx * 0.5f);
        void OnLevelUp(int l) => Play(_slotLevelUp, ArenaWidthPx * 0.5f);
        void OnBossPhase(int p) { if (p >= 2) Play(_slotPhase2, ArenaWidthPx * 0.5f); }

        // cue -> slot table, built once for all instances (read-only afterwards)
        static readonly int[] _cueSlots = BuildCueSlots();
        static int[] BuildCueSlots()
        {
            var cues = (Cue[])System.Enum.GetValues(typeof(Cue));
            int max = 0;
            for (int i = 0; i < cues.Length; i++) if ((int)cues[i] > max) max = (int)cues[i];
            var t = new int[max + 1];
            for (int i = 0; i < t.Length; i++) t[i] = -1;
            for (int i = 0; i < cues.Length; i++) t[(int)cues[i]] = SfxMap.SlotOf(SfxMap.IdFor(cues[i]));
            return t;
        }

        // ---- playback --------------------------------------------------------------------------------
        /// <summary>Plays a sound by id at a screen-x position in sim pixels (for panning). For UI / shell use.</summary>
        public void PlayId(string id, float simX = ArenaWidthPx * 0.5f)
        {
            int slot = SfxMap.SlotOf(id);
            if (slot >= 0) Play(slot, simX);
        }

        void Play(int slot, float simX)
        {
            if (slot < 0 || _clips == null) return;
            var clip = _clips[slot];
            if (clip == null || Time.timeScale > MaxTimeScale) return;
            float vol = AudioPrefs.SfxVolume;
            if (vol <= 0f) return;

            var def = SfxMap.Defs[slot];
            float now = Time.unscaledTime;
            float gap = Mathf.Max(def.MinGapMs * 0.001f, DedupeGapSeconds * 0.5f);
            if (now - _lastPlay[slot] < gap) return;
            _lastPlay[slot] = now;

            // voice allocation: free voice if the per-sound limit allows, else steal the oldest of this sound
            int active = 0, oldestSame = -1, free = -1, oldestAny = 0;
            for (int i = 0; i < PoolSize; i++)
            {
                bool busy = _poolEnd[i] > now && _poolSlot[i] >= 0;
                if (!busy) { if (free < 0) free = i; continue; }
                if (_poolStart[i] < _poolStart[oldestAny]) oldestAny = i;
                if (_poolSlot[i] == slot)
                {
                    active++;
                    if (oldestSame < 0 || _poolStart[i] < _poolStart[oldestSame]) oldestSame = i;
                }
            }
            int v;
            if (active >= def.Voices) v = oldestSame;
            else if (free >= 0) v = free;
            else v = oldestAny;

            float pitch = 1f + (Hash(now, slot) - 0.5f) * 2f * PitchJitter;
            var s = _pool[v];
            s.clip = clip;
            s.pitch = pitch;
            s.volume = vol * def.Gain;
            s.panStereo = Mathf.Clamp((simX / ArenaWidthPx - 0.5f) * 2f, -1f, 1f) * PanAmount;
            s.Play();
            _poolSlot[v] = slot; _poolStart[v] = now; _poolEnd[v] = now + clip.length / pitch;
        }

        // presentation-only jitter: a cheap deterministic hash (the sim RNG is off limits for audio)
        static float Hash(float t, int slot)
        {
            unchecked
            {
                uint h = (uint)(t * 1000f) * 2654435761u ^ (uint)(slot + 1) * 40503u;
                h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }
    }
}
