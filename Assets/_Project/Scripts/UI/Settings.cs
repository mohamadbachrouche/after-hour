using System;
using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// Player settings persisted in PlayerPrefs (music/sfx volume, shake, lights, language, difficulty BPM,
    /// "play solo", club style). Presentation-only static (docs/ASSUMPTIONS.md A4): simulation never reads it,
    /// except the shell which applies partner/tempo choices when a run starts.
    /// </summary>
    public static class Settings
    {
        const string P = "afterhour.";
        public static event Action Changed;

        static float _music = AfterHour.Audio.AudioPrefs.MusicVolume, _sfx = AfterHour.Audio.AudioPrefs.SfxVolume;
        static bool _shake = GetF("shake", 1) == 1, _lights = GetF("lights", 1) == 1, _solo = GetF("solo", 0) == 1, _musicMuted;
        static int _bpm = (int)GetF("bpm", 140);
        static string _lang = PlayerPrefs.GetString(P + "lang", DefaultLanguage());

        static float GetF(string k, float d) => PlayerPrefs.GetFloat(P + k, d);
        static string DefaultLanguage() => Application.systemLanguage == SystemLanguage.German ? "de" : "en";

        public static float MusicVolume { get => _music; set { _music = Mathf.Clamp01(value); AfterHour.Audio.AudioPrefs.SetMusicVolume(_music); Changed?.Invoke(); } }
        public static float SfxVolume { get => _sfx; set { _sfx = Mathf.Clamp01(value); AfterHour.Audio.AudioPrefs.SetSfxVolume(_sfx); Changed?.Invoke(); } }
        public static bool ScreenShake { get => _shake; set { _shake = value; Save("shake", value ? 1 : 0); } }
        public static bool Lights { get => _lights; set { _lights = value; Save("lights", value ? 1 : 0); } }
        public static bool PlaySolo { get => _solo; set { _solo = value; Save("solo", value ? 1 : 0); PlayerPrefs.SetInt("afterhour.partner", value ? 0 : 1); } }
        /// <summary>Difficulty as BPM preset: 130 / 140 / 150 / 160.</summary>
        public static int Bpm { get => _bpm; set { _bpm = value; Save("bpm", value); } }
        /// <summary>M key; not persisted.</summary>
        public static bool MusicMuted { get => _musicMuted; set { _musicMuted = value; AfterHour.Audio.AudioPrefs.SetMusicOn(!value); Changed?.Invoke(); } }
        /// <summary>"de" or "en".</summary>
        public static string Language
        {
            get => _lang;
            set { _lang = value == "de" ? "de" : "en"; PlayerPrefs.SetString(P + "lang", _lang); Changed?.Invoke(); }
        }
        /// <summary>Club style (art + music theme); stored by <see cref="AfterHour.Core.ThemePrefs"/>, switches live (also mid-run).</summary>
        public static AfterHour.Core.ClubTheme Style { get => AfterHour.Core.ThemePrefs.Preferred; set { AfterHour.Core.ThemePrefs.Switch(value); Changed?.Invoke(); } }
        static string ThemeKey => AfterHour.Core.ThemePrefs.IsNeon ? AfterHour.Audio.AudioLibrary.NeonTheme : AfterHour.Audio.AudioLibrary.BunkerTheme;
        /// <summary>Selected music track of the active club style (one of three; the difficulty picks its BPM version).</summary>
        public static string Track => AfterHour.Audio.AudioPrefs.Track(ThemeKey);
        /// <summary>Cycles to the next of the three tracks of the active style; the music swaps right away.</summary>
        public static void NextTrack()
        {
            var tracks = AfterHour.Audio.AudioLibrary.TracksOf(ThemeKey);
            int i = System.Array.IndexOf(tracks, Track);
            AfterHour.Audio.AudioPrefs.SetTrack(ThemeKey, tracks[(i + 1) % tracks.Length]);
            Changed?.Invoke();
        }
        /// <summary>Selects a track of the active style by name; the music swaps right away.</summary>
        public static void SetTrack(string track)
        {
            AfterHour.Audio.AudioPrefs.SetTrack(ThemeKey, track);
            Changed?.Invoke();
        }
        /// <summary>The three track ids of the active club style, in slider order.</summary>
        public static string[] StyleTracks => AfterHour.Audio.AudioLibrary.TracksOf(ThemeKey);
        /// <summary>Selectable languages: code + native name (shown in its own language on the slider).</summary>
        public static readonly string[] LanguageCodes = { "en", "de" };
        public static readonly string[] LanguageNames = { "English", "Deutsch" };
        public static int LanguageIndex => System.Math.Max(0, System.Array.IndexOf(LanguageCodes, _lang));
        public static int BestWave { get => PlayerPrefs.GetInt(P + "best", 0); set { PlayerPrefs.SetInt(P + "best", value); } }

        static void Save(string k, float v) { PlayerPrefs.SetFloat(P + k, v); Changed?.Invoke(); }
    }
}
