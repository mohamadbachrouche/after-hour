using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Audio.Editor
{
    /// <summary>
    /// Import settings for the audio and the clip index. Philipp's music (Audio/Original/Music/*.ogg) is decompressed on
    /// load (Vorbis in the build, preloaded) so the loops are sample-exact and gapless and tests can read
    /// the samples; his SFX (Audio/Original/Sfx) and the few Unity-only SFX (Audio/Sfx) are mono PCM, decompressed on load.
    /// Also keeps Resources/AudioLibrary.asset (the clip index the runtime uses) in sync whenever a clip or sidecar there is
    /// (re)imported. Why: one place defines how audio is imported, so a fresh clone or a regenerated file is correct without
    /// manual inspector work.
    /// </summary>
    public sealed class AudioImportPostprocessor : AssetPostprocessor
    {
        const string MusicDir = "Assets/_Project/Audio/Original/Music/";
        const string OrigSfxDir = "Assets/_Project/Audio/Original/Sfx/";
        const string UnitySfxDir = "Assets/_Project/Audio/Sfx/";
        const string LibraryPath = "Assets/_Project/Audio/Resources/AudioLibrary.asset";
        static bool _building;
        static bool _scheduled;
        public const int ExpectedMusic = 4;   // hardhouse 130, trance 140, acid 150, hardtechno 160

        static bool Watched(string p) => p.StartsWith(MusicDir) || p.StartsWith(OrigSfxDir) || p.StartsWith(UnitySfxDir);

        void OnPreprocessAudio()
        {
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            if (assetPath.StartsWith(MusicDir))
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.8f;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                s.preloadAudioData = true;
                ai.forceToMono = false;
                ai.loadInBackground = false;   // decoded when the library loads (title screen), so the first run start never waits and tests can read the samples
            }
            else if (assetPath.StartsWith(OrigSfxDir) || assetPath.StartsWith(UnitySfxDir))
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                s.preloadAudioData = true;
                ai.forceToMono = true;
            }
            else return;
            ai.defaultSampleSettings = s;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (_building) return;
            bool touched = false;
            foreach (var p in imported) if (Watched(p)) { touched = true; break; }
            if (!touched) foreach (var p in deleted) if (Watched(p)) { touched = true; break; }
            // Deferred: during a fresh import the clips are not loadable yet inside this callback, and a
            // synchronous rebuild here once saved an empty library (silent build). Run after the import.
            if (touched && !_scheduled) { _scheduled = true; EditorApplication.delayCall += () => { _scheduled = false; RebuildLibrary(); }; }
        }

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
                int files = 0;
                // Unity-only sounds first, then the originals (a rendered original wins over a Unity sound of the same id);
                // name__X.ogg are the non-chosen variants of the original: kept in the repo, not indexed
                foreach (var dir in new[] { UnitySfxDir, OrigSfxDir })
                    foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { dir.TrimEnd('/') }))
                    {
                        var path = AssetDatabase.GUIDToAssetPath(guid);
                        string id = System.IO.Path.GetFileNameWithoutExtension(path);
                        if (id.Contains("__")) continue;
                        files++;
                        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                        if (clip != null) sfx.Add(new AudioLibrary.SfxEntry { id = id, clip = clip });
                    }
                sfx.Sort((a, b) => string.CompareOrdinal(a.id, b.id));   // stable: Unity-only before original of the same id
                var music = new List<AudioLibrary.MusicEntry>();
                for (int i = 0; i < AudioLibrary.TrackBpms.Length; i++)
                {
                    int bpm = AudioLibrary.TrackBpms[i];
                    string stem = $"{MusicDir}{AudioLibrary.TrackNames[i]}_{bpm}";
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(stem + ".ogg");
                    var json = AssetDatabase.LoadAssetAtPath<TextAsset>(stem + ".json");
                    if (clip != null) music.Add(new AudioLibrary.MusicEntry { bpm = bpm, track = AudioLibrary.TrackNames[i], clip = clip, sidecar = json });
                }
                if (sfx.Count < files || music.Count < ExpectedMusic)
                {
                    Debug.LogWarning($"[AfterHour] Audio library not rebuilt: loaded {sfx.Count}/{files} SFX and {music.Count}/{ExpectedMusic} music clips (assets still importing?). Keeping the existing library.");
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
