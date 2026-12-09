using System;
using System.Collections.Generic;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// The club decoration of the original: <c>decorateRun</c> (stickers/tags on the top wall, posters/stickers on the
    /// pillars; once per run) and <c>scatterDecor</c> (litter, bottles, crates, bar mats and glasses; every wave),
    /// ported from After_Hour.html ~2389–2500 with the same frames, probabilities, counts, boxes, depths and the same
    /// order of random calls (Phaser Between = floor(rnd*(max-min+1))+min; loop bounds like <c>i &lt; R(5,8)</c> are
    /// re-rolled every iteration as in the original). Uses its own System.Random seeded from the arena seed: presentation
    /// never consumes arena.Rng. Crates are collidable in the original; the Unity simulation has no such boxes, so
    /// their rectangles are only exposed in <see cref="CrateBlocks"/>. Also draws the exit flash (flashExit ~3076).
    /// </summary>
    public sealed class OriginalDecor : OriginalStage.IPart
    {
        Arena _a;
        Transform _root;
        System.Random _rng;
        readonly List<PImage> _runObjs = new List<PImage>(), _floorObjs = new List<PImage>();
        int[][] _floorBlock;
        bool _decoratedThisChange;
        // exit flash
        PGraphics _exitFx;
        struct Flash { public float t; public Vector2 spawn, sign; }
        readonly List<Flash> _flashes = new List<Flash>();

        /// <summary>Collision rectangles (x, y, w, h) of this wave's crates (original: invisible static bodies). Not in the Unity simulation.</summary>
        public readonly List<Rect> CrateBlocks = new List<Rect>();

        public void Attach(OriginalStage stage)
        {
            _a = stage.Arena;
            _root = new GameObject("Decor").transform;
            _root.SetParent(stage.transform, false);
            _rng = new System.Random(unchecked(_a.Seed * 7919 + 0x5DECA));
            // FLOOR_BLOCK: the sofa corner [8,108,90,246] grows with the armchair (moved by the Unity config)
            float armX = OriginalClub.ArmchairPosition(_a).x;
            var fb = new List<int[]>(OriginalDecorData.FloorBlockFixed) { new[] { 8, 108, 90 + Mathf.RoundToInt(armX - 45f), 246 } };
            foreach (var p in OriginalDecorData.Pillars) fb.Add(new[] { p[0] - 4, p[1] - 68, p[0] + 37, p[1] + 50 });
            _floorBlock = fb.ToArray();
            _exitFx = PGraphics.Create(_root, _a, 8600f, PBlend.Add, "ExitFx");
            // ClubScene.create: decorateRun(); scatterDecor() (the player does not exist yet)
            DecorateRun();
            ScatterDecor(false);
            _a.Events.PhaseChanged += OnPhase;
            _a.Events.WaveStarted += OnWave;
            _a.Events.AttackFx += OnAttackFx;
        }

        public void Detach()
        {
            if (_a == null || _a.Events == null) return;
            _a.Events.PhaseChanged -= OnPhase;
            _a.Events.WaveStarted -= OnWave;
            _a.Events.AttackFx -= OnAttackFx;
        }

        void OnPhase(RunPhase from, RunPhase to)
        {
            // a new scene (title → anything) dresses the club again, like ClubScene.create
            if (from == RunPhase.Title && to != RunPhase.Title)
            {
                DecorateRun(); ScatterDecor(false); _decoratedThisChange = true;
            }
        }

        void OnWave(int wave)
        {
            if (wave == 1 && !_decoratedThisChange) DecorateRun();   // new run from the game-over screen
            _decoratedThisChange = false;
            ScatterDecor(true);                                       // startWave → scatterDecor()
        }

        void OnAttackFx(string id, Vector2 spawn, Vector2 sign)
        {
            if (id == "exit_flash") _flashes.Add(new Flash { t = 0f, spawn = spawn, sign = sign });
        }

        // ------------------------------------------------------------------ exit flash (flashExit, ~3076)
        public void Tick(float dt)
        {
            _exitFx.Clear();
            if (_a.Phase != RunPhase.Playing) { if (_a.Phase == RunPhase.Intermission) _flashes.Clear(); return; }
            for (int i = _flashes.Count - 1; i >= 0; i--)
            {
                var f = _flashes[i]; f.t += dt; _flashes[i] = f;
                if (f.t >= 1f) { _flashes.RemoveAt(i); continue; }
                bool on = Mathf.FloorToInt(f.t * 10f) % 2 == 0;
                _exitFx.FillStyle(0x28e66e, on ? 0.55f : 0.1f);
                _exitFx.FillRect(f.sign.x - 13, f.sign.y - 5, 26, 10);
                _exitFx.FillStyle(0x28e66e, on ? 0.18f : 0.04f);
                _exitFx.FillEllipse(f.spawn.x, f.spawn.y, 60, 24, 32);
            }
        }

        // ------------------------------------------------------------------ random helpers (Phaser.Math.Between / Math.random)
        int R(int a, int b) => (int)Math.Floor(_rng.NextDouble() * (b - a + 1) + a);
        double Rnd() => _rng.NextDouble();
        static (int w, int h) Frame(string n) => OriginalDecorData.Frames.TryGetValue(n, out var f) ? f : (8, 8);

        PImage Add(List<PImage> list, string n, float x, float y, float depth)
        {
            var im = PImage.Create(_root, _a, n, x, y, 0f, 0f, depth);
            list.Add(im);
            return im;
        }

        static void Wipe(List<PImage> list)
        {
            foreach (var im in list)
            {
                if (im == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(im.gameObject); else UnityEngine.Object.DestroyImmediate(im.gameObject);
            }
            list.Clear();
        }

        static bool Hit(int[] a, int[] b, int pad)
            => !(a[2] + pad <= b[0] || a[0] >= b[2] + pad || a[3] + pad <= b[1] || a[1] >= b[3] + pad);

        // ------------------------------------------------------------------ decorateRun (~2389)
        public void DecorateRun()
        {
            Wipe(_runObjs);
            var tagBoxes = new List<int[]>(); var stBoxes = new List<int[]>();
            var wb = OriginalDecorData.WallBlock;
            for (int i = 0; i < R(5, 8); i++)
            {
                string n = "tag_" + R(0, 15); var (w, h) = Frame(n);
                for (int t = 0; t < 200; t++)
                {
                    int x = R(4, 636 - w), y = R(OriginalDecorData.WallY0, OriginalDecorData.WallY1 - 8);
                    var b = new[] { x, y, x + w, y + h - 2 };
                    bool bad = false;
                    foreach (var o in wb) if (Hit(b, o, 0)) { bad = true; break; }
                    if (!bad) foreach (var o in tagBoxes) if (Hit(b, o, 2)) { bad = true; break; }
                    if (!bad) foreach (var o in stBoxes) if (Hit(b, o, 2)) { bad = true; break; }
                    if (bad) continue;
                    tagBoxes.Add(b); Add(_runObjs, n, x, y, -9200f); break;
                }
            }
            for (int i = 0; i < R(20, 32); i++)
            {
                string n = "sticker_" + R(0, 39); var (w, h) = Frame(n);
                for (int t = 0; t < 200; t++)
                {
                    int x = R(4, 636 - w), y = R(OriginalDecorData.WallY0 + 1, OriginalDecorData.WallY1 - h + 1);
                    var b = new[] { x, y, x + w, y + h };
                    var inner = new[] { b[0] + 3, b[1] + 3, b[2] - 3, b[3] - 3 };
                    bool bad = false;
                    foreach (var o in wb) if (Hit(b, o, 0)) { bad = true; break; }
                    if (!bad) foreach (var o in tagBoxes) if (Hit(b, o, 1)) { bad = true; break; }
                    if (!bad) foreach (var o in stBoxes) if (Hit(inner, o, 0)) { bad = true; break; }
                    if (bad) continue;
                    stBoxes.Add(b); Add(_runObjs, n, x, y, -9199f); break;
                }
            }
            const int PW = 18, PH = 26, M = 3;
            foreach (var pl in OriginalDecorData.Pillars)
            {
                int px = pl[0], py = pl[1];
                int solid = py - 42, n = R(1, 3);
                var placedP = new List<int[]>();
                for (int k = 0; k < n; k++)
                {
                    for (int t = 0; t < 120; t++)
                    {
                        int x = R(px + M, px + 32 - M - PW), y = R(solid + M, py + 46 - M - PH);
                        bool ok = true;
                        foreach (var o in placedP)
                        {
                            int ix = Math.Max(0, PW - Math.Abs(x - o[0])), iy = Math.Max(0, PH - Math.Abs(y - o[1]));
                            if (!(ix * iy <= 0.25 * PW * PH && Math.Abs(x - o[0]) >= 4)) { ok = false; break; }
                        }
                        if (!ok) continue;
                        placedP.Add(new[] { x, y });
                        Add(_runObjs, "poster_" + R(0, 15), x, y, py + 46 + 0.1f * (k + 1));
                        break;
                    }
                }
                for (int k = 0; k < R(0, 3); k++)
                {
                    string sn = "sticker_" + R(0, 39); var (w, h) = Frame(sn);
                    int sx = R(px + 2, px + 30 - w), sy = R(solid + 2, py + 44 - h);
                    Add(_runObjs, sn, sx, sy, py + 46.5f);
                }
            }
        }

        // ------------------------------------------------------------------ scatterDecor (~2439)
        public void ScatterDecor(bool playerExists)
        {
            Wipe(_floorObjs); CrateBlocks.Clear();
            var placed = new List<int[]>();

            bool Free(int x, int y, int w, int h, int gap, bool edge = false)
            {
                var b = new[] { x, y, x + w, y + h };
                if (edge ? (x < 12 || y + h > 348) : (x < 16 || y < 32 || x + w > 624 || y + h > 346)) return false;
                foreach (var o in _floorBlock) if (!(b[2] <= o[0] || b[0] >= o[2] || b[3] <= o[1] || b[1] >= o[3])) return false;
                foreach (var e in OriginalDecorData.ExitSpawns)
                    if (Math.Sqrt(Math.Pow(x + w / 2.0 - e[0], 2) + Math.Pow(y + h / 2.0 - e[1], 2)) < 34) return false;
                foreach (var o in placed)
                    if (!(b[2] + gap <= o[0] || b[0] >= o[2] + gap || b[3] + gap <= o[1] || b[1] >= o[3] + gap)) return false;
                return true;
            }

            void Scatter(string[] names, int count, float depth, int gap = 6)
            {
                for (int i = 0; i < count; i++)
                {
                    string n = names[R(0, names.Length - 1)];
                    if (n.StartsWith("bottle_") && Rnd() < 0.1) n = "bbroken_" + (int.Parse(n.Substring(7)) % 3);   // 10 % broken
                    var (w, h) = Frame(n);
                    for (int t = 0; t < 60; t++)
                    {
                        int x = R(16, 620 - w), y = R(34, 342 - h);
                        if (!Free(x, y, w, h, gap)) continue;
                        placed.Add(new[] { x, y, x + w, y + h });
                        var im = Add(_floorObjs, n, x, y, depth);
                        if (Rnd() < 0.5 && !n.StartsWith("puddle")) { im.FlipX = true; im.Apply(); }
                        break;
                    }
                }
            }

            Scatter(new[] { "puddle_0", "puddle_1", "puddle_2" }, R(1, 3), -9600f, 4);
            Scatter(new[] { "dirt_0", "dirt_1", "dirt_2", "dirt_3", "dirt_4", "dirt_5" }, R(6, 9), -9590f, 2);
            Scatter(new[] { "can_0", "can_1", "can_2", "can_3", "can_4" }, R(3, 5), -9580f);
            Scatter(new[] { "bottle_0", "bottle_1", "bottle_2", "bottle_3", "bottle_4" }, R(2, 4), -9580f);
            Scatter(new[] { "baggy_0", "baggy_1" }, R(0, 2), -9580f);
            Scatter(new[] { "caps_0", "caps_1", "caps_2" }, R(0, 2), -9580f);
            foreach (var n in new[] { "briefs", "handbag", "totebag" }) if (Rnd() < 0.25) Scatter(new[] { n }, 1, -9580f, 10);

            // crates at the edge (left or bottom), collidable in the original
            Vector2? pp = null;
            if (playerExists)
            {
                var pi = _a.Get<IPlayerInfo>();
                if (pi != null && pi.Body != null) pp = pi.Body.Position;
            }
            for (int i = 0; i < R(1, 2); i++)
            {
                string n = "crate_" + R(0, 5); var (w, h) = Frame(n);
                for (int t = 0; t < 80; t++)
                {
                    bool left = Rnd() < 0.5;
                    int x = left ? 13 : R(130, 460);
                    int y = left ? R(80, 300) : 347 - h;
                    if (!Free(x, y, w, h, 10, true)) continue;
                    if (pp.HasValue && Math.Sqrt(Math.Pow(pp.Value.x - (x + w / 2.0), 2) + Math.Pow(pp.Value.y + 12 - (y + h / 2.0), 2)) < 36) continue;
                    placed.Add(new[] { x, y, x + w, y + h });
                    Add(_floorObjs, n, x, y, y + h);
                    CrateBlocks.Add(new Rect(x + w / 2f - (w - 2) / 2f, y + h - 6 - 5, w - 2, 10));
                    break;
                }
            }

            // bar: mats at 30 % and 70 %, glasses at random spacing
            var bc = OriginalDecorData.BarCounter;
            int cx0 = bc[0], cy0 = bc[1], cy1 = bc[3]; int len = cy1 - cy0;
            foreach (double f in new[] { 0.3, 0.7 })
                Add(_floorObjs, "mat", cx0 + 2, (float)Math.Floor(cy0 + f * len - 12 + 0.5), -9400f);
            string[] kinds = { "bier", "bier", "longdrink", "shot", "shot", "mate" };
            int gy = cy0 + 14 + R(0, 10);
            while (gy < cy1 - 23)
            {
                int gx = cx0 + 2 + R(0, 7);
                string k = "glass_" + kinds[R(0, kinds.Length - 1)];
                Add(_floorObjs, k, gx, gy, -9300f);
                gy += Rnd() < 0.4 ? R(4, 8) : R(10, 34);
            }
        }
    }
}
