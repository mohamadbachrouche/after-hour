using System.Collections.Generic;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Club
{
    /// <summary>
    /// Builds the Berlin warehouse-techno environment from <c>Config.Arena</c> (positions in web pixels, mapped through the
    /// arena scale) under a "Club" root: board-formed concrete walls and glossy dark floor, steel columns/ducts/trays/chain-link,
    /// dark plate dance floor with a faint red grid, stencil EXIT doors, concrete+steel bar with a back-lit bottle shelf,
    /// raised DJ block with a red lamp, black speaker stacks, Bvici's coffin, concrete benches, flight cases and floor clutter.
    /// Pure presentation: no colliders, no gameplay state. Static geometry is merged per material (draw calls stay low);
    /// the animated bits are driven by <see cref="ClubAnimator"/>. All prop sizes are authored for 0.05 m per pixel and scale with the arena.
    /// </summary>
    public sealed class ClubBuilder
    {
        // palette: Berlin warehouse (deep red, cold white, a touch of sodium amber, steel and soot)
        static readonly Color Red = new Color(1f, 0.08f, 0.1f), ColdWhite = new Color(0.88f, 0.94f, 1f), Amber = new Color(1f, 0.55f, 0.15f),
            Steel = new Color(0.42f, 0.44f, 0.5f), Dark = new Color(0.04f, 0.04f, 0.05f);
        const float WallH = 3f, LowWallH = 0.45f, StageH = 0.25f;
        const int Seed = 20240611;

        readonly Arena _a; readonly ArenaConfig _cfg; readonly float _s, _hk; readonly MeshBatch _mb = new MeshBatch(); readonly System.Random _rnd = new System.Random(Seed);
        readonly CameraRig _rig;
        Transform _root; Texture2D _atlas; ClubAnimator _anim;

        ClubBuilder(Arena a, CameraRig rig) { _a = a; _cfg = a.Config.Arena; _s = a.WorldScale; _hk = a.WorldScale / 0.05f; _rig = rig; }

        /// <summary>Builds the club under a new "Club" child of <paramref name="parent"/> and returns it.</summary>
        public static Transform Build(Arena arena, Transform parent, CameraRig rig = null)
        {
            var b = new ClubBuilder(arena, rig);
            return b.BuildAll(parent);
        }

        // ------------------------------------------------------------------ helpers
        Vector3 P(float x, float y, float h) => new Vector3(x * _s, h * _hk, -y * _s);

        void Box(Material m, float x0, float y0, float h0, float x1, float y1, float h1, float yawDeg = 0f)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            _mb.Box(m, P(cx, cy, (h0 + h1) * 0.5f), new Vector3(Mathf.Abs(x1 - x0) * _s, Mathf.Abs(h1 - h0) * _hk, Mathf.Abs(y1 - y0) * _s), Quaternion.Euler(0, yawDeg, 0));
        }

        void Cyl(Material m, float x, float y, float h0, float h1, float rPx, int seg = 10, float topRPx = -1f)
            => _mb.Cylinder(m, P(x, y, (h0 + h1) * 0.5f), rPx * _s, (h1 - h0) * _hk, Quaternion.identity, seg, true, topRPx < 0 ? -1f : topRPx * _s);

        /// <summary>Round disc with its axis along the Z axis (speaker cones, dials) facing the camera.</summary>
        void DiscZ(Material m, float x, float y, float h, float rPx, float depthPx, int seg = 14)
            => _mb.Cylinder(m, P(x, y, h), rPx * _s, depthPx * _s, Quaternion.Euler(90f, 0f, 0f), seg);

        /// <summary>Vertical quad on a plane of constant y, facing the camera side (+y px).</summary>
        void FaceZ(Material m, float x0, float x1, float y, float h0, float h1, Vector4 uv)
            => _mb.Quad(m, P((x0 + x1) * 0.5f, y, (h0 + h1) * 0.5f), new Vector3((x1 - x0) * 0.5f * _s, 0, 0), new Vector3(0, (h1 - h0) * 0.5f * _hk, 0), uv, Vector3.back);

        /// <summary>Vertical quad on a plane of constant x facing <paramref name="dir"/> (+1 east, -1 west).</summary>
        void FaceX(Material m, float x, float y0, float y1, float h0, float h1, Vector4 uv, int dir)
            => _mb.Quad(m, P(x, (y0 + y1) * 0.5f, (h0 + h1) * 0.5f), new Vector3(0, 0, -(y1 - y0) * 0.5f * _s), new Vector3(0, (h1 - h0) * 0.5f * _hk, 0), uv, new Vector3(dir, 0, 0));

        /// <summary>Horizontal quad facing up.</summary>
        void FaceUp(Material m, float x0, float y0, float x1, float y1, float h, Vector4 uv, float yawDeg = 0f)
        {
            var hu = Quaternion.Euler(0, yawDeg, 0) * new Vector3((x1 - x0) * 0.5f * _s, 0, 0);
            var hv = Quaternion.Euler(0, yawDeg, 0) * new Vector3(0, 0, -(y1 - y0) * 0.5f * _s);
            _mb.Quad(m, P((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, h), hu, hv, uv, Vector3.up);
        }

        static readonly Vector4 FullUv = new Vector4(0, 0, 1, 1);
        static Color Hdr(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        Material Lit(Color c, float smooth = 0.25f, float metal = 0f) => ClubMaterials.Lit(c, smooth, metal);
        Material Neon(Color c, float k = 2f) => ClubMaterials.Unlit(Hdr(c, k));

        Transform BuildAll(Transform parent)
        {
            ClubMaterials.Reset();
            _root = new GameObject("Club").transform;
            _root.SetParent(parent, false);
            _root.position = _a.transform.position; _root.rotation = Quaternion.identity;
            _atlas = ClubTextures.PosterAtlas();

            _anim = _root.gameObject.AddComponent<ClubAnimator>();
            _anim.Arena = _a; _anim.CameraTransform = _rig != null ? _rig.transform : (Camera.main != null ? Camera.main.transform : null);

            Floor(); Walls(); Industrial(); DanceFloor(); Exits(); Pillars(); Lamps(); Posters();
            Bar(); DjBooth(); Speakers(); Corners(); Coffin(); SofaCorner(); Crates(); Clutter(); FogMachine(); Haze();

            foreach (var go in _mb.Build(_root, "m")) go.transform.SetParent(_root, false);
            return _root;
        }

        Material ConcreteMat(int seed, float k = 1.5f, float smooth = 0.1f) => ClubMaterials.LitTex(ClubTextures.BoardWall(seed), new Color(k, k, k * 1.04f), smooth);
        Material SteelMat(float v = 0.3f, float smooth = 0.55f) => Lit(new Color(v, v * 1.03f, v * 1.1f), smooth, 0.75f);

        /// <summary>Round pipe along the world X axis (px range) at plan y, height h.</summary>
        void PipeX(Material m, float x0, float x1, float y, float h, float rPx)
            => _mb.Cylinder(m, P((x0 + x1) * 0.5f, y, h), rPx * _s, (x1 - x0) * _s, Quaternion.Euler(0, 0, 90f), 8);
        /// <summary>Round pipe along plan Y (world Z).</summary>
        void PipeY(Material m, float x, float y0, float y1, float h, float rPx)
            => _mb.Cylinder(m, P(x, (y0 + y1) * 0.5f, h), rPx * _s, (y1 - y0) * _s, Quaternion.Euler(90f, 0, 0), 8);

        // ------------------------------------------------------------------ floor & walls
        void Floor()
        {
            var floor = ClubMaterials.LitTex(ClubTextures.FloorConcrete(), new Color(1.25f, 1.25f, 1.25f), 0.62f);
            float w = _cfg.width * _s / 4f, h = _cfg.height * _s / 4f;
            FaceUp(floor, 0, 0, _cfg.width, _cfg.height, 0f, new Vector4(0, 0, w, h));
            var tape = Lit(new Color(0.55f, 0.48f, 0.12f), 0.1f);       // worn gaffer tape line in front of the DJ stage
            FaceUp(tape, 236, 104, 404, 105.2f, 0.012f, FullUv);
        }

        void Walls()
        {
            float W = _cfg.width, H = _cfg.height;
            var wallBody = ConcreteMat(3, 0.8f);
            var texA = ConcreteMat(7); var texB = ConcreteMat(19);
            Box(wallBody, 0, 0, 0, W, 29.7f, WallH);
            for (int i = 0; i < 8; i++) FaceZ(i % 2 == 0 ? texA : texB, i * 80, i * 80 + 80, 30f, 0, WallH, FullUv);
            Box(wallBody, 0, 0, 0, 11.7f, H, WallH);
            for (int i = 0; i < 5; i++) FaceX(i % 2 == 0 ? texB : texA, 12f, i * 72, i * 72 + 72, 0, WallH, FullUv, 1);
            Box(wallBody, 628.3f, 0, 0, W, H, WallH);
            for (int i = 0; i < 5; i++) FaceX(i % 2 == 0 ? texA : texB, 628f, i * 72, i * 72 + 72, 0, WallH, FullUv, -1);
            var cap = SteelMat(0.14f);
            Box(cap, 0, 0, WallH, W, 30f, WallH + 0.12f); Box(cap, 0, 0, WallH, 12f, H, WallH + 0.12f); Box(cap, 628f, 0, WallH, W, H, WallH + 0.12f);
            // low near wall: raw concrete kerb with a steel cap; the floor stays visible over it
            Box(ConcreteMat(23, 1.2f), 0, 348f, 0, W, H, LowWallH);
            Box(cap, 0, 347f, LowWallH, W, 351f, LowWallH + 0.05f);
            // plain fluorescent tubes: white rows on the back wall, red on the side walls
            var tubeW = Neon(ColdWhite, 1.7f); var tubeR = Neon(Red, 1.9f);
            for (int i = 0; i < 6; i++) { float x = 40 + i * 112; if (i == 2 || i == 3) continue; Box(tubeW, x, 30.2f, 2.88f, x + 46, 31.4f, 2.93f); }
            for (int i = 0; i < 4; i++) { float y = 60 + i * 80; Box(tubeR, 12.2f, y, 2.88f, 13.4f, y + 40, 2.93f); Box(tubeR, 626.6f, y, 2.88f, 627.8f, y + 40, 2.93f); }
            // painted stencil signage on the raw concrete
            var halle = ClubMaterials.AlphaTex(ClubTextures.Sign("HALLE 1", new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0), new Color32(190, 190, 195, 255), 192, 48, 4), new Color(1f, 1f, 1f, 0.55f));
            FaceZ(halle, 458, 502, 30.35f, 1.0f, 1.4f, FullUv);
            var one = ClubMaterials.AlphaTex(ClubTextures.Sign("1", new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0), new Color32(190, 190, 195, 255), 48, 48, 6), new Color(1f, 1f, 1f, 0.5f));
            FaceX(one, 12.35f, 150, 178, 0.9f, 2.0f, FullUv, 1);
        }

        // ------------------------------------------------------------------ steel: columns, ducts, pipes, trays, fence
        void Industrial()
        {
            var steel = SteelMat(0.22f); var dark = SteelMat(0.1f, 0.4f); var duct = SteelMat(0.34f, 0.35f); var rust = Lit(new Color(0.22f, 0.12f, 0.08f), 0.2f, 0.3f);
            float W = _cfg.width, H = _cfg.height;
            // I-beam columns against the walls
            for (float x = 80; x < W; x += 160) IBeamZ(steel, x, 30f, 0f, WallH);
            for (float y = 110; y < 340; y += 115) { IBeamX(steel, 12f, y, 0f, WallH, 1); IBeamX(steel, 628f, y, 0f, WallH, -1); }
            // ceiling-line ducts and pipes along the three walls
            Box(duct, 14, 30.5f, 2.5f, W - 14, 38f, 2.85f); for (float x = 40; x < W; x += 90) Box(dark, x, 30.4f, 2.48f, x + 3, 38.2f, 2.87f);
            PipeX(steel, 14, W - 14, 42f, 2.7f, 2.2f); PipeX(rust, 14, W - 14, 46f, 2.62f, 1.3f);
            Box(duct, 13, 40, 2.55f, 20, H - 30, 2.85f); Box(duct, W - 20, 40, 2.55f, W - 13, H - 30, 2.85f);
            PipeY(steel, 24f, 40, H - 30, 2.4f, 1.6f); PipeY(steel, W - 24f, 40, H - 30, 2.4f, 1.6f);
            // cable trays under the ducts
            var tray = SteelMat(0.16f, 0.4f);
            Box(tray, 14, 31f, 2.2f, W - 14, 36f, 2.26f); Box(tray, 14, 31f, 2.2f, W - 14, 31.6f, 2.36f); Box(tray, 14, 35.4f, 2.2f, W - 14, 36f, 2.36f);
            // chain-link fence on top of the low front wall, posts every 80 px (gaps at the exit doors)
            var link = ClubMaterials.AlphaTex(ClubTextures.ChainLink(), new Color(0.8f, 0.8f, 0.85f, 0.85f));
            float fh = 1.9f;
            for (float x0 = 0; x0 < W; x0 += 80)
            {
                bool door = false; foreach (var e in _cfg.exits) if (e.y > H * 0.5f && Mathf.Abs(e.x - (x0 + 40)) < 55) door = true;
                if (!door) FaceZ(link, x0 + 2, x0 + 78, 349.5f, LowWallH + 0.05f, fh, new Vector4(0, 0, 8f, 6f));
                Box(steel, x0 - 1f, 348.5f, LowWallH, x0 + 1f, 350.5f, fh + 0.05f);
            }
            Box(steel, 0, 348.5f, fh, W, 350.5f, fh + 0.06f);
        }

        void IBeamZ(Material m, float x, float y, float h0, float h1)   // column on the back wall (flanges parallel to the wall)
        {
            Box(m, x - 4, y, h0, x + 4, y + 1.2f, h1); Box(m, x - 4, y + 5f, h0, x + 4, y + 6.2f, h1); Box(m, x - 0.6f, y, h0, x + 0.6f, y + 6.2f, h1);
            Box(m, x - 6, y, h0, x + 6, y + 8f, h0 + 0.12f);
        }
        void IBeamX(Material m, float x, float y, float h0, float h1, int dir)
        {
            float a = dir > 0 ? x : x - 6.2f; Box(m, a, y - 4, h0, a + 1.2f, y + 4, h1); Box(m, a + 5f, y - 4, h0, a + 6.2f, y + 4, h1); Box(m, a, y - 0.6f, h0, a + 6.2f, y + 0.6f, h1);
        }

        // ------------------------------------------------------------------ dance floor: dark steel plates with a faint red light grid
        void DanceFloor()
        {
            const int tx = 14, ty = 9; const float tile = 20f;
            float x0 = 180f, y0 = 116f;
            var tex = new Texture2D(tx, ty, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "ClubTiles" };
            var mat = ClubMaterials.EmissiveTex(tex, new Color(0.035f, 0.035f, 0.04f), 1.2f);
            _anim.TileTex = tex; _anim.TilesX = tx; _anim.TilesY = ty;
            for (int y = 0; y < ty; y++)
                for (int x = 0; x < tx; x++)
                {
                    float u = (x + 0.5f) / tx, v = (y + 0.5f) / ty;
                    FaceUp(mat, x0 + x * tile + 1.2f, y0 + y * tile + 1.2f, x0 + (x + 1) * tile - 1.2f, y0 + (y + 1) * tile - 1.2f, 0.02f, new Vector4(u, v, 0, 0));
                }
            var frame = SteelMat(0.12f, 0.5f);
            float x1 = x0 + tx * tile, y1 = y0 + ty * tile;
            Box(frame, x0 - 2, y0 - 2, 0, x1 + 2, y0, 0.03f); Box(frame, x0 - 2, y1, 0, x1 + 2, y1 + 2, 0.03f);
            Box(frame, x0 - 2, y0, 0, x0, y1, 0.03f); Box(frame, x1, y0, 0, x1 + 2, y1, 0.03f);
            FaceUp(Lit(new Color(0.015f, 0.015f, 0.02f), 0.5f, 0.5f), x0, y0, x1, y1, 0.012f, FullUv);
        }

        // ------------------------------------------------------------------ exits: plain white stencil EXIT on a dark plate
        void Exits()
        {
            int n = _cfg.exits.Length;
            _anim.ExitPos = (Vector2[])_cfg.exits.Clone();
            _anim.ExitSign = new Material[n]; _anim.ExitGlow = new Material[n];
            var signTex = ClubTextures.Sign("EXIT", new Color32(12, 12, 14, 255), new Color32(190, 190, 195, 255), new Color32(240, 240, 245, 255));
            var glowTex = ClubTextures.SoftGlow(true);
            var steel = SteelMat(0.2f); var leaf = SteelMat(0.1f, 0.4f);
            var tube = Neon(ColdWhite, 1.4f);
            for (int i = 0; i < n; i++)
            {
                var sp = _cfg.exits[i]; bool top = sp.y < _cfg.height * 0.5f;
                var sign = ClubMaterials.UnlitTex(signTex, new Color(1.1f, 1.1f, 1.1f)); _anim.ExitSign[i] = sign;
                var glow = ClubMaterials.AddTex(glowTex, new Color(1f, 0.12f, 0.08f, 0.06f)); _anim.ExitGlow[i] = glow;
                float x = sp.x;
                if (top)
                {
                    Box(steel, x - 27, 30f, 0, x - 24, 33f, 2.4f); Box(steel, x + 24, 30f, 0, x + 27, 33f, 2.4f); Box(steel, x - 27, 30f, 2.3f, x + 27, 33f, 2.46f);
                    Box(leaf, x - 24, 30f, 0, x - 0.5f, 33.4f, 2.3f); Box(leaf, x + 0.5f, 30f, 0, x + 24, 33.4f, 2.3f);
                    Box(tube, x - 14, 33.6f, 2.2f, x + 14, 34.4f, 2.25f);          // bare tube over the door
                    Box(steel, x - 18, 33.6f, 0.95f, x - 3, 34.4f, 1.03f); Box(steel, x + 3, 33.6f, 0.95f, x + 18, 34.4f, 1.03f);  // push bars
                    FaceZ(sign, x - 16, x + 16, 33.3f, 2.5f, 3.0f - 0.04f, FullUv);
                }
                else
                {
                    Box(Lit(new Color(0.03f, 0.03f, 0.035f), 0.5f), x - 27, 336f, 0, x + 27, 348f, 0.02f);
                    Box(steel, x - 27, 346f, 0, x + 27, 348f, 0.03f); Box(steel, x - 27, 336f, 0, x - 25.5f, 346f, 0.03f); Box(steel, x + 25.5f, 336f, 0, x + 27, 346f, 0.03f);
                    Box(steel, x - 17, 349f, LowWallH, x + 17, 352f, LowWallH + 0.06f);
                    FaceZ(sign, x - 16, x + 16, 352.2f, LowWallH + 0.06f, LowWallH + 0.62f, FullUv);
                }
                FaceUp(glow, sp.x - 30, sp.y - 20, sp.x + 30, sp.y + 20, 0.03f, FullUv);
            }
        }

        // ------------------------------------------------------------------ pillars: raw concrete columns on steel plinths
        void Pillars()
        {
            var body = ConcreteMat(11, 1.4f);
            var plinth = SteelMat(0.12f, 0.4f); var angle = SteelMat(0.25f, 0.5f);
            var posterMat = ClubMaterials.UnlitTex(_atlas, new Color(0.45f, 0.45f, 0.47f));
            var lampRed = Neon(Red, 1.8f);
            int idx = 0;
            foreach (var b in _cfg.boxes)
            {
                if (!b.id.StartsWith("pillar")) continue;
                float x0 = b.x, y0 = b.y, x1 = b.x + b.w, y1 = b.y + b.h, ph = 3f;
                Box(plinth, x0 - 1f, y0 - 1f, 0, x1 + 1f, y1 + 1f, 0.3f);
                Box(body, x0, y0, 0.3f, x1, y1, ph);
                Box(plinth, x0 - 1f, y0 - 1f, ph, x1 + 1f, y1 + 1f, ph + 0.15f);
                // steel angle irons on the two camera-side corners and a small red work lamp
                Box(angle, x0 - 0.2f, y1 - 0.2f, 0.3f, x0 + 1.2f, y1 + 1f, ph); Box(angle, x1 - 1.2f, y1 - 0.2f, 0.3f, x1 + 0.2f, y1 + 1f, ph);
                Box(lampRed, (x0 + x1) * 0.5f - 3f, y1 + 0.3f, 2.55f, (x0 + x1) * 0.5f + 3f, y1 + 0.9f, 2.62f);
                if (idx % 2 == 0) FaceZ(posterMat, (x0 + x1) * 0.5f - 8f, (x0 + x1) * 0.5f + 8f, y1 + 0.2f, 1.0f, 2.1f, ClubTextures.PosterUv((idx * 3 + 1) % 8));
                for (int k = 0; k < 2; k++)
                {
                    float sx = Mathf.Lerp(x0 + 3, x1 - 3, (float)_rnd.NextDouble()), sh = 0.4f + (float)_rnd.NextDouble() * 1.2f, sz = 7f + (float)_rnd.NextDouble() * 3f;
                    FaceZ(posterMat, sx - sz * 0.5f, sx + sz * 0.5f, y1 + 0.25f, sh, sh + sz * 0.05f, ClubTextures.StickerUv(_rnd.Next(8)));
                }
                idx++;
            }
        }

        // ------------------------------------------------------------------ lamps with light beams
        void Lamps()
        {
            var beamTex = ClubTextures.SoftGlow(false, true);
            _anim.LampA = ClubMaterials.AddTex(beamTex, new Color(1f, 0.08f, 0.1f, 0.4f)); _anim.LampB = ClubMaterials.AddTex(beamTex, new Color(0.85f, 0.92f, 1f, 0.4f));
            var housing = SteelMat(0.08f, 0.45f); var lens = Neon(Color.white, 1.6f);
            for (int i = 0; i < _cfg.lampX.Length; i++)
            {
                float x = _cfg.lampX[i];
                Box(housing, x - 2.4f, 30f, 2.62f, x + 2.4f, 34f, 2.86f);
                Box(lens, x - 1.6f, 34f, 2.68f, x + 1.6f, 34.4f, 2.8f);
                var beam = i % 2 == 0 ? _anim.LampA : _anim.LampB;
                _mb.Quad(beam, P(x - 9, 30.6f, 1.15f), P(x + 9, 30.6f, 1.15f), P(x + 2, 30.6f, 2.66f), P(x - 2, 30.6f, 2.66f),
                    new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), Vector3.back);
            }
        }

        // ------------------------------------------------------------------ wall posters (a few, faded) and stickers
        void Posters()
        {
            var mat = ClubMaterials.UnlitTex(_atlas, new Color(0.42f, 0.42f, 0.44f));
            foreach (float x in new[] { 150f, 488f })
                FaceZ(mat, x - 9, x + 9, 30.45f, 0.9f, 2.2f, ClubTextures.PosterUv(_rnd.Next(8)));
            foreach (float y in new[] { 262f, 306f })
                FaceX(mat, 12.45f, y - 9, y + 9, 0.9f, 2.2f, ClubTextures.PosterUv(_rnd.Next(8)), 1);
            FaceX(mat, 627.55f, 306 - 9, 306 + 9, 0.9f, 2.2f, ClubTextures.PosterUv(_rnd.Next(8)), -1);
            for (int k = 0; k < 10; k++)
            {
                float sz = 5f + (float)_rnd.NextDouble() * 3f, h0 = 0.25f + (float)_rnd.NextDouble() * 0.5f;
                int side = _rnd.Next(3); var uv = ClubTextures.StickerUv(_rnd.Next(8));
                if (side == 0) { float x = 70 + (float)_rnd.NextDouble() * 500; if (Blocked(x)) continue; FaceZ(mat, x - sz * 0.5f, x + sz * 0.5f, 30.5f, h0, h0 + sz * 0.05f, uv); }
                else if (side == 1) { float y = 250 + (float)_rnd.NextDouble() * 90; FaceX(mat, 12.5f, y - sz * 0.5f, y + sz * 0.5f, h0, h0 + sz * 0.05f, uv, 1); }
                else { float y = 296 + (float)_rnd.NextDouble() * 45; FaceX(mat, 627.5f, y - sz * 0.5f, y + sz * 0.5f, h0, h0 + sz * 0.05f, uv, -1); }
            }
        }

        // regions of the top wall that are taken (doors, speakers, stage screen, corners)
        static bool Blocked(float x) => x < 72 || x > 568 || (x > 82 && x < 134) || (x > 506 && x < 558) || (x > 186 && x < 230) || (x > 408 && x < 454) || (x > 236 && x < 404);

        // ------------------------------------------------------------------ bar: concrete + steel, back-lit bottle shelf
        void Bar()
        {
            var conc = ConcreteMat(31, 1.3f, 0.15f);
            var top = SteelMat(0.28f, 0.7f);
            var chrome = Lit(new Color(0.75f, 0.76f, 0.82f), 0.8f, 0.9f);
            Box(conc, 572, 108, 0, 594, 268, 1.0f); Box(top, 570, 106, 1.0f, 596, 270, 1.1f);
            Box(Neon(Red, 1.8f), 571.4f, 108, 0.1f, 572f, 268, 0.16f);    // red under-glow at the foot of the counter
            var glass = Lit(new Color(0.75f, 0.85f, 0.9f), 0.9f);
            for (int i = 0; i < 12; i++) { float y = 116 + i * 12.5f + (float)_rnd.NextDouble() * 3f; Cyl(glass, 575f + (float)_rnd.NextDouble() * 6f, y, 1.1f, 1.24f, 1.2f, 8); }
            foreach (float y in new[] { 150f, 165f, 180f }) { Cyl(chrome, 590, y, 1.1f, 1.4f, 1.1f, 8); Box(chrome, 584, y - 0.6f, 1.36f, 590, y + 0.6f, 1.44f); }
            Box(Lit(Dark, 0.5f), 582, 240, 1.1f, 592, 256, 1.28f); Box(Neon(Amber, 1.2f), 582, 240.2f, 1.18f, 583f, 255.8f, 1.27f);
            // steel stools
            var seat = SteelMat(0.16f, 0.45f);
            foreach (var b in _cfg.boxes)
            {
                if (!b.id.StartsWith("stool")) continue;
                float cx = b.x + b.w * 0.5f, cy = b.y + b.h * 0.5f;
                Cyl(seat, cx, cy, 0.52f, 0.62f, 5.2f, 12);
                Cyl(chrome, cx, cy, 0.05f, 0.52f, 0.9f, 8); Cyl(chrome, cx, cy, 0f, 0.05f, 5f, 12); Cyl(chrome, cx, cy, 0.2f, 0.24f, 4f, 12);
            }
            // back bar: raw cabinet, steel shelves, red-amber backlight, bottles
            float bx0 = 610, bx1 = 628, by0 = 88, by1 = 292;
            Box(conc, bx0, by0, 0, bx1, by1, 1.0f); Box(top, bx0 - 1, by0 - 1, 1.0f, bx1, by1 + 1, 1.06f);
            var frame = SteelMat(0.12f, 0.35f);
            Box(frame, bx0, by0, 1.06f, bx1, by0 + 2, 2.62f); Box(frame, bx0, by1 - 2, 1.06f, bx1, by1, 2.62f); Box(frame, bx0, by0, 2.58f, bx1, by1, 2.68f);
            Box(ClubMaterials.Glow(new Color(0.85f, 0.16f, 0.06f), 1.3f), bx1 - 2, by0 + 2, 1.06f, bx1, by1 - 2, 2.58f);
            float[] shelves = { 1.32f, 1.8f, 2.26f };
            Color[] bc = { new Color(0.9f, 0.5f, 0.1f), new Color(0.2f, 0.55f, 0.3f), new Color(0.85f, 0.9f, 0.85f), new Color(0.35f, 0.2f, 0.1f), new Color(0.9f, 0.85f, 0.7f), new Color(0.6f, 0.1f, 0.08f) };
            var strip = Neon(ColdWhite, 1.4f);
            foreach (float sh in shelves)
            {
                Box(SteelMat(0.2f, 0.5f), bx0 + 1, by0 + 2, sh - 0.04f, bx1 - 2, by1 - 2, sh);
                Box(strip, bx0 + 0.5f, by0 + 2, sh - 0.07f, bx0 + 1.2f, by1 - 2, sh - 0.04f);
                for (float y = by0 + 6; y < by1 - 4; y += 5.2f + (float)_rnd.NextDouble() * 1.6f)
                {
                    var m = ClubMaterials.Glow(bc[_rnd.Next(bc.Length)], 0.75f, 0.7f);
                    float x = 616f + (float)_rnd.NextDouble() * 7f, h = 0.2f + (float)_rnd.NextDouble() * 0.14f;
                    Cyl(m, x, y, sh, sh + h, 1.35f, 8); Cyl(m, x, y, sh + h, sh + h + 0.1f, 0.55f, 6);
                }
            }
            // plain stencil BAR sign facing the room
            var barTex = ClubTextures.Neon("BAR", new Color32(255, 70, 60, 255));
            _anim.BarSign = ClubMaterials.UnlitTex(barTex, new Color(1.1f, 1.1f, 1.1f));
            FaceX(_anim.BarSign, bx0 - 0.4f, 150, 226, 2.55f, 3.15f, FullUv, -1);
            var z = _cfg.barZone;
            _anim.BarGlow = ClubMaterials.AddTex(ClubTextures.SoftGlow(true), new Color(1f, 0.5f, 0.2f, 0f));
            FaceUp(_anim.BarGlow, z.xMin, z.yMin, z.xMax, z.yMax, 0.035f, FullUv);
        }

        // ------------------------------------------------------------------ DJ booth: raised concrete + steel block, red lamp
        void DjBooth()
        {
            float x0 = 236, x1 = 404, y0 = 30, y1 = 102;
            var stage = ConcreteMat(41, 1.2f, 0.2f);
            Box(stage, x0, y0, 0, x1, y1, StageH);
            Box(SteelMat(0.2f, 0.45f), x0 + 2, y0, StageH, x1 - 2, y1 - 2, StageH + 0.03f);
            Box(SteelMat(0.12f, 0.5f), x0 - 0.5f, y1 - 0.5f, 0f, x1 + 0.5f, y1 + 0.5f, StageH + 0.04f);
            var led = new Texture2D(28, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "ClubLed" };
            _anim.LedTex = led;
            var ledMat = ClubMaterials.UnlitTex(led, new Color(2f, 2f, 2f));
            for (int i = 0; i < 28; i++)
            {
                float a = x0 + 2 + i * ((x1 - x0 - 4) / 28f), b = a + (x1 - x0 - 4) / 28f - 0.6f;
                _mb.Quad(ledMat, P(a, y1 + 0.55f, 0.05f), P(b, y1 + 0.55f, 0.05f), P(b, y1 + 0.55f, 0.2f), P(a, y1 + 0.55f, 0.2f),
                    new Vector2((i + 0.5f) / 28f, 0.5f), new Vector2((i + 0.5f) / 28f, 0.5f), new Vector2((i + 0.5f) / 28f, 0.5f), new Vector2((i + 0.5f) / 28f, 0.5f), Vector3.back);
            }
            // spectrum wall: black screen in a steel frame, red/white bars
            var eq = new Texture2D(32, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "ClubEq" };
            _anim.EqTex = eq;
            Box(SteelMat(0.1f, 0.4f), x0 + 6, 30f, 0.8f, x1 - 6, 31.2f, 2.58f);
            FaceZ(ClubMaterials.UnlitTex(eq, new Color(1.2f, 1.2f, 1.2f)), x0 + 9, x1 - 9, 31.3f, 0.92f, 2.46f, FullUv);
            Box(Neon(Red, 1.8f), x0 + 6, 31.2f, 0.74f, x1 - 6, 32f, 0.82f);
            // DJ table (steel) with decks, mixer, laptop, red lamp
            var table = SteelMat(0.14f, 0.5f);
            float ty0 = 80, ty1 = 97;
            Box(table, 250, ty0, StageH, 390, ty1, 1.0f); Box(Lit(new Color(0.02f, 0.02f, 0.03f), 0.8f), 249, ty0 - 1, 1.0f, 391, ty1 + 1, 1.06f);
            Box(Neon(Red, 1.6f), 252, ty1 + 0.1f, 0.5f, 388, ty1 + 0.5f, 0.56f);
            var deck = Lit(new Color(0.1f, 0.1f, 0.12f), 0.6f, 0.5f); var plat = Lit(new Color(0.75f, 0.75f, 0.8f), 0.8f, 0.9f);
            foreach (float dx in new[] { 272f, 368f })
            {
                float dy = (ty0 + ty1) * 0.5f;
                Box(deck, dx - 10, ty0 + 1, 1.06f, dx + 10, ty1 - 1, 1.17f);
                Cyl(plat, dx - 1, dy, 1.17f, 1.2f, 6.2f, 16); Cyl(Neon(ColdWhite, 1.4f), dx - 1, dy, 1.2f, 1.205f, 2.2f, 12); Cyl(chromeSpindle, dx - 1, dy, 1.2f, 1.26f, 0.5f, 6);
                Box(Neon(Red, 1.5f), dx + 6, ty0 + 2, 1.17f, dx + 8, ty0 + 12, 1.2f);
            }
            Box(deck, 310, ty0 + 1, 1.06f, 330, ty1 - 1, 1.2f);
            for (int i = 0; i < 4; i++) { Box(Neon(i % 2 == 0 ? Red : ColdWhite, 1.6f), 312 + i * 4.6f, ty0 + 3, 1.2f, 313.6f + i * 4.6f, ty0 + 6f, 1.26f); Box(Lit(Steel, 0.7f, 0.8f), 312 + i * 4.6f, ty0 + 9, 1.2f, 313.6f + i * 4.6f, ty1 - 4, 1.23f); }
            Box(Lit(new Color(0.22f, 0.22f, 0.25f), 0.6f, 0.7f), 338, ty0 + 3, 1.06f, 354, ty1 - 2, 1.09f);
            _mb.Quad(Neon(ColdWhite, 1.0f), P(338, ty0 + 3, 1.09f), P(354, ty0 + 3, 1.09f), P(354, ty0 + 2, 1.45f), P(338, ty0 + 2, 1.45f),
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up, new Vector3(0, 0.4f, -1));
            // the red lamp: a gooseneck on the right deck
            Cyl(SteelMat(0.2f), 382, ty0 + 3, 1.06f, 1.7f, 0.4f, 6); Box(Neon(Red, 3f), 379f, ty0 + 1f, 1.68f, 385f, ty0 + 5f, 1.78f);
            // flight cases behind the table
            var fc = Lit(new Color(0.07f, 0.07f, 0.08f), 0.4f, 0.5f);
            Box(fc, 250, 38, StageH, 276, 56, 1.0f); Box(fc, 364, 38, StageH, 390, 56, 1.0f);
        }
        Material chromeSpindle => Lit(new Color(0.9f, 0.9f, 0.95f), 0.9f, 0.9f);

        // big black speaker stacks (taller than the collider, art only)
        void Speakers()
        {
            var cab = Lit(new Color(0.03f, 0.03f, 0.035f), 0.35f, 0.15f);
            var grille = Lit(new Color(0.07f, 0.07f, 0.08f), 0.2f, 0.4f);
            var cone = Lit(new Color(0.1f, 0.1f, 0.12f), 0.2f); var tweet = Lit(Steel, 0.8f, 0.9f); var led = Neon(Red, 2f);
            foreach (var b in _cfg.boxes)
            {
                if (!b.id.StartsWith("speaker")) continue;
                float x0 = b.x, x1 = b.x + b.w, y0 = b.y, y1 = b.y + b.h, cx = (x0 + x1) * 0.5f;
                Box(cab, x0, y0, 0, x1, y1, 0.95f); Box(cab, x0 + 0.5f, y0 + 0.5f, 0.95f, x1 - 0.5f, y1 - 0.5f, 1.75f); Box(cab, x0 + 1f, y0 + 1f, 1.75f, x1 - 1f, y1 - 1f, 2.45f);
                for (int t = 0; t < 3; t++) { float h0 = t == 0 ? 0f : t == 1 ? 0.95f : 1.75f, h1 = t == 0 ? 0.95f : t == 1 ? 1.75f : 2.45f; Box(grille, x0 + 1.2f, y1 - 0.1f, h0 + 0.08f, x1 - 1.2f, y1 + 0.35f, h1 - 0.08f); }
                DiscZ(cone, cx, y1 + 0.5f, 0.48f, 6.2f, 0.8f, 16); DiscZ(cone, cx, y1 + 0.5f, 1.3f, 5.2f, 0.8f, 16); DiscZ(tweet, cx, y1 + 0.4f, 2.0f, 2.6f, 0.8f, 10);
                Box(led, x1 - 4f, y1 + 0.3f, 0.88f, x1 - 2.5f, y1 + 0.8f, 0.94f);
                Box(SteelMat(0.2f), x0, y1 - 0.2f, 0.93f, x1, y1 + 0.4f, 0.97f); Box(SteelMat(0.2f), x0 + 0.5f, y1 - 0.2f, 1.73f, x1 - 0.5f, y1 + 0.4f, 1.77f);
            }
        }

        void Corners()
        {
            var flight = Lit(new Color(0.06f, 0.06f, 0.07f), 0.4f, 0.5f); var edge = SteelMat(0.3f);
            var stencil = Neon(new Color(0.85f, 0.85f, 0.9f), 0.9f);
            foreach (var b in _cfg.boxes)
            {
                if (!b.id.StartsWith("corner")) continue;
                float x0 = b.x, x1 = b.x + b.w, y0 = b.y, y1 = b.y + b.h; bool left = b.id.EndsWith("_l");
                Box(flight, x0 + 1, y0, 0, x1 - 1, y1, 1.0f); Box(edge, x0, y0, 0.96f, x1, y1 + 0.5f, 1.02f);
                Box(flight, left ? x0 + 3 : x0 + 12, y0, 1.02f, left ? x0 + 30 : x1 - 3, y1 - 8, 1.7f);
                Box(stencil, x0 + 6, y1 + 0.1f, 0.35f, x0 + 18, y1 + 0.5f, 0.42f);
                Box(edge, x0 + 1, y1 - 0.1f, 0f, x0 + 2.5f, y1 + 0.5f, 1.0f); Box(edge, x1 - 2.5f, y1 - 0.1f, 0f, x1 - 1, y1 + 0.5f, 1.0f);
            }
        }

        void Coffin()
        {
            var c = _a.Config.Boss.coffin;
            var wood = Lit(new Color(0.06f, 0.035f, 0.04f), 0.5f); var lid = Lit(new Color(0.11f, 0.05f, 0.06f), 0.6f);
            Vector2[] o = { new Vector2(-6, -20), new Vector2(6, -20), new Vector2(9.5f, -10), new Vector2(5.5f, 20), new Vector2(-5.5f, 20), new Vector2(-9.5f, -10) };
            var body = new Vector2[6]; var top = new Vector2[6];
            for (int i = 0; i < 6; i++) { body[i] = new Vector2((c.x + o[i].x) * _s, -(c.y + o[i].y) * _s); top[i] = new Vector2((c.x + o[i].x * 0.88f) * _s, -(c.y + o[i].y * 0.88f) * _s); }
            _mb.Prism(wood, body, StageH * _hk, 0.72f * _hk); _mb.Prism(lid, top, 0.72f * _hk, 0.86f * _hk);
            var metal = Lit(new Color(0.45f, 0.4f, 0.38f), 0.7f, 0.8f);
            Box(metal, c.x - 0.7f, c.y - 14, 0.86f, c.x + 0.7f, c.y + 10, 0.9f); Box(metal, c.x - 4, c.y - 8, 0.86f, c.x + 4, c.y - 6.6f, 0.9f);
            Box(metal, c.x - 10.1f, c.y - 6, 0.5f, c.x - 9.4f, c.y - 2, 0.6f); Box(metal, c.x + 9.4f, c.y - 6, 0.5f, c.x + 10.1f, c.y - 2, 0.6f);
            var g = ClubMaterials.AddTex(ClubTextures.SoftGlow(false), new Color(0.8f, 0.04f, 0.08f, 0.5f));
            FaceUp(g, c.x - 22, c.y - 30, c.x + 22, c.y + 30, StageH + 0.04f, FullUv);
        }

        // ------------------------------------------------------------------ seating: concrete benches with rubber pads (same footprint as the old sofa / armchair)
        enum Back { Left, Top }

        void ConcreteBench(float x0, float y0, float x1, float y1, Back back)
        {
            var conc = ConcreteMat(back == Back.Left ? 51 : 52, 1.3f, 0.12f); var pad = Lit(new Color(0.045f, 0.045f, 0.05f), 0.3f); var steel = SteelMat(0.22f);
            System.Action<Material, float, float, float, float, float, float> R = (m, a0, a1, d0, d1, h0, h1) =>
            {
                if (back == Back.Left) Box(m, x0 + d0, y0 + a0, h0, x0 + d1, y0 + a1, h1);
                else Box(m, x0 + a0, y0 + d0, h0, x0 + a1, y0 + d1, h1);
            };
            float L = back == Back.Left ? y1 - y0 : x1 - x0, D = back == Back.Left ? x1 - x0 : y1 - y0; float back_t = 6f;
            R(conc, 0, L, 0, D, 0f, 0.4f);                       // plinth block
            R(conc, 0, L, 0, back_t, 0.4f, 1.0f);                // backrest wall
            R(steel, 0, L, 0, back_t + 0.4f, 1.0f, 1.05f);       // steel coping
            R(pad, 1, L - 1, back_t + 0.5f, D - 1, 0.4f, 0.5f);  // seat pad
            R(steel, 0, 1.2f, back_t, D, 0.38f, 0.42f); R(steel, L - 1.2f, L, back_t, D, 0.38f, 0.42f);
        }

        void SofaCorner()
        {
            foreach (var b in _cfg.boxes)
            {
                if (b.id == "sofa") ConcreteBench(b.x, b.y, b.x + b.w, b.y + b.h, Back.Left);
                else if (b.id == "armchair") ConcreteBench(b.x, b.y, b.x + b.w, b.y + b.h, Back.Top);
            }
            Cyl(SteelMat(0.2f), 28, 247, 0f, 0.55f, 3.2f, 10); Cyl(Lit(Dark, 0.4f), 28, 247, 0.55f, 0.6f, 3.4f, 10);   // steel drum side table
        }

        // ------------------------------------------------------------------ flight cases / crates, fog machine, haze, clutter
        void Crates()
        {
            var crate = Lit(new Color(0.09f, 0.095f, 0.1f), 0.35f, 0.35f); var rim = SteelMat(0.3f); var stencil = Neon(new Color(0.85f, 0.85f, 0.9f), 0.8f);
            var list = new (float x, float y, float s, float h, float yaw)[]
            { (614, 322, 20, 0, 12), (593, 330, 16, 0, -8), (612, 322, 13, 1.0f, 30), (28, 324, 20, 0, -10), (50, 331, 15, 0, 14), (29, 324, 12, 1.0f, -25) };
            foreach (var c in list)
            {
                float hgt = c.s * 0.05f;
                _mb.Box(crate, P(c.x, c.y, c.h * 1f + hgt * 0.5f), new Vector3(c.s * _s, hgt * _hk, c.s * _s), Quaternion.Euler(0, c.yaw, 0));
                _mb.Box(rim, P(c.x, c.y, c.h + hgt), new Vector3(c.s * _s * 1.04f, 0.06f * _hk, c.s * _s * 1.04f), Quaternion.Euler(0, c.yaw, 0));
                _mb.Box(stencil, P(c.x, c.y, c.h + hgt * 0.5f) + Quaternion.Euler(0, c.yaw, 0) * new Vector3(0, 0, -c.s * 0.5f * _s - 0.004f), new Vector3(c.s * 0.3f * _s, hgt * 0.25f * _hk, 0.006f), Quaternion.Euler(0, c.yaw, 0));
            }
        }

        void FogMachine()
        {
            var body = Lit(new Color(0.04f, 0.04f, 0.045f), 0.5f, 0.5f);
            float fx = 596, fy = 52, fh = 1.72f;
            Box(body, fx - 7, fy - 5, fh, fx + 7, fy + 5, fh + 0.28f); Box(Neon(new Color(1f, 0.1f, 0.1f), 2f), fx - 6, fy + 5f, fh + 0.1f, fx - 4, fy + 5.4f, fh + 0.2f);
            Box(Lit(Steel, 0.8f, 0.9f), fx - 8.5f, fy - 1.5f, fh + 0.1f, fx - 7f, fy + 1.5f, fh + 0.2f);
            var mat = ClubMaterials.AddTex(ClubTextures.SoftGlow(false), new Color(0.7f, 0.75f, 0.85f, 0.12f));
            const int n = 10; _anim.Puffs = new Transform[n]; _anim.PuffRenderers = new Renderer[n];
            var quad = new Mesh { name = "PuffQuad" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
            quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }; quad.triangles = new[] { 0, 2, 1, 2, 3, 1 }; quad.RecalculateNormals();
            var puffRoot = new GameObject("FogPuffs").transform; puffRoot.SetParent(_root, false);
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("Puff" + i); go.transform.SetParent(puffRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                _anim.Puffs[i] = go.transform; _anim.PuffRenderers[i] = r;
            }
            _anim.PuffOrigin = _root.position + P(fx - 8f, fy + 2, fh + 0.15f); _anim.PuffDir = new Vector3(-1f, 0, -0.55f);
        }

        /// <summary>Faint horizontal haze sheets over the room (cheap volumetric feel; the beams read against them).</summary>
        void Haze()
        {
            var tex = ClubTextures.SoftGlow(true);
            foreach (float h in new[] { 0.7f, 1.7f, 2.5f })
                FaceUp(ClubMaterials.AddTex(tex, new Color(0.30f, 0.34f, 0.42f, 0.05f)), 14, 34, 626, 346, h, FullUv);
        }

        void Clutter()
        {
            var geo = _a.Geometry;
            var canCols = new[] { new Color(0.6f, 0.62f, 0.66f), new Color(0.1f, 0.35f, 0.2f), new Color(0.3f, 0.3f, 0.32f) };
            var cupCols = new[] { new Color(0.7f, 0.08f, 0.1f), new Color(0.75f, 0.75f, 0.75f), new Color(0.2f, 0.2f, 0.22f) };
            var bottleCols = new[] { new Color(0.5f, 0.3f, 0.1f), new Color(0.12f, 0.35f, 0.18f), new Color(0.2f, 0.14f, 0.1f) };
            var flyer = new[] { new Color(0.6f, 0.6f, 0.62f), new Color(0.7f, 0.7f, 0.7f), new Color(0.55f, 0.12f, 0.12f) };
            for (int placed = 0, tries = 0; placed < 70 && tries < 1500; tries++)
            {
                float x = 20f + (float)_rnd.NextDouble() * 600f, y = 36f + (float)_rnd.NextDouble() * 306f;
                int kind = _rnd.Next(10);
                var pos = new Vector2(x, y);
                if (!geo.IsFree(pos, 9f)) continue;
                if (Vector2.Distance(pos, _cfg.playerSpawn) < 40f || Vector2.Distance(pos, _cfg.partnerSpawn) < 26f || Vector2.Distance(pos, _cfg.chestPos) < 26f) continue;
                bool near = false; foreach (var e in _cfg.exits) if (Vector2.Distance(pos, e) < 26f) near = true; if (near) continue;
                float yaw = (float)_rnd.NextDouble() * 360f;
                if (kind < 3) { Cyl(Lit(canCols[_rnd.Next(canCols.Length)], 0.7f, 0.7f), x, y, 0f, 0.13f, 1.3f, 8); placed++; }
                else if (kind < 5) { Cyl(Lit(cupCols[_rnd.Next(cupCols.Length)], 0.4f), x, y, 0f, 0.11f, 1.5f, 8, 1.0f); placed++; }
                else if (kind < 6)
                {
                    _mb.Cylinder(Lit(bottleCols[_rnd.Next(bottleCols.Length)], 0.8f), P(x, y, 0.035f), 0.035f, 0.26f, Quaternion.Euler(0, yaw, 90f), 8); placed++;
                }
                else
                {
                    for (int k = 0; k < 2; k++)
                    {
                        float cx = x + (float)_rnd.NextDouble() * 8f - 4f, cy = y + (float)_rnd.NextDouble() * 8f - 4f;
                        FaceUp(Lit(flyer[_rnd.Next(flyer.Length)], 0.1f), cx - 1.1f, cy - 0.7f, cx + 1.1f, cy + 0.7f, 0.025f, FullUv, (float)_rnd.NextDouble() * 180f);
                    }
                    placed++;
                }
            }
        }
    }
}
