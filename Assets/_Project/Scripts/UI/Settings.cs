using System;
using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// Player settings persisted in PlayerPrefs (music/sfx volume, shake, lights, language, difficulty BPM,
    /// "play solo"). Presentation-only static (docs/archive/ASSUMPTIONS.md A4): simulation never reads it,
    /// except the shell which applies partner/tempo choices when a run starts.
    /// </summary>
    public static class Settings
    {
        const string P = "afterhour.";
        public static event Action Changed;

        static float _music = AfterHour.Audio.AudioPrefs.MusicVolume, _sfx = AfterHour.Audio.AudioPrefs.SfxVolume;
        static bool _shake = GetF("shake", 1) == 1, _lights = GetF("lights", 1) == 1, _solo = GetF("solo", 0) == 1,
            _musicMuted = !AfterHour.Audio.AudioPrefs.MusicOn;   // the original persists the music switch (M key, settings.music)
        static int _bpm = (int)GetF("bpm", 140), _liveBpm = 140;
        static string _lang = PlayerPrefs.GetString(P + "lang", DefaultLanguage());

        static float GetF(string k, float d) => PlayerPrefs.GetFloat(P + k, d);
        static string DefaultLanguage() => Application.systemLanguage == SystemLanguage.German ? "de" : "en";

        public static float MusicVolume
        {
            get => _music;
            set
            {
                _music = Mathf.Clamp01(value); AfterHour.Audio.AudioPrefs.SetMusicVolume(_music);
                if (_music > 0f && _musicMuted) { _musicMuted = false; AfterHour.Audio.AudioPrefs.SetMusicOn(true); }   // slider above 0 un-mutes (setMusic(true))
                Changed?.Invoke();
            }
        }
        public static float SfxVolume { get => _sfx; set { _sfx = Mathf.Clamp01(value); AfterHour.Audio.AudioPrefs.SetSfxVolume(_sfx); Changed?.Invoke(); } }
        public static bool ScreenShake { get => _shake; set { _shake = value; Save("shake", value ? 1 : 0); } }
        public static bool Lights { get => _lights; set { _lights = value; Save("lights", value ? 1 : 0); } }
        public static bool PlaySolo { get => _solo; set { _solo = value; Save("solo", value ? 1 : 0); PlayerPrefs.SetInt("afterhour.partner", value ? 0 : 1); } }
        /// <summary>Test mode of the original (password in tuning.json): jump to a wave, test shop, 10x damage, free shop. GameRoot passes it to the run flow. Persisted like clubSettings.test.</summary>
        public static bool TestMode { get => PlayerPrefs.GetInt(P + "test", 0) == 1; set { PlayerPrefs.SetInt(P + "test", value ? 1 : 0); Changed?.Invoke(); } }
        /// <summary>Frau Muschel (auto-aim of the original); read by the human brain only (wired in GameRoot).</summary>
        public static bool Muschel { get => PlayerPrefs.GetInt(P + "muschel", 0) == 1; set { PlayerPrefs.SetInt(P + "muschel", value ? 1 : 0); Changed?.Invoke(); } }
        /// <summary>
        /// Difficulty as BPM: 130 / 140 / 150 / 160, or with <see cref="OriginalTempo"/> the tempo of the track that plays now
        /// (<see cref="LiveBpm"/>). Setting it picks that fixed difficulty and leaves Original Tempo.
        /// </summary>
        public static int Bpm
        {
            get => OriginalTempo ? _liveBpm : _bpm;
            set { _bpm = value; AfterHour.Audio.AudioPrefs.SetOriginalTempo(false); Save("bpm", value); }
        }
        /// <summary>The last fixed difficulty (what the difficulty buttons store); unchanged by Original Tempo.</summary>
        public static int FixedBpm => _bpm;
        /// <summary>"Original Tempo" difficulty (the original's <c>diff 'orig'</c>): random track per arrangement pass, game tempo follows it.</summary>
        public static bool OriginalTempo
        {
            get => AfterHour.Audio.AudioPrefs.OriginalTempo;
            set { AfterHour.Audio.AudioPrefs.SetOriginalTempo(value); Changed?.Invoke(); }
        }
        /// <summary>Tempo of the playing track in Original Tempo (set by the shell from the audio layer; drives the HUD BPM and the game tempo).</summary>
        public static int LiveBpm { get => _liveBpm; set { if (value == _liveBpm) return; _liveBpm = value; Changed?.Invoke(); } }
        /// <summary>M key; not persisted.</summary>
        public static bool MusicMuted { get => _musicMuted; set { _musicMuted = value; AfterHour.Audio.AudioPrefs.SetMusicOn(!value); Changed?.Invoke(); } }
        /// <summary>"de" or "en".</summary>
        public static string Language
        {
            get => _lang;
            set { _lang = value == "de" ? "de" : "en"; PlayerPrefs.SetString(P + "lang", _lang); Changed?.Invoke(); }
        }
        /// <summary>Selectable languages: code + native name (shown in its own language on the slider).</summary>
        public static readonly string[] LanguageCodes = { "en", "de" };
        public static readonly string[] LanguageNames = { "English", "Deutsch" };
        public static int LanguageIndex => System.Math.Max(0, System.Array.IndexOf(LanguageCodes, _lang));

        // ---- neural vampires / partner and play recording. On by default since 2026-12-24: the game is played with neural nets,
        // the scripted brains stay as an option (NeuralBrainSystem reads them at run start). Only the recording needs the
        // AFTERHOUR_ML define (the ML assembly sets MLAvailable at start; its rows are hidden without it).
        public static bool MLAvailable;
        public static bool AiVampires { get => PlayerPrefs.GetInt(P + "ai.vampires", 1) == 1; set { PlayerPrefs.SetInt(P + "ai.vampires", value ? 1 : 0); Changed?.Invoke(); } }
        public static bool AiPartner { get => PlayerPrefs.GetInt(P + "ai.partner", 1) == 1; set { PlayerPrefs.SetInt(P + "ai.partner", value ? 1 : 0); Changed?.Invoke(); } }
        public static bool RecordPlay { get => PlayerPrefs.GetInt(P + "record", 0) == 1; set { PlayerPrefs.SetInt(P + "record", value ? 1 : 0); Changed?.Invoke(); } }
        /// <summary>Whose play is recorded (one folder per person, never mixed).</summary>
        public static string PlayProfile { get => PlayerPrefs.GetString(P + "profile", ""); set { PlayerPrefs.SetString(P + "profile", value); Changed?.Invoke(); } }
        /// <summary>Folder name of a person in the config list (tuning.json, playProfiles).</summary>
        public static string ProfileId(string person) => person.ToLowerInvariant();
        /// <summary>The chosen person if the config still lists them, else the first one in the list.</summary>
        public static string PlayProfileIn(string[] people)
        {
            foreach (var p in people) if (ProfileId(p) == PlayProfile) return PlayProfile;
            return people.Length > 0 ? ProfileId(people[0]) : "unknown";
        }

        static void Save(string k, float v) { PlayerPrefs.SetFloat(P + k, v); Changed?.Invoke(); }
    }
}
