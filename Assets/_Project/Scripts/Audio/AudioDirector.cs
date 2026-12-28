using System.Collections.Generic;
using AfterHour.Art.Original;
using AfterHour.Boss;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>
    /// Entry point of the audio layer. The shell adds it to a GameObject and calls <see cref="Bind"/> with the arena.
    /// It turns <c>arena.Events.CueRaised</c>, phase and level-up events into Philipp's rendered one-shot SFX
    /// (the same sound at the same call sites as his <c>sfx('name')</c> calls) through a pool of AudioSources
    /// (per-sound rate limit = his MIN_GAP, no allocations per play), owns the <see cref="MusicPlayer"/> and reports the
    /// music position to the light show. Listens only; never changes the simulation. Silent while Time.timeScale is far
    /// above 1 (ML training / fast simulation) so nothing machine-guns.
    /// Cues that need context are refined here: EnemyHit on the boss is <c>bosshit</c>, a whirl swing plays <c>whirl</c>
    /// instead of <c>katana</c>, the Subwoofer cue also fires for every small blast and only the wave shot / Subwoofer
    /// ability sound, the boss-coffin cue sounds only when he leaves it, his death only on the last wave sounds.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public const int PoolSize = 24;
        const float PanAmount = 0.5f;      // Unity-only sounds only; the original is mono / centred
        const float MaxTimeScale = 1.5f;

        public MusicPlayer Music { get; private set; }
        /// <summary>Beat clock of the playing track.</summary>
        public MusicClock Clock => Music != null ? Music.Clock : null;

        /// <summary>The music position for the light show (<c>OriginalStage.Music</c>): Running = false before the first run start.</summary>
        public MusicPos SampleMusic() => Music != null ? Music.Sample() : default;

        Arena _arena;
        AudioLibrary _lib;
        AudioSource[] _pool;
        int[] _poolSlot;
        float[] _poolStart, _poolEnd;
        AudioClip[] _clips;          // by SfxMap slot
        float[] _lastPlay;           // by slot (unscaled seconds)
        int _slotWin, _slotGameOver, _slotSecond, _slotWhirl, _slotKatana, _slotBosshit, _slotWaveshot, _slotPetrify, _slotCoffin;
        System.Random _jitter = new System.Random(7);

        // cues whose sound depends on what the same call does next: played at the end of the frame
        bool _katanaPending, _katanaWhirl; float _katanaX;
        readonly List<Vector2> _subPending = new List<Vector2>();
        bool _lastHitBoss;
        /// <summary>Sounds played since the start (tests / the probe).</summary>
        public int PlayCount { get; private set; }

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
            _slotWin = SfxMap.SlotOf("win"); _slotGameOver = SfxMap.SlotOf("gameover"); _slotSecond = SfxMap.SlotOf("second");
            _slotWhirl = SfxMap.SlotOf("whirl"); _slotKatana = SfxMap.SlotOf("katana"); _slotBosshit = SfxMap.SlotOf("bosshit");
            _slotWaveshot = SfxMap.SlotOf("waveshot"); _slotPetrify = SfxMap.SlotOf("petrify"); _slotCoffin = SfxMap.SlotOf("coffin");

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
            AudioPrefs.SfxVolumeSet += OnSfxVolumeSet;
        }

        // settings slider test sound (set-sfxvol 'input': SFX.play('hit') when the volume is above 0)
        void OnSfxVolumeSet(float v) { if (v > 0f) PlayCentred(SfxMap.SlotOf("hit")); }

        /// <summary>Connects to an arena (call once from the shell; calling again re-binds).</summary>
        public void Bind(Arena arena)
        {
            Unbind();
            _arena = arena;
            if (_arena == null) return;
            var e = _arena.Events;
            e.CueRaised += OnCue;
            e.PhaseChanged += OnPhase;
            e.LevelUp += OnLevelUp;
            e.DamageDealt += OnDamage;
            e.AttackFx += OnAttackFx;
            e.BlastStarted += OnBlast;
            Music.Bind(arena, _lib);
        }

        void Unbind()
        {
            if (_arena == null) return;
            var e = _arena.Events;
            e.CueRaised -= OnCue;
            e.PhaseChanged -= OnPhase;
            e.LevelUp -= OnLevelUp;
            e.DamageDealt -= OnDamage;
            e.AttackFx -= OnAttackFx;
            e.BlastStarted -= OnBlast;
            _arena = null;
        }

        void OnDestroy() { Unbind(); AudioPrefs.SfxVolumeSet -= OnSfxVolumeSet; }

        // ---- event handlers --------------------------------------------------------------------------
        void OnCue(Cue cue, Vector2 at)
        {
            switch (cue)
            {
                case Cue.KatanaSlash: _katanaPending = true; _katanaWhirl = false; _katanaX = at.x; return;   // whirl or not: AttackFx follows
                case Cue.Subwoofer: _subPending.Add(at); return;                                               // a Blast may follow: see OnBlast
                case Cue.EnemyHit: Play(_lastHitBoss ? _slotBosshit : SfxMap.SlotOf("hit"), at.x); return;     // damageBoss: bosshit
                case Cue.KatanaHit: Play(SfxMap.SlotOf("crit"), at.x); return;                                  // crit (also on the boss)
                case Cue.BossCoffin:                                                                            // only when he leaves the coffin
                    if (_arena != null && _arena.Get<BossDirector>()?.Decor == BossDecor.Leaving) Play(_slotCoffin, at.x);
                    return;
                case Cue.BossDeath:                                                                             // petrify on the last wave; the others flee
                    if (_arena != null && _arena.Run.Wave == _arena.Config.Waves.totalWaves && !_arena.Run.Endless) Play(_slotPetrify, at.x);
                    return;
                case Cue.WaveClear:                                                                             // the win plays 'win' only
                    if (_arena != null && _arena.Phase == RunPhase.Win && !_arena.Run.Endless) return;
                    break;
            }
            string id = SfxMap.IdFor(cue);
            if (id != null) Play(SfxMap.SlotOf(id), at.x);
        }

        void OnDamage(SimEntity victim, DamageInfo hit, float applied) { _lastHitBoss = victim is HostileBody hb && hb.IsBoss; }

        void OnAttackFx(string id, Vector2 a, Vector2 b) { if (id == "katana_whirl") _katanaWhirl = true; }

        // Combat.Blast raises the Subwoofer cue right before BlastStarted at the same centre: that one is the blast's own (echo,
        // Drop the Bass, stagedive, surf, second life ...), silent in the original. Pulses of the Subwoofer ability are blasts too.
        void OnBlast(Vector2 c, float r, float dur, bool big, string kind)
        {
            for (int i = _subPending.Count - 1; i >= 0; i--)
                if ((_subPending[i] - c).sqrMagnitude < 1e-6f) { _subPending.RemoveAt(i); return; }
        }

        void LateUpdate()
        {
            if (_katanaPending)
            {
                _katanaPending = false;
                Play(_katanaWhirl ? _slotWhirl : _slotKatana, _katanaX);
            }
            if (_subPending.Count > 0)
            {
                for (int i = 0; i < _subPending.Count; i++) Play(_slotWaveshot, _subPending[i].x);
                _subPending.Clear();
            }
        }

        void OnPhase(RunPhase from, RunPhase to)
        {
            if (to == RunPhase.GameOver) PlayCentred(_slotGameOver);
            else if (to == RunPhase.Win) PlayCentred(_slotWin);
        }

        void OnLevelUp(int l) => PlayCentred(_slotSecond);   // gainXp plays 'second' on every level-up

        // ---- playback --------------------------------------------------------------------------------
        /// <summary>Plays a sound by id at a screen-x position in sim pixels (for panning Unity-only sounds). For UI / shell use.</summary>
        public void PlayId(string id, float simX) => PlayId(id, (float?)simX);

        /// <summary>Same with an optional position: null (or none) plays centred.</summary>
        public void PlayId(string id, float? simX = null)
        {
            int slot = SfxMap.SlotOf(id);
            if (slot < 0) return;
            if (simX.HasValue) Play(slot, simX.Value); else PlayCentred(slot);
        }

        void Play(int slot, float simX) => PlayPanned(slot, PanOf(simX));
        void PlayCentred(int slot) => PlayPanned(slot, 0f);

        /// <summary>Stereo position of a sim x across the arena width (the default arena width while no arena is bound).</summary>
        float PanOf(float simX) => Pan(simX, _arena != null ? _arena.Config.Arena.width : DefaultWidth);

        static readonly float DefaultWidth = new ArenaConfig().width;

        /// <summary>Stereo position (-PanAmount..PanAmount) of a sim x in an arena of this width; the middle is 0.</summary>
        public static float Pan(float simX, float width) => Mathf.Clamp((simX / width - 0.5f) * 2f, -1f, 1f) * PanAmount;

        void PlayPanned(int slot, float pan)
        {
            if (slot < 0 || _clips == null) return;
            var clip = _clips[slot];
            if (clip == null || Time.timeScale > MaxTimeScale) return;
            float vol = AudioPrefs.SfxVolume;
            if (vol <= 0f) return;   // SFX.setEnabled(false)

            var def = SfxMap.Defs[slot];
            float now = Time.unscaledTime;
            if (def.MinGapMs > 0 && now - _lastPlay[slot] < def.MinGapMs * 0.001f) return;   // SFX.play MIN_GAP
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

            float pitch = def.Jitter > 0f ? 1f + ((float)_jitter.NextDouble() - 0.5f) * 2f * def.Jitter : 1f;
            var s = _pool[v];
            s.clip = clip;
            s.pitch = pitch;
            s.volume = vol * def.Gain;
            s.panStereo = def.Orig ? 0f : pan;
            s.Play();
            _poolSlot[v] = slot; _poolStart[v] = now; _poolEnd[v] = now + clip.length / pitch;
            PlayCount++;
        }
    }
}
