using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// Procedural sprite factory for the chunky UI look: 9-sliced rounded panels / "3D" buttons / pills
    /// (white-based so <c>Image.color</c> tints them), circles, glows and a set of icons drawn from
    /// signed-distance shapes. Everything is generated once at first use and cached - no art files needed,
    /// so the look survives builds and re-skinning is a code change. Presentation only.
    /// </summary>
    public static class UiSprites
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        // ------------------------------------------------------------------ shared 9-slice sprites
        /// <summary>Rounded panel: dark outline, bright rim, soft gradient fill. Tint with a mid colour.</summary>
        public static Sprite Panel => Get("panel", () => RoundBox(96, 28, 3f, 4f, bevel: false, button: false));
        /// <summary>Raised "3D" button: gradient, top highlight, dark bottom edge.</summary>
        public static Sprite Button => Get("button", () => RoundBox(96, 28, 3f, 10f, bevel: true, button: true));
        /// <summary>Small rounded rect with outline only slightly shaded (chips, slots).</summary>
        public static Sprite Chip => Get("chip", () => RoundBox(64, 20, 2.5f, 3f, bevel: true, button: false));
        /// <summary>Fully rounded capsule (bars, badges) with outline.</summary>
        public static Sprite Pill => Get("pill", () => RoundBox(64, 32, 2.5f, 3f, bevel: true, button: false));
        /// <summary>Plain white rounded rect, no decoration (masks, fills, overlays).</summary>
        public static Sprite Plain => Get("plain", () => RoundBox(64, 24, 0f, 0f, bevel: false, button: false, plain: true));
        /// <summary>Fully rounded plain capsule used as bar mask.</summary>
        public static Sprite PlainPill => Get("plainpill", () => RoundBox(64, 32, 0f, 0f, bevel: false, button: false, plain: true));
        /// <summary>Thin neon edge ring with a faint inner glow (white, tint it); overlay on panels/chips for the bright edge line.</summary>
        public static Sprite Edge => Get("edge", () => MakeRing(96, 28, 2f));
        /// <summary>Same ring for capsules (chips, bars).</summary>
        public static Sprite EdgePill => Get("edgepill", () => MakeRing(64, 32, 1.6f));
        /// <summary>Radial soft haze (not sliced, stretches to an ellipse): background atmosphere.</summary>
        public static Sprite Haze => Get("haze", MakeHaze);
        /// <summary>Soft glow halo (9-sliced).</summary>
        public static Sprite Glow => Get("glow", MakeGlow);
        /// <summary>Gradient fill for bars: bright top, darker bottom, top specular line.</summary>
        public static Sprite BarFill => Get("barfill", MakeBarFill);
        public static Sprite Circle => Get("circle", () => MakeCircle(128, 0f, false));
        /// <summary>Circle with dark outline and bright rim (badges, ability slots).</summary>
        public static Sprite Badge => Get("badge", () => MakeCircle(128, 5f, true));
        public static Sprite White => Get("white", () => { var t = NewTex(4, 4); Fill(t, Color.white); return Make(t, Vector4.zero, "white"); });

        static Sprite Get(string key, Func<Sprite> make)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            s = make(); Cache[key] = s; return s;
        }

        static Texture2D NewTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            return t;
        }

        static void Fill(Texture2D t, Color c)
        {
            var px = new Color[t.width * t.height];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            t.SetPixels(px); t.Apply(false, false);
        }

        static Sprite Make(Texture2D t, Vector4 border, string name)
        {
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s.name = name; s.hideFlags = HideFlags.HideAndDontSave; return s;
        }

        static float SdRoundBox(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x - cx) - (hw - r), qy = Mathf.Abs(y - cy) - (hh - r);
            float ox = Mathf.Max(qx, 0), oy = Mathf.Max(qy, 0);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        static float Cov(float d) => Mathf.Clamp01(0.5f - d);          // anti-aliased coverage from distance

        static Color Over(Color under, Color over)
        {
            float a = over.a + under.a * (1 - over.a);
            if (a <= 0.0001f) return new Color(0, 0, 0, 0);
            var rgb = (new Vector3(over.r, over.g, over.b) * over.a + new Vector3(under.r, under.g, under.b) * under.a * (1 - over.a)) / a;
            return new Color(rgb.x, rgb.y, rgb.z, a);
        }

        /// <summary>Rounded square texture <paramref name="size"/>^2, corner radius r, outline px, bottom-edge px.</summary>
        static Sprite RoundBox(int size, float r, float outline, float edge, bool bevel, bool button, bool plain = false)
        {
            var t = NewTex(size, size);
            float h = size * 0.5f;
            var px = new Color[size * size];
            for (int yi = 0; yi < size; yi++)
                for (int xi = 0; xi < size; xi++)
                {
                    float x = xi + 0.5f, y = yi + 0.5f;           // y = 0 at the bottom of the texture
                    float dOut = SdRoundBox(x, y, h, h, h, h, r);
                    if (plain) { px[yi * size + xi] = new Color(1, 1, 1, Cov(dOut)); continue; }
                    Color c = new Color(0, 0, 0, 0);
                    // dark outline silhouette (also the dark bottom edge of a button)
                    float a0 = Cov(dOut);
                    c = Over(c, new Color(0.02f, 0.02f, 0.04f, a0));
                    // body: shifted up by 'edge' when it is a button, inset by 'outline'
                    float dBody = SdRoundBox(x, y, h, h + edge * 0.5f + outline * 0.25f, h - outline, h - edge * 0.5f - outline * 0.75f, Mathf.Max(2f, r - outline));
                    if (button)
                    {
                        // lower lip (the "3D" thickness): mid-dark tint of the body colour
                        float dLip = SdRoundBox(x, y, h, h, h - outline, h - outline, Mathf.Max(2f, r - outline));
                        c = Over(c, new Color(0.58f, 0.58f, 0.62f, Cov(dLip)));
                    }
                    float aBody = Cov(dBody);
                    float ty = Mathf.Clamp01((y - edge) / (size - edge));       // 0 bottom .. 1 top of body
                    float shade = plain ? 1f : Mathf.Lerp(button ? 0.80f : 0.62f, 1f, ty);
                    c = Over(c, new Color(shade, shade, shade, aBody));
                    if (bevel || button || !plain)
                    {
                        // inner highlight: bright arc just inside the top rim
                        float inner = -dBody;                                     // >0 inside
                        float hl = Mathf.Clamp01(1f - Mathf.Abs(inner - 3.2f) / 1.6f) * Mathf.Clamp01((ty - 0.45f) * 3f) * (button ? 0.55f : 0.35f);
                        c = Over(c, new Color(1, 1, 1, hl * aBody));
                        // glossy upper half sheen
                        if (button)
                        {
                            float gloss = Mathf.Clamp01((ty - 0.55f) * 2.2f) * 0.18f * Mathf.Clamp01(inner / 4f);
                            c = Over(c, new Color(1, 1, 1, gloss * aBody));
                        }
                    }
                    px[yi * size + xi] = c;
                }
            t.SetPixels(px); t.Apply(false, false);
            float b = Mathf.Ceil(r) + 2f;
            return Make(t, new Vector4(b, b, b, b), button ? "ui_button" : "ui_round");
        }

        static Sprite MakeRing(int size, float r, float width)
        {
            var t = NewTex(size, size); var px = new Color[size * size]; float h = size * 0.5f;
            for (int yi = 0; yi < size; yi++)
                for (int xi = 0; xi < size; xi++)
                {
                    float d = SdRoundBox(xi + 0.5f, yi + 0.5f, h, h, h - 1f, h - 1f, r);
                    float a = Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + width + 0.5f);
                    if (d < -width) a = Mathf.Max(a, 0.2f * Mathf.Exp((d + width) / 5f) * Mathf.Clamp01(0.5f - d));
                    px[yi * size + xi] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px); t.Apply(false, false);
            float b = Mathf.Ceil(r) + 2f;
            return Make(t, new Vector4(b, b, b, b), "ui_edge");
        }

        static Sprite MakeHaze()
        {
            int size = 128; var t = NewTex(size, size); var px = new Color[size * size]; float h = size * 0.5f;
            for (int yi = 0; yi < size; yi++)
                for (int xi = 0; xi < size; xi++)
                {
                    float d = Mathf.Sqrt((xi + 0.5f - h) * (xi + 0.5f - h) + (yi + 0.5f - h) * (yi + 0.5f - h)) / h;
                    float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                    px[yi * size + xi] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px); t.Apply(false, false);
            return Make(t, Vector4.zero, "ui_haze");
        }

        static Sprite MakeGlow()
        {
            int size = 128; var t = NewTex(size, size); var px = new Color[size * size]; float h = size * 0.5f;
            for (int yi = 0; yi < size; yi++)
                for (int xi = 0; xi < size; xi++)
                {
                    float d = SdRoundBox(xi + 0.5f, yi + 0.5f, h, h, h * 0.08f, h * 0.08f, h * 0.06f);
                    float a = Mathf.Clamp01(1f - d / (h * 0.92f)); a = a * a;
                    px[yi * size + xi] = new Color(1, 1, 1, d < 0 ? 1f : a);
                }
            t.SetPixels(px); t.Apply(false, false);
            return Make(t, new Vector4(60, 60, 60, 60), "ui_glow");
        }

        static Sprite MakeBarFill()
        {
            int w = 8, hgt = 64; var t = NewTex(w, hgt); var px = new Color[w * hgt];
            for (int yi = 0; yi < hgt; yi++)
            {
                float ty = yi / (float)(hgt - 1);
                float s = Mathf.Lerp(0.72f, 1.05f, ty);
                float spec = Mathf.Clamp01(1f - Mathf.Abs(ty - 0.78f) / 0.07f) * 0.28f;
                for (int xi = 0; xi < w; xi++) px[yi * w + xi] = new Color(Mathf.Min(1, s + spec), Mathf.Min(1, s + spec), Mathf.Min(1, s + spec), 1);
            }
            t.SetPixels(px); t.Apply(false, false);
            return Make(t, Vector4.zero, "ui_barfill");
        }

        static Sprite MakeCircle(int size, float outline, bool badge)
        {
            var t = NewTex(size, size); var px = new Color[size * size]; float h = size * 0.5f; float R = h - 1f;
            float sc = size / 64f;
            for (int yi = 0; yi < size; yi++)
                for (int xi = 0; xi < size; xi++)
                {
                    float x = xi + 0.5f - h, y = yi + 0.5f - h;
                    float d = Mathf.Sqrt(x * x + y * y) - R;
                    Color c;
                    if (!badge) c = new Color(1, 1, 1, Cov(d));
                    else
                    {
                        c = new Color(0.02f, 0.02f, 0.04f, Cov(d));
                        float o = outline * sc;
                        float dIn = Mathf.Sqrt(x * x + y * y) - (R - o);
                        float ty = Mathf.Clamp01((y + R) / (2 * R));
                        float shade = Mathf.Lerp(0.62f, 1f, ty);
                        c = Over(c, new Color(shade, shade, shade, Cov(dIn)));
                        float hl = Mathf.Clamp01(1f - Mathf.Abs(-dIn - 3f * sc) / (1.6f * sc)) * Mathf.Clamp01((ty - 0.5f) * 3f) * 0.4f;
                        c = Over(c, new Color(1, 1, 1, hl * Cov(dIn)));
                    }
                    px[yi * size + xi] = c;
                }
            t.SetPixels(px); t.Apply(false, false);
            return Make(t, Vector4.zero, badge ? "ui_badge" : "ui_circle");
        }

        // ------------------------------------------------------------------ icons
        /// <summary>Icon names: heart coin star bolt shield sword skull gear note flame drop chevrons bat cloud speaker eye burst pistol check moon wave.</summary>
        public static Sprite Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) name = "star";
            return Get("icon_" + name, () => MakeIcon(name));
        }

        struct Shape { public Func<float, float, float> Sdf; public Color Top, Bottom; public bool Outline; }

        static Shape S(Func<float, float, float> f, Color top, Color bottom, bool outline = false) => new Shape { Sdf = f, Top = top, Bottom = bottom, Outline = outline };
        static Color C(float r, float g, float b) => new Color(r, g, b, 1);

        static float Circ(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
        static float Box(float x, float y, float cx, float cy, float hw, float hh, float r = 0f) => SdRoundBox(x, y, cx, cy, hw, hh, Mathf.Min(r, Mathf.Min(hw, hh)));
        static float Seg(float x, float y, float ax, float ay, float bx, float by, float rad)
        {
            float px = x - ax, py = y - ay, bax = bx - ax, bay = by - ay;
            float hh = Mathf.Clamp01((px * bax + py * bay) / (bax * bax + bay * bay));
            float dx = px - bax * hh, dy = py - bay * hh; return Mathf.Sqrt(dx * dx + dy * dy) - rad;
        }
        static float Poly(float x, float y, float[] v)
        {
            int n = v.Length / 2; float dmin = float.MaxValue; bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = v[i * 2], yi = v[i * 2 + 1], xj = v[j * 2], yj = v[j * 2 + 1];
                float ex = xj - xi, ey = yj - yi, wx = x - xi, wy = y - yi;
                float hh = Mathf.Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
                float bx = wx - ex * hh, by = wy - ey * hh; dmin = Mathf.Min(dmin, bx * bx + by * by);
                if (((yi > y) != (yj > y)) && (x < (xj - xi) * (y - yi) / (yj - yi) + xi)) inside = !inside;
            }
            float d = Mathf.Sqrt(dmin); return inside ? -d : d;
        }
        static float StarPoly(float x, float y, int pts, float ro, float ri, float rot = 0f)
        {
            var v = new float[pts * 4];
            for (int i = 0; i < pts * 2; i++)
            {
                float a = Mathf.PI * i / pts + Mathf.PI * 0.5f + rot; float r = (i & 1) == 0 ? ro : ri;
                v[i * 2] = Mathf.Cos(a) * r; v[i * 2 + 1] = Mathf.Sin(a) * r;
            }
            return Poly(x, y, v);
        }
        static float HeartSd(float px, float py)
        {
            float x = Mathf.Abs(px) * 0.58f, y = (py + 0.80f) * 0.58f;
            float d;
            if (y + x > 1f) d = Mathf.Sqrt((x - 0.25f) * (x - 0.25f) + (y - 0.75f) * (y - 0.75f)) - 0.35355f;
            else
            {
                float a = x * x + (y - 1f) * (y - 1f);
                float m = 0.5f * Mathf.Max(x + y, 0f); float b = (x - m) * (x - m) + (y - m) * (y - m);
                d = Mathf.Sqrt(Mathf.Min(a, b)) * Mathf.Sign(x - y);
            }
            return d / 0.58f;
        }

        static Shape[] IconShapes(string n)
        {
            var dark = C(0.12f, 0.07f, 0.2f);
            switch (n)
            {
                case "heart": return new[] { S(HeartSd, C(1f, 0.45f, 0.5f), C(0.88f, 0.12f, 0.22f), true), S((x, y) => Circ(x, y, -0.42f, 0.38f, 0.14f), C(1, 0.85f, 0.88f), C(1, 0.75f, 0.8f)) };
                case "coin": return new[] { S((x, y) => Circ(x, y, 0, 0, 0.88f), C(1f, 0.9f, 0.35f), C(0.95f, 0.62f, 0.1f), true),
                    S((x, y) => Mathf.Abs(Circ(x, y, 0, 0, 0.6f)) - 0.07f, C(0.9f, 0.55f, 0.08f), C(0.8f, 0.42f, 0.05f)),
                    S((x, y) => StarPoly(x, y, 5, 0.38f, 0.17f), C(1f, 0.98f, 0.7f), C(1f, 0.85f, 0.3f)) };
                case "star": return new[] { S((x, y) => StarPoly(x, y, 5, 0.98f, 0.45f) - 0.04f, C(1f, 0.95f, 0.45f), C(1f, 0.65f, 0.1f), true) };
                case "bolt": return new[] { S((x, y) => Poly(x, y, new[] { 0.15f, 1f, -0.6f, 0.0f, -0.05f, 0.0f, -0.25f, -1f, 0.65f, 0.12f, 0.05f, 0.12f }) - 0.02f, C(1f, 0.95f, 0.4f), C(1f, 0.6f, 0.05f), true) };
                case "shield": return new[] { S((x, y) => Poly(x, y, new[] { -0.8f, 0.8f, 0.8f, 0.8f, 0.8f, 0.05f, 0f, -0.98f, -0.8f, 0.05f }) - 0.06f, C(0.55f, 0.75f, 1f), C(0.2f, 0.4f, 0.9f), true),
                    S((x, y) => Poly(x, y, new[] { -0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.05f, 0f, -0.62f, -0.5f, 0.05f }), C(0.85f, 0.93f, 1f), C(0.5f, 0.7f, 1f)) };
                case "sword": return new[] { S((x, y) => Mathf.Min(Seg(x, y, -0.62f, -0.62f, 0.62f, 0.62f, 0.17f), Mathf.Min(Seg(x, y, -0.5f, 0.1f, 0.1f, -0.5f, 0.14f), Seg(x, y, -0.78f, -0.78f, -0.5f, -0.5f, 0.2f))), C(0.9f, 0.95f, 1f), C(0.55f, 0.65f, 0.85f), true),
                    S((x, y) => Seg(x, y, -0.7f, -0.7f, -0.45f, -0.45f, 0.14f), C(0.75f, 0.45f, 0.2f), C(0.55f, 0.3f, 0.1f)) };
                case "skull": return new[] { S((x, y) => Mathf.Min(Circ(x, y, 0, 0.18f, 0.72f), Box(x, y, 0, -0.55f, 0.38f, 0.3f, 0.12f)), C(0.98f, 0.97f, 1f), C(0.72f, 0.7f, 0.82f), true),
                    S((x, y) => Mathf.Min(Circ(x, y, -0.3f, 0.12f, 0.2f), Circ(x, y, 0.3f, 0.12f, 0.2f)), dark, dark),
                    S((x, y) => Poly(x, y, new[] { 0f, -0.1f, -0.1f, -0.28f, 0.1f, -0.28f }), dark, dark) };
                case "gear": return new[] { S((x, y) => { float d = Circ(x, y, 0, 0, 0.62f); float a = Mathf.Atan2(y, x); float r = Mathf.Sqrt(x * x + y * y); float teeth = 0.86f - 0.14f * Mathf.Clamp01(Mathf.Abs(Mathf.Sin(a * 4f)) * 3f - 0.9f); return Mathf.Min(d, r - teeth); }, C(0.8f, 0.85f, 0.95f), C(0.45f, 0.5f, 0.65f), true),
                    S((x, y) => Circ(x, y, 0, 0, 0.28f), dark, dark) };
                case "note": return new[] { S((x, y) => Mathf.Min(Mathf.Min(Circ(x, y, -0.35f, -0.55f, 0.3f), Box(x, y, -0.07f, 0.1f, 0.1f, 0.7f)), Poly(x, y, new[] { -0.0f, 0.8f, 0.7f, 0.5f, 0.7f, 0.15f, 0f, 0.4f })), C(0.85f, 0.6f, 1f), C(0.55f, 0.25f, 0.95f), true) };
                case "flame": return new[] { S((x, y) => Mathf.Min(Circ(x, y, 0, -0.3f, 0.6f), Poly(x, y, new[] { 0f, 1f, 0.55f, 0.1f, -0.55f, 0.1f })) , C(1f, 0.75f, 0.2f), C(0.95f, 0.25f, 0.1f), true),
                    S((x, y) => Mathf.Min(Circ(x, y, 0, -0.42f, 0.34f), Poly(x, y, new[] { 0f, 0.3f, 0.3f, -0.3f, -0.3f, -0.3f })), C(1f, 0.98f, 0.6f), C(1f, 0.85f, 0.3f)) };
                case "drop": return new[] { S((x, y) => Mathf.Min(Circ(x, y, 0, -0.3f, 0.6f), Poly(x, y, new[] { 0f, 0.95f, 0.55f, -0.05f, -0.55f, -0.05f })), C(0.55f, 0.9f, 1f), C(0.15f, 0.5f, 0.95f), true),
                    S((x, y) => Circ(x, y, -0.25f, -0.2f, 0.12f), C(1, 1, 1), C(0.9f, 0.97f, 1f)) };
                case "chevrons": return new[] { S((x, y) => Mathf.Min(Mathf.Min(Seg(x, y, -0.65f, 0.6f, -0.05f, 0f, 0.14f), Seg(x, y, -0.05f, 0f, -0.65f, -0.6f, 0.14f)), Mathf.Min(Seg(x, y, 0.05f, 0.6f, 0.65f, 0f, 0.14f), Seg(x, y, 0.65f, 0f, 0.05f, -0.6f, 0.14f))), C(0.7f, 1f, 0.9f), C(0.2f, 0.8f, 0.55f), true) };
                case "bat": return new[] { S((x, y) => Mathf.Min(Mathf.Min(Circ(x, y, 0, 0, 0.3f), Poly(x, y, new[] { -0.2f, 0.2f, -0.95f, 0.55f, -0.8f, -0.1f, -0.55f, -0.35f, -0.3f, -0.1f })), Mathf.Min(Poly(x, y, new[] { 0.2f, 0.2f, 0.95f, 0.55f, 0.8f, -0.1f, 0.55f, -0.35f, 0.3f, -0.1f }), Poly(x, y, new[] { -0.28f, 0.2f, -0.2f, 0.62f, -0.05f, 0.28f, 0.05f, 0.28f, 0.2f, 0.62f, 0.28f, 0.2f }))), C(0.62f, 0.45f, 0.85f), C(0.3f, 0.18f, 0.55f), true),
                    S((x, y) => Mathf.Min(Circ(x, y, -0.12f, 0.05f, 0.07f), Circ(x, y, 0.12f, 0.05f, 0.07f)), C(1f, 0.9f, 0.3f), C(1f, 0.6f, 0.2f)) };
                case "cloud": return new[] { S((x, y) => Mathf.Min(Mathf.Min(Circ(x, y, -0.4f, -0.1f, 0.38f), Circ(x, y, 0.1f, 0.18f, 0.5f)), Mathf.Min(Circ(x, y, 0.5f, -0.1f, 0.36f), Box(x, y, 0.05f, -0.28f, 0.7f, 0.2f, 0.2f))), C(0.92f, 0.88f, 1f), C(0.6f, 0.55f, 0.85f), true) };
                case "speaker": return new[] { S((x, y) => Mathf.Min(Box(x, y, -0.5f, 0f, 0.25f, 0.3f), Poly(x, y, new[] { -0.3f, 0.3f, 0.2f, 0.75f, 0.2f, -0.75f, -0.3f, -0.3f })), C(0.85f, 0.88f, 0.95f), C(0.5f, 0.55f, 0.72f), true),
                    S((x, y) => Mathf.Min(Mathf.Abs(Circ(x, y, 0.2f, 0f, 0.45f)) - 0.07f, Mathf.Abs(Circ(x, y, 0.2f, 0f, 0.75f)) - 0.07f) + (x < 0.25f ? 2f : 0f), C(1f, 0.6f, 0.85f), C(0.9f, 0.3f, 0.65f)) };
                case "eye": return new[] { S((x, y) => Mathf.Max(Circ(x, y - 0.9f, 0, 0, 1.45f), Circ(x, y + 0.9f, 0, 0, 1.45f)), C(1f, 1f, 1f), C(0.85f, 0.85f, 0.95f), true),
                    S((x, y) => Circ(x, y, 0, 0, 0.38f), C(0.85f, 0.45f, 1f), C(0.5f, 0.15f, 0.8f)), S((x, y) => Circ(x, y, 0, 0, 0.16f), dark, dark) };
                case "burst": return new[] { S((x, y) => StarPoly(x, y, 8, 0.98f, 0.55f), C(1f, 0.55f, 0.6f), C(0.9f, 0.1f, 0.3f), true), S((x, y) => Circ(x, y, 0, 0, 0.35f), C(1f, 0.95f, 0.7f), C(1f, 0.8f, 0.3f)) };
                case "pistol": return new[] { S((x, y) => Mathf.Min(Box(x, y, 0.05f, 0.3f, 0.78f, 0.24f, 0.08f), Box(x, y, -0.35f, -0.25f, 0.2f, 0.45f, 0.08f)), C(0.75f, 0.78f, 0.88f), C(0.38f, 0.4f, 0.55f), true) };
                case "check": return new[] { S((x, y) => Mathf.Min(Seg(x, y, -0.6f, 0f, -0.2f, -0.45f, 0.2f), Seg(x, y, -0.2f, -0.45f, 0.65f, 0.55f, 0.2f)), C(0.6f, 1f, 0.6f), C(0.15f, 0.75f, 0.3f), true) };
                case "moon": return new[] { S((x, y) => Mathf.Max(Circ(x, y, 0, 0, 0.9f), -Circ(x, y, 0.45f, 0.25f, 0.75f)), C(0.8f, 0.85f, 1f), C(0.45f, 0.5f, 0.9f), true) };
                case "wave": return new[] { S((x, y) => Mathf.Abs(y - Mathf.Sin(x * 3.2f) * 0.35f) - 0.17f + Mathf.Max(0, Mathf.Abs(x) - 0.85f) * 3f, C(0.6f, 0.95f, 1f), C(0.2f, 0.65f, 0.95f), true) };
                default: return IconShapes("star");
            }
        }

        static Sprite MakeIcon(string name)
        {
            const int size = 96;
            var shapes = IconShapes(name);
            var t = NewTex(size, size); var px = new Color[size * size];
            float scale = 2f / size;                 // pixel -> [-1,1]
            const float outlineW = 0.085f;
            for (int yi = 0; yi < size; yi++)
                for (int xi = 0; xi < size; xi++)
                {
                    float x = ((xi + 0.5f) * scale - 1f) * 1.08f, y = ((yi + 0.5f) * scale - 1f) * 1.08f;
                    float px1 = scale * 1.08f;
                    Color c = new Color(0, 0, 0, 0);
                    // outline: dilated union of all outlined shapes
                    float dmin = float.MaxValue;
                    foreach (var s in shapes) if (s.Outline) dmin = Mathf.Min(dmin, s.Sdf(x, y));
                    if (dmin < float.MaxValue) c = new Color(0.10f, 0.06f, 0.20f, Mathf.Clamp01(0.5f - (dmin - outlineW) / px1));
                    foreach (var s in shapes)
                    {
                        float d = s.Sdf(x, y); float cov = Mathf.Clamp01(0.5f - d / px1);
                        if (cov <= 0) continue;
                        float ty = Mathf.Clamp01((y + 1f) * 0.5f);
                        var col = Color.Lerp(s.Bottom, s.Top, ty);
                        if (s.Outline) { float hl = Mathf.Clamp01(1f - Mathf.Abs(-d - 0.1f) / 0.06f) * Mathf.Clamp01((ty - 0.5f) * 2.5f) * 0.35f; col = Color.Lerp(col, Color.white, hl); }
                        col.a = cov; c = Over(c, col);
                    }
                    px[yi * size + xi] = c;
                }
            t.SetPixels(px); t.Apply(false, false);
            return Make(t, Vector4.zero, "ui_icon_" + name);
        }

        // ------------------------------------------------------------------ icon lookups
        /// <summary>Icon for a stat key (shop cards, upgrade cards, pause sheet).</summary>
        public static string StatIcon(string stat)
        {
            if (string.IsNullOrEmpty(stat)) return "star";
            switch (stat)
            {
                case "maxHp": case "regen": case "lifesteal": return "heart";
                case "armor": case "dodge": return "shield";
                case "atkSpeed": case "speed": return "bolt";
                case "dashCdPct": case "dashDist": return "chevrons";
                case "luck": return "star";
                case "interest": return "coin";
                case "bossDmg": return "skull";
                case "elemPct": return "flame";
                case "magnet": return "gear";
                case "range": return "eye";
                case "knock": return "wave";
            }
            if (stat.StartsWith("ult")) return "burst";
            if (stat.Contains("mg") || stat.Contains("Dmg") || stat == "crit") return "sword";
            return "star";
        }

        public static string AbilityIcon(string id)
        {
            switch (id)
            {
                case "dash": return "chevrons"; case "bats": return "bat"; case "mist": return "cloud"; case "surf": return "wave";
                case "subwoofer": return "speaker"; case "hypnose": return "eye"; case "ult": return "burst";
            }
            return "star";
        }

        /// <summary>Icon + accent colour for a wave modifier localisation key.</summary>
        public static (string icon, Color color) ModifierStyle(string key)
        {
            switch (key)
            {
                case "mod.hp_up": return ("heart", new Color(0.95f, 0.3f, 0.4f));
                case "mod.dmg_up": return ("sword", new Color(1f, 0.55f, 0.2f));
                case "mod.speed_up": return ("bolt", new Color(1f, 0.85f, 0.2f));
                case "mod.elites": case "mod.elites_more": return ("skull", new Color(0.75f, 0.4f, 1f));
                case "mod.traits": case "mod.traits_more": return ("star", new Color(0.3f, 0.8f, 1f));
                case "mod.endless": return ("burst", new Color(1f, 0.35f, 0.5f));
                case "mod.blackout": return ("moon", new Color(0.45f, 0.5f, 0.95f));
                case "mod.rush": return ("chevrons", new Color(0.3f, 0.9f, 0.55f));
                case "mod.tankwave": return ("shield", new Color(0.4f, 0.65f, 1f));
                case "mod.glowparty": return ("drop", new Color(0.4f, 1f, 0.7f));
            }
            if (key.StartsWith("event.")) return ModifierStyle("mod." + key.Substring(6));
            if (key.StartsWith("mod.unlock.")) return ("skull", new Color(0.75f, 0.4f, 1f));
            return ("star", new Color(0.7f, 0.7f, 0.8f));
        }
    }
}
