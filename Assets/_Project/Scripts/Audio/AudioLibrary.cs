using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>Kind of a song section; the lights and shake react to it (reference section().kind).</summary>
    public enum SectionKind { Intro, Normal, Buildup, Drop, Breakdown }

    /// <summary>One arrangement section as written to the club_&lt;bpm&gt;.json sidecar by tools/audio/make_audio.py.</summary>
    [Serializable]
    public sealed class MusicSection
    {
        public int startBeat;
        public int lengthBeats;
        public string kind;
        public string name;

        public SectionKind Kind => MusicSidecar.ParseKind(kind);
    }

    /// <summary>
    /// Parsed sidecar of a music loop: tempo, length and sections. The sections tile the loop exactly,
    /// so the beat clock can map any time to a section without looking at the audio.
    /// </summary>
    [Serializable]
    public sealed class MusicSidecar
    {
        public int bpm;
        public string style;
        public int beatsPerBar = 4;
        public int totalBeats;
        public float loopSeconds;
        public int sampleRate;
        public MusicSection[] sections;

        public static SectionKind ParseKind(string k)
        {
            switch ((k ?? "").ToLowerInvariant())
            {
                case "intro": return SectionKind.Intro;
                case "buildup": return SectionKind.Buildup;
                case "drop": return SectionKind.Drop;
                case "breakdown": return SectionKind.Breakdown;
                default: return SectionKind.Normal;
            }
        }

        public static MusicSidecar Parse(string json) => JsonUtility.FromJson<MusicSidecar>(json);

        /// <summary>The original CLUB_PARTS arrangement (68 bars) for a tempo; used when no sidecar is available.</summary>
        public static MusicSidecar Default(int bpm)
        {
            var s = new MusicSidecar { bpm = bpm, style = "default", beatsPerBar = 4, totalBeats = 272 };
            s.loopSeconds = s.totalBeats * 60f / bpm;
            string[] kinds = { "normal", "breakdown", "buildup", "drop", "normal", "buildup", "drop" };
            int[] bars = { 16, 8, 8, 16, 8, 4, 8 };
            s.sections = new MusicSection[kinds.Length];
            int b = 0;
            for (int i = 0; i < kinds.Length; i++)
            {
                s.sections[i] = new MusicSection { startBeat = b, lengthBeats = bars[i] * 4, kind = kinds[i], name = kinds[i] };
                b += bars[i] * 4;
            }
            return s;
        }
    }

    /// <summary>
    /// ScriptableObject (Resources/AudioLibrary) listing every generated clip: SFX by id and the
    /// music loops with their sidecar JSON by club theme, track and BPM preset (2 themes x 3 tracks x 4 BPMs). Built by the editor tool in Audio/Editor so the
    /// runtime needs no AssetDatabase and the clips are included in builds.
    /// </summary>
    public sealed class AudioLibrary : ScriptableObject
    {
        [Serializable] public struct SfxEntry { public string id; public AudioClip clip; }
        /// <summary>One music loop: a track of a club theme ("bunker" / "neon") rendered at one BPM preset.</summary>
        [Serializable] public struct MusicEntry { public int bpm; public string theme; public string track; public AudioClip clip; public TextAsset sidecar; }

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

        public const string NeonTheme = "neon", BunkerTheme = "bunker";

        /// <summary>The three selectable tracks of each club theme (files Music/&lt;Theme&gt;/&lt;track&gt;_&lt;bpm&gt;.ogg).</summary>
        public static readonly string[] BunkerTracks = { "warehouse", "deep", "industrial" };
        public static readonly string[] NeonTracks = { "trance", "hardhouse", "acid" };
        public static string[] TracksOf(string theme) => theme == NeonTheme ? NeonTracks : BunkerTracks;
        /// <summary>Default track per theme: the one the default difficulty (140) played before tracks were selectable.</summary>
        public static string DefaultTrack(string theme) => TracksOf(theme)[0];

        /// <summary>Bunker default track for a BPM preset.</summary>
        public bool TryGetMusic(int bpm, out AudioClip clip, out MusicSidecar sidecar) => TryGetMusic(bpm, BunkerTheme, null, out clip, out sidecar);

        /// <summary>Track of a theme at a BPM preset; a missing track falls back to another track of that theme.</summary>
        public bool TryGetMusic(int bpm, string theme, string track, out AudioClip clip, out MusicSidecar sidecar)
        {
            theme = string.IsNullOrEmpty(theme) ? BunkerTheme : theme;
            int found = -1;
            for (int i = 0; i < Music.Count; i++)
            {
                if (Music[i].bpm != bpm || Music[i].theme != theme || Music[i].clip == null) continue;
                if (found < 0) found = i;
                if (track == null || Music[i].track == track) { found = i; break; }
            }
            if (found >= 0)
            {
                clip = Music[found].clip;
                sidecar = Music[found].sidecar != null ? MusicSidecar.Parse(Music[found].sidecar.text) : MusicSidecar.Default(bpm);
                return true;
            }
            clip = null; sidecar = MusicSidecar.Default(bpm);
            return false;
        }
    }
}
