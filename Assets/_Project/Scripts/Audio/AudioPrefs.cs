using System;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>
    /// Static settings hook for audio: music/SFX volume and the music on/off switch, persisted in
    /// PlayerPrefs (keys afterhour.musicVol / afterhour.sfxVol / afterhour.musicOn) and the chosen music track per club theme.
    /// Why static: the options UI and the AudioDirector are created by different parts of the shell
    /// and these are user settings, not simulation state (the simulation never reads them).
    /// </summary>
    public static class AudioPrefs
    {
        public const string KeyMusicVol = "afterhour.musicVol";
        public const string KeySfxVol = "afterhour.sfxVol";
        public const string KeyMusicOn = "afterhour.musicOn";
        public const float DefaultMusicVol = 0.8f, DefaultSfxVol = 0.7f;

        /// <summary>Raised whenever one of the three values changes.</summary>
        public static event Action Changed;

        static bool _loaded;
        static float _music = DefaultMusicVol, _sfx = DefaultSfxVol;
        static bool _musicOn = true;

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVol, DefaultMusicVol));
            _sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVol, DefaultSfxVol));
            _musicOn = PlayerPrefs.GetInt(KeyMusicOn, 1) != 0;
        }

        public static float MusicVolume { get { Load(); return _music; } }
        public static float SfxVolume { get { Load(); return _sfx; } }
        public static bool MusicOn { get { Load(); return _musicOn; } }

        public static void SetMusicVolume(float v)
        {
            Load(); _music = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeyMusicVol, _music); Changed?.Invoke();
        }

        public static void SetSfxVolume(float v)
        {
            Load(); _sfx = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeySfxVol, _sfx); Changed?.Invoke();
        }

        public static void SetMusicOn(bool on)
        {
            Load(); _musicOn = on;
            PlayerPrefs.SetInt(KeyMusicOn, on ? 1 : 0); Changed?.Invoke();
        }

        /// <summary>Selected music track of a club theme ("bunker"/"neon"), PlayerPrefs afterhour.track.&lt;theme&gt;.</summary>
        public static string Track(string theme)
        {
            var tracks = AudioLibrary.TracksOf(theme);
            string t = PlayerPrefs.GetString("afterhour.track." + theme, AudioLibrary.DefaultTrack(theme));
            return Array.IndexOf(tracks, t) >= 0 ? t : AudioLibrary.DefaultTrack(theme);
        }

        public static void SetTrack(string theme, string track)
        {
            PlayerPrefs.SetString("afterhour.track." + theme, track); Changed?.Invoke();
        }

        /// <summary>Forget the cached values (tests / after PlayerPrefs.DeleteAll).</summary>
        public static void Reload() { _loaded = false; Load(); }
    }
}
