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
            if (touched) RebuildLibrary();
        }

        [MenuItem("Tools/AfterHour/Audio/Rebuild Audio Library")]
        public static void RebuildLibrary()
        {
            if (_building) return;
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
                lib.Sfx = new List<AudioLibrary.SfxEntry>();
                lib.Music = new List<AudioLibrary.MusicEntry>();
                foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SfxDir.TrimEnd('/') }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip != null) lib.Sfx.Add(new AudioLibrary.SfxEntry { id = System.IO.Path.GetFileNameWithoutExtension(path), clip = clip });
                }
                lib.Sfx.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
                foreach (int bpm in new[] { 130, 140, 150, 160 })
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{MusicDir}club_{bpm}.wav");
                    var json = AssetDatabase.LoadAssetAtPath<TextAsset>($"{MusicDir}club_{bpm}.json");
                    if (clip != null) lib.Music.Add(new AudioLibrary.MusicEntry { bpm = bpm, clip = clip, sidecar = json });
                }
                EditorUtility.SetDirty(lib);
                AssetDatabase.SaveAssets();
            }
            finally { _building = false; }
        }
    }
}
