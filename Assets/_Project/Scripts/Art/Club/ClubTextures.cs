using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Art.Club
{
    /// <summary>Tiny CPU pixel canvas (shapes, lines, 5x7 pixel font) used to paint the procedural club textures.</summary>
    public sealed class TexCanvas
    {
        public readonly int W, H;
        public readonly Color32[] P;

        public TexCanvas(int w, int h, Color32 fill) { W = w; H = h; P = new Color32[w * h]; Fill(fill); }

        public void Fill(Color32 c) { for (int i = 0; i < P.Length; i++) P[i] = c; }
        public void Set(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < W && y < H) P[y * W + x] = c; }
        public Color32 Get(int x, int y) => P[Mathf.Clamp(y, 0, H - 1) * W + Mathf.Clamp(x, 0, W - 1)];

        public void Rect(int x0, int y0, int w, int h, Color32 c)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(H, y0 + h); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(W, x0 + w); x++) P[y * W + x] = c;
        }

        public void Frame(int x0, int y0, int w, int h, int t, Color32 c)
        {
            Rect(x0, y0, w, t, c); Rect(x0, y0 + h - t, w, t, c); Rect(x0, y0, t, h, c); Rect(x0 + w - t, y0, t, h, c);
        }

        public void Disc(float cx, float cy, float r, Color32 c)
        {
            for (int y = Mathf.Max(0, (int)(cy - r)); y <= Mathf.Min(H - 1, (int)(cy + r)); y++)
                for (int x = Mathf.Max(0, (int)(cx - r)); x <= Mathf.Min(W - 1, (int)(cx + r)); x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) P[y * W + x] = c;
        }

        public void Ring(float cx, float cy, float r, float t, Color32 c)
        {
            for (int y = Mathf.Max(0, (int)(cy - r - t)); y <= Mathf.Min(H - 1, (int)(cy + r + t)); y++)
                for (int x = Mathf.Max(0, (int)(cx - r - t)); x <= Mathf.Min(W - 1, (int)(cx + r + t)); x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d >= r - t * 0.5f && d <= r + t * 0.5f) P[y * W + x] = c;
                }
        }

        public void Line(float x0, float y0, float x1, float y1, float t, Color32 c)
        {
            int n = Mathf.Max(1, (int)(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 1.5f));
            for (int i = 0; i <= n; i++) Disc(Mathf.Lerp(x0, x1, i / (float)n), Mathf.Lerp(y0, y1, i / (float)n), t * 0.5f, c);
        }

        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color32 col)
        {
            int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(W - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1);
            int y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d1 = Sign(p, a, b), d2 = Sign(p, b, c), d3 = Sign(p, c, a);
                    bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                    if (!(neg && pos)) P[y * W + x] = col;
                }
        }
        static float Sign(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

        public void GradientV(int x0, int y0, int w, int h, Color32 bottom, Color32 top)
        {
            for (int y = 0; y < h; y++) { var c = Color32.Lerp(bottom, top, y / (float)Mathf.Max(1, h - 1)); Rect(x0, y0 + y, w, 1, c); }
        }

        // ------------------------------------------------------------- pixel font
        static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            {'A',"01110 10001 10001 11111 10001 10001 10001"}, {'B',"11110 10001 10001 11110 10001 10001 11110"},
            {'C',"01110 10001 10000 10000 10000 10001 01110"}, {'D',"11110 10001 10001 10001 10001 10001 11110"},
            {'E',"11111 10000 10000 11110 10000 10000 11111"}, {'F',"11111 10000 10000 11110 10000 10000 10000"},
            {'G',"01110 10001 10000 10111 10001 10001 01111"}, {'H',"10001 10001 10001 11111 10001 10001 10001"},
            {'I',"01110 00100 00100 00100 00100 00100 01110"}, {'J',"00111 00010 00010 00010 00010 10010 01100"},
            {'K',"10001 10010 10100 11000 10100 10010 10001"}, {'L',"10000 10000 10000 10000 10000 10000 11111"},
            {'M',"10001 11011 10101 10101 10001 10001 10001"}, {'N',"10001 11001 10101 10011 10001 10001 10001"},
            {'O',"01110 10001 10001 10001 10001 10001 01110"}, {'P',"11110 10001 10001 11110 10000 10000 10000"},
            {'Q',"01110 10001 10001 10001 10101 10010 01101"}, {'R',"11110 10001 10001 11110 10100 10010 10001"},
            {'S',"01111 10000 10000 01110 00001 00001 11110"}, {'T',"11111 00100 00100 00100 00100 00100 00100"},
            {'U',"10001 10001 10001 10001 10001 10001 01110"}, {'V',"10001 10001 10001 10001 10001 01010 00100"},
            {'W',"10001 10001 10001 10101 10101 11011 10001"}, {'X',"10001 10001 01010 00100 01010 10001 10001"},
            {'Y',"10001 10001 01010 00100 00100 00100 00100"}, {'Z',"11111 00001 00010 00100 01000 10000 11111"},
            {'!',"00100 00100 00100 00100 00100 00000 00100"}, {'-',"00000 00000 00000 11111 00000 00000 00000"},
            {' ',"00000 00000 00000 00000 00000 00000 00000"},
        };

        /// <summary>Width in pixels of a string at the given scale.</summary>
        public static int TextWidth(string s, int scale) => s.Length * 6 * scale - scale;

        /// <summary>Draws pixel text with its lower-left corner at (x,y). Returns the width drawn.</summary>
        public int Text(int x, int y, string s, int scale, Color32 c)
        {
            int cx = x;
            foreach (char ch in s)
            {
                if (Glyphs.TryGetValue(char.ToUpperInvariant(ch), out var g))
                {
                    var rows = g.Split(' ');
                    for (int r = 0; r < 7; r++)
                        for (int col = 0; col < 5; col++)
                            if (rows[r][col] == '1') Rect(cx + col * scale, y + (6 - r) * scale, scale, scale, c);
                }
                cx += 6 * scale;
            }
            return cx - x - scale;
        }

        /// <summary>Text with a dark outline (posters, signs).</summary>
        public void TextOutlined(int x, int y, string s, int scale, Color32 c, Color32 outline)
        {
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (dx != 0 || dy != 0) Text(x + dx * Mathf.Max(1, scale / 2), y + dy * Mathf.Max(1, scale / 2), s, scale, outline);
            Text(x, y, s, scale, c);
        }

        public Texture2D ToTexture(FilterMode filter, TextureWrapMode wrap, bool mips = false)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, mips) { filterMode = filter, wrapMode = wrap, name = "ClubTex" };
            t.SetPixels32(P); t.Apply(mips, false);
            return t;
        }
    }

    /// <summary>
    /// Procedural CC0-free textures of the club: concrete floor, graffiti walls, the poster/sticker atlas, EXIT and BAR
    /// signs and soft glow gradients. Generated once per club from fixed seeds, so every run looks identical.
    /// </summary>
    public static class ClubTextures
    {
        static readonly Color32 Magenta = new Color32(255, 40, 160, 255), Cyan = new Color32(30, 230, 255, 255), Purple = new Color32(130, 50, 230, 255),
            Yellow = new Color32(255, 220, 40, 255), Green = new Color32(60, 255, 110, 255), Black = new Color32(10, 8, 16, 255), White = new Color32(245, 240, 250, 255),
            Orange = new Color32(255, 120, 30, 255), Red = new Color32(230, 30, 50, 255);

        public const int PosterCols = 4, PosterRows = 2, PosterCount = 8, StickerCount = 8;
        public const int AtlasW = 1024, AtlasH = 1024, PosterW = 256, PosterH = 384, StickerS = 128;

        /// <summary>UV rect (x,y,w,h) of poster <paramref name="i"/> in the atlas.</summary>
        public static Vector4 PosterUv(int i) { int c = i % PosterCols, r = i / PosterCols; return new Vector4(c * 0.25f + 0.004f, 0.25f + r * 0.375f + 0.004f, 0.25f - 0.008f, 0.375f - 0.008f); }
        /// <summary>UV rect of sticker <paramref name="i"/> (bottom strip of the atlas).</summary>
        public static Vector4 StickerUv(int i) { int c = i % 8; return new Vector4(c * 0.125f + 0.004f, 0.004f, 0.125f - 0.008f, 0.25f - 0.008f); }

        public static Texture2D Concrete()
        {
            var r = new System.Random(101);
            var c = new TexCanvas(256, 256, new Color32(36, 33, 44, 255));
            for (int i = 0; i < c.P.Length; i++) { int n = r.Next(-5, 6); var p = c.P[i]; c.P[i] = new Color32((byte)(p.r + n), (byte)(p.g + n), (byte)(p.b + n), 255); }
            for (int k = 0; k < 14; k++) c.Disc(r.Next(256), r.Next(256), r.Next(8, 30), new Color32((byte)(30 + r.Next(6)), (byte)(27 + r.Next(6)), (byte)(38 + r.Next(6)), 255));
            for (int k = 0; k < 6; k++) { float x = r.Next(256), y = r.Next(256); c.Line(x, y, x + r.Next(-60, 60), y + r.Next(-60, 60), 1f, new Color32(22, 20, 28, 255)); }
            c.Line(0, 0, 0, 255, 2, new Color32(26, 24, 33, 255)); c.Line(0, 0, 255, 0, 2, new Color32(26, 24, 33, 255));
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Repeat, true);
        }

        // ---- Berlin bunker textures: raw concrete, grating, chain link -------------------------------------------------
        static float Hash01(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFF) / 65535f; } }

        /// <summary>Smooth value noise in [0,1], <paramref name="cell"/> pixels per lattice cell, tiling over <paramref name="size"/>.</summary>
        static float Noise(float x, float y, int cell, int size, int seed)
        {
            float fx = x / cell, fy = y / cell; int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy); float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            int n = Mathf.Max(1, size / cell);
            float a = Hash01(((x0 % n) + n) % n, ((y0 % n) + n) % n, seed), b = Hash01((((x0 + 1) % n) + n) % n, ((y0 % n) + n) % n, seed);
            float c = Hash01(((x0 % n) + n) % n, (((y0 + 1) % n) + n) % n, seed), d = Hash01((((x0 + 1) % n) + n) % n, (((y0 + 1) % n) + n) % n, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static Color32 Grey(float v, float warm = 0f) => new Color32((byte)Mathf.Clamp(v * 255f + warm * 6f, 0, 255), (byte)Mathf.Clamp(v * 255f, 0, 255), (byte)Mathf.Clamp(v * 255f - warm * 6f + 3f, 0, 255), 255);

        /// <summary>Dark poured concrete floor: mottled, hairline cracks, expansion joints, oil stains (tiles every 4 m).</summary>
        public static Texture2D FloorConcrete()
        {
            const int S = 256; var r = new System.Random(311);
            var c = new TexCanvas(S, S, new Color32(40, 40, 42, 255));
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float v = 0.17f + 0.07f * Noise(x, y, 64, S, 1) + 0.045f * Noise(x, y, 16, S, 2) + 0.03f * Noise(x, y, 4, S, 3) + (Hash01(x, y, 9) - 0.5f) * 0.03f;
                    float stain = Noise(x, y, 48, S, 7); if (stain > 0.74f) v *= 0.86f;
                    c.P[y * S + x] = Grey(v, 0.4f);
                }
            for (int k = 0; k < 5; k++) { float x = r.Next(S), y = r.Next(S); for (int s = 0; s < 6; s++) { float nx = x + r.Next(-18, 19), ny = y + r.Next(4, 22); c.Line(x, y, nx, ny, 1f, new Color32(18, 18, 19, 255)); x = nx; y = ny; } }
            c.Rect(0, 0, S, 2, new Color32(14, 14, 15, 255)); c.Rect(0, 0, 2, S, new Color32(14, 14, 15, 255)); c.Rect(0, S / 2, S, 1, new Color32(24, 24, 25, 255));
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Repeat, true);
        }

        /// <summary>Board-formed concrete wall (4 m x 3 m): vertical form-work boards, tie holes, rust and damp streaks, a few muted tags.</summary>
        public static Texture2D BoardWall(int seed)
        {
            const int W = 512, H = 384; var r = new System.Random(seed);
            var c = new TexCanvas(W, H, new Color32(70, 70, 72, 255));
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int board = x / 32; float bt = 0.04f * (Hash01(board, 0, seed) - 0.5f) * 2f;
                    float grain = Noise(x * 0.25f, y, 24, 128, seed) * 0.05f;
                    float v = 0.30f + bt + 0.06f * Noise(x, y, 96, 384, seed + 1) + 0.04f * Noise(x, y, 12, 384, seed + 2) + grain + (Hash01(x, y, 5) - 0.5f) * 0.035f;
                    if (x % 32 < 2) v -= 0.07f;                                       // board seam
                    float streak = Noise(x * 3f, y * 0.12f, 24, 384, seed + 3); if (streak > 0.62f) v -= (streak - 0.62f) * 0.5f;   // damp run-off
                    c.P[y * W + x] = Grey(v, 0.5f);
                }
            for (int row = 0; row < 3; row++) for (int col = 0; col < 8; col++) { int tx = col * 64 + 16, ty = 48 + row * 128; c.Disc(tx, ty, 3.2f, new Color32(32, 32, 34, 255)); c.Disc(tx, ty - 5, 2f, new Color32(70, 48, 36, 255)); }
            c.Rect(0, 0, W, 5, new Color32(30, 30, 32, 255));                         // dark skirting
            c.Rect(0, 150, W, 2, new Color32(46, 46, 48, 255));                       // pour joint
            for (int k = 0; k < 6; k++) { int x = r.Next(W), y0 = r.Next(40, 360); c.Line(x, y0, x + r.Next(-3, 4), y0 - r.Next(30, 120), 2f, new Color32(60, 48, 40, 255)); }   // rust
            Color32[] tags = { new Color32(168, 168, 170, 255), new Color32(150, 26, 30, 255), new Color32(110, 110, 114, 255) };
            for (int k = 0; k < 3; k++)
            {
                var col = tags[r.Next(tags.Length)]; float x = r.Next(30, 360), y = r.Next(90, 300);
                if (k == 0) c.Text((int)x, (int)y, new[] { "HALLE", "BASS", "NO SUN", "1989" }[r.Next(4)], r.Next(3, 5), col);
                else { float px = x, py = y; for (int s = 0; s < 4; s++) { float nx = px + r.Next(14, 40), ny = y + r.Next(-25, 25); c.Line(px, py, nx, ny, 4f, col); px = nx; py = ny; } c.Line(x + 20, y, x + 20, y - r.Next(10, 40), 1.5f, col); }
            }
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Repeat, true);
        }

        /// <summary>Diamond chain-link mesh with transparent holes (alpha material).</summary>
        public static Texture2D ChainLink()
        {
            const int S = 64; var c = new TexCanvas(S, S, new Color32(0, 0, 0, 0)); var wire = new Color32(150, 152, 158, 255);
            for (int i = -S; i < S * 2; i += 16) { c.Line(i, 0, i + S, S, 1.2f, wire); c.Line(i, S, i + S, 0, 1.2f, wire); }
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Repeat, true);
        }

        /// <summary>Perforated steel plate with a diamond tread (bar / stage inserts, grating).</summary>
        public static Texture2D Grating()
        {
            const int S = 64; var c = new TexCanvas(S, S, new Color32(30, 31, 34, 255));
            for (int y = 0; y < S; y += 8) for (int x = 0; x < S; x += 8) c.Rect(x + 1, y + 1, 6, 6, new Color32(9, 9, 10, 255));
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Repeat, true);
        }

        /// <summary>Graffiti wall tile (4 m x 3 m). Two seeds give two variants.</summary>
        public static Texture2D GraffitiWall(int seed)
        {
            var r = new System.Random(seed);
            var c = new TexCanvas(512, 384, new Color32(44, 36, 62, 255));
            for (int i = 0; i < c.P.Length; i++) { int n = r.Next(-4, 5); var p = c.P[i]; c.P[i] = new Color32((byte)(p.r + n), (byte)(p.g + n), (byte)(p.b + n), 255); }
            // concrete panels
            for (int x = 0; x < 512; x += 128) c.Rect(x, 0, 2, 384, new Color32(28, 22, 40, 255));
            c.Rect(0, 190, 512, 2, new Color32(28, 22, 40, 255));
            // painted base band
            c.Rect(0, 0, 512, 56, new Color32(22, 16, 34, 255)); c.Rect(0, 56, 512, 4, Purple);
            Color32[] pal = { Magenta, Cyan, Yellow, Green, White, Orange };
            string[] words = { "VAMP", "RAVE", "BASS", "NIGHT", "BITE", "DARK", "TECHNO", "NO SUN" };
            for (int k = 0; k < 7; k++)
            {
                var col = pal[r.Next(pal.Length)]; float x = r.Next(30, 400), y = r.Next(90, 330);
                if (k % 3 == 0) { int sc = r.Next(3, 6); string w = words[r.Next(words.Length)]; c.TextOutlined((int)x, (int)y, w, sc, col, new Color32(10, 8, 16, 255)); }
                else
                {
                    // spray tag: squiggle + drips
                    float px = x, py = y; float t = r.Next(5, 9);
                    for (int s = 0; s < 4; s++) { float nx = px + r.Next(20, 60), ny = y + r.Next(-35, 35); c.Line(px, py, nx, ny, t, col); px = nx; py = ny; }
                    for (int d = 0; d < 3; d++) { float dx = x + r.Next(0, 120); c.Line(dx, y, dx, Mathf.Max(60, y - r.Next(15, 60)), 2f, col); }
                }
            }
            for (int k = 0; k < 5; k++) c.Rect(r.Next(512), r.Next(70, 360), r.Next(16, 34), r.Next(10, 22), pal[r.Next(pal.Length)]);
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Repeat, true);
        }

        /// <summary>Poster atlas: 8 posters (4x2, 256x384 each) on top, 8 round-ish stickers (128x128) in the bottom strip.</summary>
        public static Texture2D PosterAtlas()
        {
            var c = new TexCanvas(AtlasW, AtlasH, Black);
            for (int i = 0; i < PosterCount; i++) Poster(c, (i % PosterCols) * PosterW, 256 + (i / PosterCols) * PosterH, i);
            for (int i = 0; i < StickerCount; i++) Sticker(c, i * StickerS, 0, i);
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Clamp, true);
        }

        static void Poster(TexCanvas c, int ox, int oy, int id)
        {
            int w = PosterW, h = PosterH;
            switch (id)
            {
                case 0: // AFTER HOUR
                    c.GradientV(ox, oy, w, h, new Color32(40, 10, 90, 255), new Color32(220, 30, 150, 255));
                    c.Disc(ox + 128, oy + 250, 80, Cyan); c.Disc(ox + 150, oy + 262, 66, new Color32(150, 40, 200, 255));
                    for (int i = 0; i < 5; i++) c.Rect(ox, oy + 190 + i * 9, w, 4, new Color32(40, 10, 90, 255));
                    c.TextOutlined(ox + 26, oy + 120, "AFTER", 7, White, Black); c.TextOutlined(ox + 36, oy + 60, "HOUR", 8, Yellow, Black);
                    break;
                case 1: // BVICI
                    c.Fill(Black); c.Rect(ox, oy, w, h, new Color32(18, 6, 12, 255));
                    c.Disc(ox + 128, oy + 230, 84, Red); c.Disc(ox + 128, oy + 230, 60, White); c.Disc(ox + 128, oy + 230, 28, Black);
                    c.Rect(ox + 124, oy + 190, 8, 80, Red);
                    c.TextOutlined(ox + 26, oy + 70, "BVICI", 7, Red, Black); c.Text(ox + 82, oy + 30, "LIVE", 4, White);
                    break;
                case 2: // RAVE
                    c.Rect(ox, oy, w, h, Black);
                    for (int i = -h; i < w; i += 44) c.Line(ox + i, oy, ox + i + h, oy + h, 18, (i / 44) % 2 == 0 ? Cyan : Magenta);
                    c.Rect(ox + 20, oy + 150, 216, 90, Black); c.TextOutlined(ox + 26, oy + 172, "RAVE", 9, White, Black);
                    break;
                case 3: // NO SUN
                    c.Rect(ox, oy, w, h, Yellow); c.Disc(ox + 128, oy + 230, 80, Black); c.Disc(ox + 128, oy + 230, 62, Orange);
                    c.Line(ox + 60, oy + 170, ox + 196, oy + 290, 16, Red);
                    c.Text(ox + 23, oy + 70, "NO SUN", 6, Black);
                    break;
                case 4: // BASS
                    c.Rect(ox, oy, w, h, new Color32(20, 6, 30, 255));
                    for (int i = 0; i < 6; i++) c.Ring(ox + 128, oy + 235, 24 + i * 20, 8, i % 2 == 0 ? Magenta : Purple);
                    c.Disc(ox + 128, oy + 235, 16, White); c.TextOutlined(ox + 24, oy + 50, "BASS", 9, Cyan, Black);
                    break;
                case 5: // VAMP (bat)
                    c.GradientV(ox, oy, w, h, new Color32(20, 8, 40, 255), new Color32(90, 30, 150, 255));
                    c.Disc(ox + 128, oy + 250, 18, Black);
                    c.Tri(new Vector2(ox + 118, oy + 262), new Vector2(ox + 20, oy + 330), new Vector2(ox + 20, oy + 230), Black);
                    c.Tri(new Vector2(ox + 138, oy + 262), new Vector2(ox + 236, oy + 330), new Vector2(ox + 236, oy + 230), Black);
                    c.Tri(new Vector2(ox + 20, oy + 230), new Vector2(ox + 128, oy + 215), new Vector2(ox + 60, oy + 195), Black);
                    c.Tri(new Vector2(ox + 236, oy + 230), new Vector2(ox + 128, oy + 215), new Vector2(ox + 196, oy + 195), Black);
                    c.Disc(ox + 122, oy + 254, 3, Red); c.Disc(ox + 134, oy + 254, 3, Red);
                    c.TextOutlined(ox + 36, oy + 60, "VAMP", 8, Magenta, Black);
                    break;
                case 6: // TECHNO
                    c.Rect(ox, oy, w, h, Black);
                    for (int i = 0; i < 6; i++) { int yy = oy + 150 + i * 36; c.Line(ox + 20, yy, ox + 128, yy + 40, 12, i % 2 == 0 ? Green : Cyan); c.Line(ox + 128, yy + 40, ox + 236, yy, 12, i % 2 == 0 ? Green : Cyan); }
                    c.TextOutlined(ox + 23, oy + 60, "TECHNO", 6, White, Black);
                    break;
                default: // DROP
                    c.GradientV(ox, oy, w, h, Orange, Magenta);
                    c.Tri(new Vector2(ox + 150, oy + 340), new Vector2(ox + 70, oy + 210), new Vector2(ox + 140, oy + 210), Yellow);
                    c.Tri(new Vector2(ox + 120, oy + 230), new Vector2(ox + 190, oy + 230), new Vector2(ox + 90, oy + 100), Yellow);
                    c.TextOutlined(ox + 24, oy + 36, "DROP", 9, White, Black);
                    break;
            }
            c.Frame(ox, oy, w, h, 7, White); c.Frame(ox + 7, oy + 7, w - 14, h - 14, 3, Black);
        }

        static void Sticker(TexCanvas c, int ox, int oy, int id)
        {
            int cx = ox + 64, cy = oy + 64;
            switch (id)
            {
                case 0: c.Disc(cx, cy, 56, Yellow); c.Disc(cx - 18, cy + 14, 8, Black); c.Disc(cx + 18, cy + 14, 8, Black); c.Ring(cx, cy - 6, 28, 7, Black); break;
                case 1: c.Disc(cx, cy + 10, 44, White); c.Rect(cx - 24, oy + 8, 48, 34, White); c.Disc(cx - 16, cy + 8, 11, Black); c.Disc(cx + 16, cy + 8, 11, Black); c.Rect(cx - 2, cy - 14, 4, 14, Black); break;
                case 2: c.Disc(cx - 22, cy + 22, 26, Magenta); c.Disc(cx + 22, cy + 22, 26, Magenta); c.Tri(new Vector2(cx - 46, cy + 12), new Vector2(cx + 46, cy + 12), new Vector2(cx, oy + 8), Magenta); break;
                case 3: c.Tri(new Vector2(cx, oy + 124), new Vector2(cx - 50, oy + 16), new Vector2(cx + 50, oy + 16), Green); c.Tri(new Vector2(cx, oy + 4), new Vector2(cx - 54, oy + 96), new Vector2(cx + 54, oy + 96), Green); c.Disc(cx, cy, 14, Black); break;
                case 4: c.Disc(cx, cy, 58, White); c.Disc(cx, cy, 36, Cyan); c.Disc(cx, cy, 16, Black); break;
                case 5: c.Disc(cx, cy + 8, 14, Black); c.Tri(new Vector2(cx - 6, cy + 14), new Vector2(cx - 58, cy + 40), new Vector2(cx - 58, cy - 6), Black); c.Tri(new Vector2(cx + 6, cy + 14), new Vector2(cx + 58, cy + 40), new Vector2(cx + 58, cy - 6), Black); c.Rect(ox, oy, 128, 6, Purple); break;
                case 6: c.Rect(ox + 4, oy + 4, 120, 120, Orange); c.Tri(new Vector2(cx + 14, oy + 116), new Vector2(cx - 40, cy - 6), new Vector2(cx + 6, cy - 6), Black); c.Tri(new Vector2(cx - 10, cy + 8), new Vector2(cx + 40, cy + 8), new Vector2(cx - 14, oy + 10), Black); break;
                default: c.Disc(cx, cy, 56, Red); c.Line(cx - 30, cy - 30, cx + 30, cy + 30, 14, White); c.Line(cx - 30, cy + 30, cx + 30, cy - 30, 14, White); break;
            }
        }

        /// <summary>Glowing sign texture: dark plate, bright frame and pixel text.</summary>
        public static Texture2D Sign(string text, Color32 plate, Color32 frame, Color32 letters, int w = 128, int h = 48, int scale = 4)
        {
            var c = new TexCanvas(w, h, plate);
            c.Frame(1, 1, w - 2, h - 2, 3, frame);
            int tw = TexCanvas.TextWidth(text, scale);
            c.Text((w - tw) / 2, (h - 7 * scale) / 2, text, scale, letters);
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Clamp, false);
        }

        /// <summary>Neon sign with transparent background (alpha used by additive/alpha materials).</summary>
        public static Texture2D Neon(string text, Color32 col, int w = 128, int h = 56, int scale = 5)
        {
            var c = new TexCanvas(w, h, new Color32(10, 4, 16, 255));
            c.Frame(2, 2, w - 4, h - 4, 3, col);
            int tw = TexCanvas.TextWidth(text, scale);
            int x = (w - tw) / 2, y = (h - 7 * scale) / 2;
            c.Text(x - 1, y, text, scale, new Color32((byte)(col.r / 2), (byte)(col.g / 2), (byte)(col.b / 2), 255));
            c.Text(x, y, text, scale, col);
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Clamp, false);
        }

        /// <summary>Soft white radial / rectangular glow (alpha) used by additive floor glows, fog puffs and lamp beams.</summary>
        public static Texture2D SoftGlow(bool rect, bool beam = false, int n = 64)
        {
            var c = new TexCanvas(n, n, new Color32(255, 255, 255, 0));
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, a;
                    if (beam) a = 0f;
                    else if (rect) a = Mathf.Clamp01((1f - Mathf.Abs(u)) * 4f) * Mathf.Clamp01((1f - Mathf.Abs(v)) * 4f);
                    else a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 1.6f);
                    if (beam) a = Mathf.Clamp01((v + 1f) * 0.5f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 1.3f);
                    c.Set(x, y, new Color32(255, 255, 255, (byte)(a * 255f)));
                }
            return c.ToTexture(FilterMode.Bilinear, TextureWrapMode.Clamp, false);
        }
    }
}
