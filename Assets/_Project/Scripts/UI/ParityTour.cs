using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AfterHour.Art.Original;
using AfterHour.Core;
using AfterHour.Items;
using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// Parity capture mode: <c>-afterhourParity &lt;outDir&gt;</c> (use with <c>-afterhourPreset classic</c>) replays the
    /// scenarios of tools/original/scenarios.json against the Unity build as closely as the simulation allows and saves
    /// <c>&lt;scenario&gt;_full.png</c> (screen incl. UI) and <c>&lt;scenario&gt;_canvas.png</c> (the 640x360 RenderTexture), then
    /// quits and resets the PlayerPrefs it touched. It drives the run like a player (UI entry points, IRunFlow) and only
    /// pokes run numbers (marks, level) and the boss hit points to reach states; it never changes gameplay rules.
    /// <c>-afterhourParityOnly a,b</c> limits the scenarios. Never active without the flag.
    /// </summary>
    public sealed class ParityTour : MonoBehaviour
    {
        public const string Flag = "-afterhourParity";
        public static bool Requested { get { foreach (var a in Environment.GetCommandLineArgs()) if (a == Flag) return true; return false; } }

        UIRoot _ui; Arena _a; string _dir; bool _god; HashSet<string> _only;
        OriginalLights _lights;

        public static void Attach(UIRoot ui) { var t = ui.gameObject.AddComponent<ParityTour>(); t._ui = ui; t._a = ui.Arena; }

        void Start()
        {
            _dir = AutoplayDirector.Arg(Flag) ?? Path.Combine(Application.persistentDataPath, "parity");
            Directory.CreateDirectory(_dir);
            var only = AutoplayDirector.Arg("-afterhourParityOnly");
            if (!string.IsNullOrEmpty(only)) _only = new HashSet<string>(only.Split(','));
            StartCoroutine(Run());
        }

        void Update()
        {
            if (!_god || _a == null) return;
            var b = _a.Get<IPlayerInfo>()?.Body;
            if (b != null && b.Hp > 0f && (_a.Phase == RunPhase.Playing || _a.Phase == RunPhase.Paused)) b.Hp = b.MaxHp;
        }

        static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var full = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(_dir, name + "_full.png"), full.EncodeToPNG());
            Destroy(full);
            var rt = _ui.Rig != null ? _ui.Rig.Target : null;
            if (rt != null && rt.IsCreated())
            {
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(_dir, name + "_canvas.png"), tex.EncodeToPNG());
                Destroy(tex);
            }
            Debug.Log("[AfterHour] parity shot " + name + " phase=" + _a.Phase + " wave=" + _a.Run.Wave);
        }

        // ---------------------------------------------------------------- helpers
        IRunFlow Flow => _a.Get<IRunFlow>();
        RunFlow Rf => _a.Get<RunFlow>();

        /// <summary>Back to a fresh title screen (like reloading the page for the next scenario).</summary>
        void ToTitle()
        {
            _god = false; Time.timeScale = 1f;
            if (_lights != null) _lights.Unpin();
            _ui.OpenSettingsForTour(false); _ui.OpenTestShopForTour(false);
            Settings.TestMode = false; Settings.Muschel = false;
            if (_a.Phase == RunPhase.Paused) Flow.TogglePause();
            if (_a.Phase != RunPhase.Title) { Flow.GameOver(); _a.SetPhase(RunPhase.Title); }
        }

        IEnumerator Begin(bool god)
        {
            ToTitle(); yield return null;
            _ui.StartRunForTour();
            if (_ui.Hud != null) _ui.Hud.ResetHelpForTour();
            _god = god;
            yield return null;
        }

        /// <summary>CLUB.jumpToWave(n): clears the floor and starts wave n (no build, like the original).</summary>
        void Jump(int n)
        {
            var combat = _a.Get<ICombat>();
            foreach (var v in new List<SimEntity>(_a.Roster.Of(EntityKind.Vampire))) if (v is HostileBody h && !h.Dying) combat?.Kill(h, false);
            var body = _a.Get<IPlayerInfo>()?.Body;
            if (body != null) body.Hp = body.MaxHp;
            Rf.StartWave(n);
        }

        void DefeatBoss()
        {
            foreach (var e in new List<SimEntity>(_a.Roster.Of(EntityKind.Boss)))
                if (e is AfterHour.Boss.BossBody b && b.IsAlive)
                {
                    if (!b.Targetable) { b.Mode = AfterHour.Boss.BossMode.Fighting; b.Invulnerable = false; }
                    b.TakeDamage(DamageInfo.Simple(b.Hp + 1f, DamageSource.PlayerAbility));
                }
        }

        void OpenLevelUp() { _a.SetPhase(RunPhase.LevelUp); Rf.LevelUp.Open(_a.Run); }

        bool On(string n) => _only == null || _only.Contains(n);

        // ---------------------------------------------------------------- scenarios (mirror tools/original/scenarios.json)
        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2f);
            var stage = FindFirstObjectByType<OriginalStage>();
            _lights = stage != null ? stage.Get<OriginalLights>() : null;
            Settings.Language = "de";

            if (On("start_screen")) { ToTitle(); yield return Wait(1.5f); yield return Shot("start_screen"); }

            if (On("settings_pause"))
            {
                yield return Begin(false); yield return Wait(1.5f); Flow.TogglePause(); yield return Wait(0.4f); yield return Shot("settings_pause");
            }
            if (On("wave1_3s")) { yield return Begin(true); yield return Wait(3f); yield return Shot("wave1_3s"); }
            if (On("wave5_mid")) { yield return Begin(true); yield return Wait(0.5f); Jump(5); yield return Wait(12f); yield return Shot("wave5_mid"); }
            if (On("intermission"))
            {
                yield return Begin(true); yield return Wait(1.5f); _a.Run.Marks = 14; Flow.WaveCleared(); yield return Wait(1.5f); yield return Shot("intermission");
            }
            if (On("shop_bar"))
            {
                yield return Begin(true); yield return Wait(1.5f); _a.Run.Marks = 60; Flow.WaveCleared(); yield return Wait(1f);
                Flow.OpenShop(); yield return Wait(0.5f); yield return Shot("shop_bar");
            }
            if (On("level_up"))
            {
                yield return Begin(true); yield return Wait(2f); _a.Run.Marks = 6; _a.Run.PendingLevels = 1; OpenLevelUp(); yield return Wait(0.5f); yield return Shot("level_up");
            }
            bool chestA = On("chest_after_boss"), chestB = On("chest_overlay");
            if (chestA || chestB)
            {
                yield return Begin(true); yield return Wait(0.5f); Jump(10); yield return Wait(5f);
                // the intermission opens the chest when the hero stands within chestRadius of it; the original measures from y + 12, the
                // sim from the body position, so the hero (parked right below the chest) is nudged down 12 px to stay outside like in the web capture
                var hb = _a.Get<IPlayerInfo>()?.Body; if (hb != null) hb.Position += new Vector2(0f, 12f);
                DefeatBoss(); yield return Wait(7f);
                for (int i = 0; i < 6 && _a.Phase == RunPhase.LevelUp; i++) { Flow.PickLevelUp(0); yield return null; }
                yield return Wait(0.8f);
                if (chestA) yield return Shot("chest_after_boss");
                if (chestB) { Rf.OpenChestNow(); yield return Wait(0.5f); yield return Shot("chest_overlay"); }
            }
            if (On("boss_wave10")) { yield return Begin(true); yield return Wait(0.5f); Jump(10); yield return Wait(6f); yield return Shot("boss_wave10"); }
            if (On("blackout"))
            {
                yield return Begin(true); yield return Wait(0.5f); Jump(3); yield return Wait(4f);
                if (_lights != null) { _lights.PinBlackout = true; _lights.ForceBlackoutNow(); }
                yield return Wait(0.1f); yield return Shot("blackout");
            }
            // deterministic light show: colour and targets frozen the same way in the web capture (CLUB.lightRed / lampState), so the beams can be compared pixel by pixel
            if (On("lights_red_fixed"))
            {
                yield return Begin(true); yield return Wait(0.5f); Jump(3); yield return Wait(4f);
                if (_lights != null) _lights.PinLamps(true, 0, 1, 2, 0, 1);
                yield return Wait(0.3f); yield return Shot("lights_red_fixed");
            }
            if (On("lights_white_fixed"))
            {
                yield return Begin(true); yield return Wait(0.5f); Jump(3); yield return Wait(4f);
                if (_lights != null) _lights.PinLamps(false, 0, 1, 2, 0, 1);
                yield return Wait(0.3f); yield return Shot("lights_white_fixed");
            }
            if (On("blackout_fixed"))
            {
                yield return Begin(true); yield return Wait(0.5f); Jump(3); yield return Wait(4f);
                if (_lights != null) { _lights.PinLamps(false, 0, 1, 2, 0, 1); _lights.PinBlackout = true; _lights.ForceBlackoutNow(); }
                yield return Wait(0.1f); yield return Shot("blackout_fixed");
            }
            if (On("game_over"))
            {
                yield return Begin(false); yield return Wait(0.5f); Jump(4); yield return Wait(3f); Flow.GameOver(); yield return Wait(2.5f); yield return Shot("game_over");
            }
            if (On("win"))
            {
                yield return Begin(true); yield return Wait(0.5f); Jump(_a.Config.Waves.totalWaves); yield return Wait(1.5f);
                _a.Run.Marks = 123; Flow.WaveCleared(); yield return Wait(1.5f); yield return Shot("win");
            }
            if (On("test_shop"))
            {
                yield return Begin(true); yield return Wait(1.5f); Flow.TogglePause(); yield return Wait(0.3f);
                Settings.TestMode = true; _ui.OpenTestShopForTour(true); yield return Wait(0.5f); yield return Shot("test_shop");
            }
            if (On("abort_confirm"))
            {
                yield return Begin(true); yield return Wait(1.5f); Flow.TogglePause(); yield return Wait(0.3f); _ui.PauseConfirmForTour(); yield return Wait(0.4f); yield return Shot("abort_confirm");
            }
            if (On("muschel_password"))
            {
                yield return Begin(true); yield return Wait(1.5f); Flow.TogglePause(); yield return Wait(0.3f); _ui.MuschelPasswordForTour(); yield return Wait(0.4f); yield return Shot("muschel_password");
            }

            ToTitle();
            Settings.Language = "en";
            foreach (var k in new[] { "bpm", "run", "test", "muschel" }) PlayerPrefs.DeleteKey("afterhour." + k);
            PlayerPrefs.Save();
            Application.Quit();
        }
    }
}
