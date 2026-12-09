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

        /// <summary>-snapShowcase: every vampire type, elites, all traits, pickups, texts and effects in one frame (frozen by hypnosis).</summary>
        static void Showcase(Arena arena)
        {
            var vf = arena.Get<IVampireFactory>();
            foreach (var v in new System.Collections.Generic.List<SimEntity>(arena.Roster.Of(EntityKind.Vampire))) arena.Get<ICombat>()?.Kill((HostileBody)v, false);
            string[] types = { "raver", "raver_glow", "raver_tank", "raver_thrower" };
            string[] traits = { "armoured", "fast", "shielded", "regenerating", "splitter", "bloodlink" };
            void Spawn(string t, Vector2 pos, bool elite, string trait)
            {
                var o = VampireSpawnOptions.Default; o.HpMul = 50; o.Trait = trait;
                if (elite) { o.Elite = true; o.Scale = arena.Config.Waves.eliteScale; }
                var h = vf.SpawnVampire(t, pos, o); if (h != null) h.HypnoUntil = 0f;
                if (h != null) h.Spawning = false;
            }
            for (int i = 0; i < 4; i++) { Spawn(types[i], new Vector2(170 + i * 50, 110), false, ""); Spawn(types[i], new Vector2(170 + i * 50, 170), true, ""); }
            for (int i = 0; i < 6; i++) Spawn("raver", new Vector2(170 + i * 44, 235), false, traits[i]);
            var pf = arena.Get<IPickupFactory>();
            for (int i = 0; i < 4; i++) pf.DropMark(new Vector2(390 + i * 10, 130));
            pf.SpawnToxic(new Vector2(440, 150));
            (pf as AfterHour.Items.PickupFactory)?.SpawnChest(new Vector2(320, 300));
            var ev = arena.Events;
            ev.RaiseFloatText("float.pfand", 4, new Vector2(300, 270), 0x5aa0ff);
            ev.RaiseSpark(new Vector2(420, 190), 0xc4cad6);
            ev.RaiseAttackFx("katana", new Vector2(480, 260), Vector2.left);
            ev.RaiseAttackFx("laser", new Vector2(60, 290), new Vector2(200, 250));
            ev.RaiseBlast(new Vector2(530, 150), 60f, 0.4f, true, "ult");
            ev.RaiseBlast(new Vector2(100, 150), 50f, 0.5f, false, "hypnose");
            ev.RaiseMuzzleFlash(new Vector2(250, 290), 0f);
            ev.RaiseDamage(arena.Roster.Of(EntityKind.Vampire)[0], new DamageInfo { Amount = 4.5f }, 4.5f);
            ev.RaiseDamage(arena.Roster.Of(EntityKind.Vampire)[1], new DamageInfo { Amount = 9f, IsCrit = true }, 9f);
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
            // -snapKillBoss <s>: defeat the fighting boss, then run <s> more seconds (flee into the coffin / petrify at wave 40)
            // -snapGameOver <s>: the hero dies (phase GameOver), then run <s> more seconds (dance party)
            void Advance(float secs)
            {
                int n = Mathf.RoundToInt(secs / dt);
                for (int i = 0; i < n; i++)
                {
                    arena.Step(dt);
                    foreach (var e in rootGo.GetComponentsInChildren<SimEntity>()) e.SyncTransform(1f);
                    if (stage != null) stage.TickNow(dt);
                }
            }
            if (float.TryParse(Arg("-snapKillBoss"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var kb))
            {
                var bd = arena.Get<AfterHour.Boss.BossDirector>();
                if (bd != null && bd.Boss != null)
                {
                    bd.Boss.Invulnerable = false; bd.Boss.Mode = AfterHour.Boss.BossMode.Fighting;
                    bd.Boss.TakeDamage(new DamageInfo { Amount = 1e9f });
                }
                Advance(kb);
            }
            if (float.TryParse(Arg("-snapGameOver"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var go))
            {
                arena.Get<IRunFlow>()?.GameOver();
                Advance(go);
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-snapShowcase") >= 0)
            {
                Showcase(arena);
                for (int i = 0; i < 9; i++)
                {
                    arena.Step(dt);
                    foreach (var e in rootGo.GetComponentsInChildren<SimEntity>()) e.SyncTransform(1f);
                    if (stage != null) stage.TickNow(dt);
                }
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
