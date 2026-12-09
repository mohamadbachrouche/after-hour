using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>One arrangement part of a rendered track (sidecar <c>parts[]</c>): kind normal/breakdown/buildup/drop, name, bars.</summary>
    [Serializable]
    public sealed class MusicPart
    {
        public string kind;
        public string name;
        public int startBar;
        public int bars;
        public float startSec;
    }

    /// <summary>The original's <c>Music.section()</c> at the start of one beat (sidecar <c>beats[]</c>); used by tests to cross-check the parts.</summary>
    [Serializable]
    public sealed class MusicBeat
    {
        public string kind;
        public string name;
        public float prog;
        public int dropId;
        public int buId;
        public bool silent;
    }

    /// <summary>
    /// Parsed sidecar (<c>Original/Music/&lt;track&gt;_&lt;bpm&gt;.json</c>) of one of Philipp's rendered tracks: tempo,
    /// length and the 68-bar arrangement (Groove 16, Bridge 8, Build-up 8, Drop 16, Bridge 8, Build-up 4, Drop 8).
    /// The parts tile the loop exactly, so the clock maps any time to a part without looking at the audio.
    /// </summary>
    [Serializable]
    public sealed class MusicSidecar
    {
        public string track;
        public int bpm;
        public int sampleRate;
        public int channels;
        public int lengthSamples;
        public float lengthSec;
        public int totalBars;
        public MusicPart[] parts;
        public MusicBeat[] beats;

        public int TotalBeats => totalBars * 4;
        public double BeatSec => 60.0 / Math.Max(1, bpm);
        public double LoopSeconds => lengthSec > 0f ? lengthSec : TotalBeats * BeatSec;

        public static MusicSidecar Parse(string json) => JsonUtility.FromJson<MusicSidecar>(json);

        /// <summary>The original CLUB_PARTS arrangement (68 bars) at a tempo; used when no sidecar is available (no clip → the clock still runs).</summary>
        public static MusicSidecar Default(int bpm)
        {
            var s = new MusicSidecar { track = "default", bpm = bpm, sampleRate = 44100, channels = 2, totalBars = 68 };
            s.lengthSec = (float)(s.TotalBeats * 60.0 / bpm);
            string[] kinds = { "normal", "breakdown", "buildup", "drop", "normal", "buildup", "drop" };
            string[] names = { "Groove", "Bridge", "Build-up", "Drop", "Bridge", "Build-up", "Drop" };
            int[] bars = { 16, 8, 8, 16, 8, 4, 8 };
            s.parts = new MusicPart[kinds.Length];
            int b = 0;
            for (int i = 0; i < kinds.Length; i++)
            {
                s.parts[i] = new MusicPart { kind = kinds[i], name = names[i], startBar = b, bars = bars[i], startSec = (float)(b * 4 * 60.0 / bpm) };
                b += bars[i];
            }
            return s;
        }
    }

    /// <summary>
    /// ScriptableObject (Resources/AudioLibrary) indexing every clip the game plays: SFX by id (Philipp's rendered
    /// sounds from Audio/Original/Sfx, the Unity-only sounds from Audio/Sfx) and his four music tracks with their
    /// sidecar JSON (Audio/Original/Music). Built by the editor tool in Audio/Editor so the runtime needs no
    /// AssetDatabase and the clips are included in builds. Non-chosen original variants (<c>name__X.ogg</c>) are not indexed.
    /// </summary>
    public sealed class AudioLibrary : ScriptableObject
    {
        [Serializable] public struct SfxEntry { public string id; public AudioClip clip; }
        /// <summary>One music track: a rendered arrangement at its own tempo (130 hardhouse, 140 trance, 150 acid, 160 hardtechno).</summary>
        [Serializable] public struct MusicEntry { public int bpm; public string track; public AudioClip clip; public TextAsset sidecar; }

        /// <summary>The original's TRACK_BPMS: one track per tempo.</summary>
        public static readonly int[] TrackBpms = { 130, 140, 150, 160 };
        /// <summary>File stem of the track of each tempo (ClubAudio.makeTrack: 130 HardHouse, 140 Trance, 150 Acid, 160 HardTechno).</summary>
        public static readonly string[] TrackNames = { "hardhouse", "trance", "acid", "hardtechno" };

        public static string TrackNameOf(int bpm)
        {
            int i = Array.IndexOf(TrackBpms, bpm);
            return i >= 0 ? TrackNames[i] : "acid";   // makeTrack: any other tempo plays the Acid track
        }

        public List<SfxEntry> Sfx = new List<SfxEntry>();
        public List<MusicEntry> Music = new List<MusicEntry>();

        static AudioLibrary _cached;
        Dictionary<string, AudioClip> _sfxById;

        /// <summary>Loads Resources/AudioLibrary (null if the library asset has not been built yet).</summary>
        public static AudioLibrary Load()
        {
            if (_cached == null) _cached = Resources.Load<AudioLibrary>("AudioLibrary");
            return _cached;
        }

        public AudioClip FindSfx(string id)
        {
            if (_sfxById == null)
            {
                _sfxById = new Dictionary<string, AudioClip>();
                for (int i = 0; i < Sfx.Count; i++) if (Sfx[i].clip != null) _sfxById[Sfx[i].id] = Sfx[i].clip;
            }
            return id != null && _sfxById.TryGetValue(id, out var c) ? c : null;
        }

        /// <summary>The track of a tempo (any tempo not in <see cref="TrackBpms"/> plays Acid like the original). False when the library has no clip for it.</summary>
        public bool TryGetMusic(int bpm, out AudioClip clip, out MusicSidecar sidecar)
        {
            string name = TrackNameOf(bpm);
            for (int i = 0; i < Music.Count; i++)
            {
                if (Music[i].track != name || Music[i].clip == null) continue;
                clip = Music[i].clip;
                sidecar = Music[i].sidecar != null ? MusicSidecar.Parse(Music[i].sidecar.text) : MusicSidecar.Default(Music[i].bpm);
                return true;
            }
            clip = null; sidecar = MusicSidecar.Default(bpm);
            return false;
        }
    }
}
