using System;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>
    /// Static settings hook for audio: music/SFX volume, the music on/off switch and the "Original Tempo"
    /// mode, persisted in PlayerPrefs (keys afterhour.musicVol / sfxVol / musicOn / orig). Defaults are the
    /// web game's (music 100 %, effects 35 %, sliders 0-100 in steps of 5).
    /// Why static: the options UI and the AudioDirector are created by different parts of the shell
    /// and these are user settings, not simulation state (the simulation never reads them).
    /// </summary>
    public static class AudioPrefs
    {
        public const string KeyMusicVol = "afterhour.musicVol";
        public const string KeySfxVol = "afterhour.sfxVol";
        public const string KeyMusicOn = "afterhour.musicOn";
        public const string KeyOrig = "afterhour.orig";
        public const float DefaultMusicVol = 1f, DefaultSfxVol = 0.35f;

        /// <summary>Raised whenever one of the values changes.</summary>
        public static event Action Changed;
        /// <summary>Raised when the effects volume is set (the settings slider): the audio layer answers with the test sound <c>hit</c> like the original.</summary>
        public static event Action<float> SfxVolumeSet;

        static bool _loaded;
        static float _music = DefaultMusicVol, _sfx = DefaultSfxVol;
        static bool _musicOn = true, _orig;

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVol, DefaultMusicVol));
            _sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVol, DefaultSfxVol));
            _musicOn = PlayerPrefs.GetInt(KeyMusicOn, 1) != 0;
            _orig = PlayerPrefs.GetInt(KeyOrig, 0) != 0;
        }

        public static float MusicVolume { get { Load(); return _music; } }
        public static float SfxVolume { get { Load(); return _sfx; } }
        public static bool MusicOn { get { Load(); return _musicOn; } }
        /// <summary>"Original Tempo" (difficulty 'orig'): the tempo follows a randomly chosen track, one arrangement pass each.</summary>
        public static bool OriginalTempo { get { Load(); return _orig; } }

        public static void SetMusicVolume(float v)
        {
            Load(); _music = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeyMusicVol, _music); Changed?.Invoke();
        }

        public static void SetSfxVolume(float v)
        {
            Load(); _sfx = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeySfxVol, _sfx); Changed?.Invoke(); SfxVolumeSet?.Invoke(_sfx);
        }

        public static void SetMusicOn(bool on)
        {
            Load(); _musicOn = on;
            PlayerPrefs.SetInt(KeyMusicOn, on ? 1 : 0); Changed?.Invoke();
        }

        public static void SetOriginalTempo(bool on)
        {
            Load(); _orig = on;
            PlayerPrefs.SetInt(KeyOrig, on ? 1 : 0); Changed?.Invoke();
        }

        /// <summary>Forget the cached values (tests / after PlayerPrefs.DeleteAll).</summary>
        public static void Reload() { _loaded = false; Load(); }
    }
}
