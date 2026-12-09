using System;
using System.IO;
using AfterHour.Art.Original;
using AfterHour.Core;
using AfterHour.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AfterHour.Art.Editor
{
    /// <summary>
    /// Fast visual check of the Original presentation without a player build: boots the game shell in an empty editor
    /// scene (bot plays), runs the simulation for N seconds at 60 Hz (optionally from wave W), ticks the presentation
    /// once per step and writes the 640x360 canvas as PNG. World canvas only (the uGUI overlay is not in the image).
    /// Batch (needs a graphics device): <c>AH_GFX=1 tools/unity.sh snap -quit -executeMethod AfterHour.Art.Editor.OriginalSnapshot.Run
    /// -afterhourNoAudio -snapOut /path/a.png [-snapSeconds 4] [-snapWave 5] [-snapSeed 1]</c> (-afterhourNoAudio: the audio director needs play mode).
    /// </summary>
    public static class OriginalSnapshot
    {
        [MenuItem("Tools/AfterHour/Original Snapshot (canvas → Logs/snap.png)")]
        static void Menu() => Capture("Logs/snap.png", 3f, 0, 1);

        public static void Run()
        {
            string outPath = Arg("-snapOut") ?? "Logs/snap.png";
            float secs = float.TryParse(Arg("-snapSeconds"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : 3f;
            int wave = int.TryParse(Arg("-snapWave"), out var w) ? w : 0;
            int seed = int.TryParse(Arg("-snapSeed"), out var sd) ? sd : 1;
            Capture(outPath, secs, wave, seed);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        public static void Capture(string outPath, float seconds, int wave, int seed)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            cam.AddComponent<Camera>();
            var rootGo = new GameObject("GameRoot");
            var root = rootGo.AddComponent<GameRoot>();
            root.Config = AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Config/GameConfig.asset");
            root.Seed = seed; root.BootOnStart = false; root.Autoplay = true;
            root.Boot();
            var arena = root.Arena;
            arena.AutoTick = false;
            if (wave > 1) arena.Get<AfterHour.Items.RunFlow>()?.StartWave(wave);
            var stage = rootGo.GetComponentInChildren<OriginalStage>();
            const float dt = 1f / 60f;
            int steps = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < steps; i++)
            {
                arena.Step(dt);
                foreach (var e in rootGo.GetComponentsInChildren<SimEntity>()) e.SyncTransform(1f);
                if (stage != null) stage.TickNow(dt);
            }
            // edit mode has no LateUpdate: rebuild graphics meshes and the camera placement by hand
            foreach (var g in rootGo.GetComponentsInChildren<PGraphics>()) g.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
            root.Rig.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
            var rt = root.Rig.Target;
            root.Rig.Camera.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Debug.Log("[AfterHour] snapshot written: " + outPath + " (wave " + (arena.Run != null ? arena.Run.Wave : 0) + ", t=" + arena.SimTime.ToString("0.0") + ")");
        }
    }
}
