using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Audio.Editor
{
    /// <summary>
    /// Import settings for the generated audio: music loops stream as Vorbis (quality 0.6), SFX are
    /// decompressed on load as ADPCM mono. Also keeps Resources/AudioLibrary.asset (the clip index the
    /// runtime uses) in sync whenever a WAV/JSON under Audio/Music or Audio/Sfx is (re)imported.
    /// Why: one place defines how audio is imported, so a fresh clone or a regenerated WAV is correct
    /// without manual inspector work.
    /// </summary>
    public sealed class AudioImportPostprocessor : AssetPostprocessor
    {
        const string MusicDir = "Assets/_Project/Audio/Music/";
        const string SfxDir = "Assets/_Project/Audio/Sfx/";
        const string LibraryPath = "Assets/_Project/Audio/Resources/AudioLibrary.asset";
        static bool _building;

        void OnPreprocessAudio()
        {
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            if (assetPath.StartsWith(MusicDir))
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                ai.forceToMono = false;
                s.preloadAudioData = false;
            }
            else if (assetPath.StartsWith(SfxDir))
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                ai.forceToMono = true;
                s.preloadAudioData = true;
            }
            else return;
            ai.defaultSampleSettings = s;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (_building) return;
            bool touched = false;
            foreach (var p in imported) if (p.StartsWith(MusicDir) || p.StartsWith(SfxDir)) { touched = true; break; }
            if (!touched) foreach (var p in deleted) if (p.StartsWith(MusicDir) || p.StartsWith(SfxDir)) { touched = true; break; }
            // Deferred: during a fresh import the clips are not loadable yet inside this callback, and a
            // synchronous rebuild here once saved an empty library (silent build). Run after the import.
            if (touched && !_scheduled) { _scheduled = true; EditorApplication.delayCall += () => { _scheduled = false; RebuildLibrary(); }; }
        }

        static bool _scheduled;
        public const int ExpectedMusic = 24;   // 2 themes x 3 tracks x 4 BPM presets

        /// <summary>Rebuilds the index; returns false (and keeps the old asset) if no clips could be loaded.</summary>
        [MenuItem("Tools/AfterHour/Audio/Rebuild Audio Library")]
        public static void RebuildLibraryMenu() => RebuildLibrary();

        public static bool RebuildLibrary()
        {
            if (_building) return false;
            _building = true;
            try
            {
                var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
                if (lib == null)
                {
                    System.IO.Directory.CreateDirectory("Assets/_Project/Audio/Resources");
                    lib = ScriptableObject.CreateInstance<AudioLibrary>();
                    AssetDatabase.CreateAsset(lib, LibraryPath);
                }
                var sfx = new List<AudioLibrary.SfxEntry>();
                var music = new List<AudioLibrary.MusicEntry>();
                foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SfxDir.TrimEnd('/') }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip != null) sfx.Add(new AudioLibrary.SfxEntry { id = System.IO.Path.GetFileNameWithoutExtension(path), clip = clip });
                }
                sfx.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
                // Music/<Theme>/<track>_<bpm>.ogg (+ .json sidecar) for both themes, every track, every BPM preset
                foreach (var (folder, theme) in new[] { ("Bunker", AudioLibrary.BunkerTheme), ("Neon", AudioLibrary.NeonTheme) })
                    foreach (var track in AudioLibrary.TracksOf(theme))
                        foreach (int bpm in new[] { 130, 140, 150, 160 })
                        {
                            string stem = $"{MusicDir}{folder}/{track}_{bpm}";
                            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(stem + ".ogg") ?? AssetDatabase.LoadAssetAtPath<AudioClip>(stem + ".wav");
                            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(stem + ".json");
                            if (clip != null) music.Add(new AudioLibrary.MusicEntry { bpm = bpm, theme = theme, track = track, clip = clip, sidecar = json });
                        }
                int wavs = System.IO.Directory.Exists(SfxDir) ? System.IO.Directory.GetFiles(SfxDir, "*.wav").Length : 0;
                if (sfx.Count < wavs || music.Count < ExpectedMusic)
                {
                    Debug.LogWarning($"[AfterHour] Audio library not rebuilt: loaded {sfx.Count}/{wavs} SFX and {music.Count}/{ExpectedMusic} music clips (assets still importing?). Keeping the existing library.");
                    return false;
                }
                lib.Sfx = sfx; lib.Music = music;
                EditorUtility.SetDirty(lib);
                AssetDatabase.SaveAssets();
                return true;
            }
            finally { _building = false; }
        }
    }
}
