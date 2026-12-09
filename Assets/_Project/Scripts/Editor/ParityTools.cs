using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Editor
{
    /// <summary>
    /// Parity tooling for the audio score (tools/original/audio_score.py): writes every AudioClip under
    /// Assets/_Project/Audio/Original as a 32-bit float WAV, exactly as Unity imports/decodes it (import settings applied),
    /// so the Python scorer can compare what the game really plays with the offline renders of the web game.
    /// Batch: <c>-executeMethod AfterHour.Editor.ParityTools.DumpAudio -parityAudioOut &lt;dir&gt;</c> (default Logs/parity_audio).
    /// </summary>
    public static class ParityTools
    {
        [MenuItem("Tools/AfterHour/Parity/Dump imported audio")]
        public static void DumpAudio()
        {
            string outDir = "Logs/parity_audio";
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-parityAudioOut") outDir = a[i + 1];
            Directory.CreateDirectory(outDir);
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_Project/Audio/Original" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                clip.LoadAudioData();
                var data = new float[clip.samples * clip.channels];
                if (!clip.GetData(data, 0)) { Debug.LogError("[AfterHour] GetData failed for " + path); continue; }
                string kind = path.Contains("/Music/") ? "music_" : "sfx_";
                WriteWav(Path.Combine(outDir, kind + Path.GetFileNameWithoutExtension(path) + ".wav"), data, clip.channels, clip.frequency);
                n++;
            }
            Debug.Log("[AfterHour] ParityTools.DumpAudio wrote " + n + " clips to " + outDir);
        }

        static void WriteWav(string path, float[] d, int ch, int hz)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = d.Length * 4;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)3); w.Write((short)ch); w.Write(hz); w.Write(hz * ch * 4); w.Write((short)(ch * 4)); w.Write((short)32);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                foreach (var f in d) w.Write(f);
            }
        }
    }
}
