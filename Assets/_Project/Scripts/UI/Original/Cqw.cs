using AfterHour.Art;
using AfterHour.Art.Original;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// The CSS unit of the original UI: 1 cqw = 1 % of the width of the letterboxed 16:9 game box. All UI is built
    /// in a fixed 1920x1080 design space (1 cqw = 19.2 units) below <see cref="CqwRoot"/>, which scales that space
    /// onto the real game rect every frame. So "font-size: 1.5cqw" is simply <c>Cqw.U(1.5f)</c> everywhere.
    /// </summary>
    public static class Cqw
    {
        public const float DesignWidth = 1920f, DesignHeight = 1080f;
        /// <summary>Design units per cqw.</summary>
        public const float Unit = DesignWidth / 100f;
        public static float U(float cqw) => cqw * Unit;
        /// <summary>CSS border width as the browser paints it: whole device pixels, rounded down, at least 1 (0.15cqw = 2.88 px is drawn 2 px wide).</summary>
        public static float Bw(float cqw) => cqw <= 0f ? 0f : Mathf.Max(1f, Mathf.Floor(cqw * Unit + 0.001f)) / Unit;
    }

    /// <summary>
    /// The root RectTransform of the whole UI: it sits exactly on <see cref="CameraRig.GameRect"/> (screen pixels →
    /// canvas units) and scales the 1920x1080 design space onto it, so everything below behaves like the children of
    /// the original's <c>#game</c> container (container-type: size). Updated every frame (window resize, fullscreen).
    /// </summary>
    public sealed class CqwRoot : MonoBehaviour
    {
        public CameraRig Rig;
        public Canvas Canvas;
        RectTransform _rt;
        Rect _last;
        Vector2Int _lastScreen;

        /// <summary>The game box on screen in pixels (bottom-left origin), also while no rig is attached.</summary>
        public Rect GameRect
        {
            get
            {
                if (Rig != null && Rig.GameRect.width > 1f) return Rig.GameRect;
                float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
                float s = Mathf.Min(sw / Cqw.DesignWidth, sh / Cqw.DesignHeight);
                float w = Cqw.DesignWidth * s, h = Cqw.DesignHeight * s;
                return new Rect((sw - w) * 0.5f, (sh - h) * 0.5f, w, h);
            }
        }

        void Awake() { _rt = (RectTransform)transform; }

        void LateUpdate() { Apply(); }

        public void Apply()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            var r = GameRect;
            if (r == _last && _lastScreen.x == Screen.width && _lastScreen.y == Screen.height) return;
            _last = r; _lastScreen = new Vector2Int(Screen.width, Screen.height);
            float cs = Canvas != null && Canvas.scaleFactor > 0 ? Canvas.scaleFactor : 1f;
            _rt.anchorMin = _rt.anchorMax = Vector2.zero; _rt.pivot = Vector2.zero;
            _rt.sizeDelta = new Vector2(Cqw.DesignWidth, Cqw.DesignHeight);
            _rt.anchoredPosition = r.position / cs;
            float scale = r.width / cs / Cqw.DesignWidth;
            _rt.localScale = new Vector3(scale, scale, 1f);
        }
    }

    /// <summary>Colours of the original CSS (L7-166 of After_Hour.html).</summary>
    public static class OrigColors
    {
        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h.StartsWith("#") ? h : "#" + h, out var c); return c; }
        public static readonly Color Page = Hex("0d0d10"), Text = Hex("e8e6ea"), Dim = Hex("c9c6cd"), Muted = Hex("8a8890"),
            Red = Hex("e61e30"), RedLight = Hex("ff5a68"), RedDark = Hex("8c0c1a"), Blue = Hex("5aa0ff"), Green = Hex("28e66e"),
            Yellow = Hex("ffd628"), Panel = Hex("17161b"), Track = Hex("26252b"), Edge = Hex("3a3940"), Hover = Hex("24232a"),
            Bad = Hex("ff4050"), Boss = Hex("7fd8ff"), Muschel = Hex("b05cff"), HpFill = Hex("c4cad6"), Backdrop = new Color32(13, 13, 16, 209),
            PanelBg = new Color32(13, 13, 16, 217), BoxBg = new Color32(23, 22, 27, 230), Black = Color.black, White = Color.white;
        public static readonly Color[] Rarity = { Hex("a3a3ab"), Hex("28e66e"), Hex("3c8cff"), Hex("b05cff"), Hex("ff3040") };
        public static Color RarityColor(int tier) => Rarity[Mathf.Clamp(tier, 0, 4)];
    }

    /// <summary>Procedurally drawn UI sprites (rounded box, circle, gear, gradient) so no art files are needed.</summary>
    public static class OrigSprites
    {
        static Sprite _round, _circle, _gear, _bossGrad;

        static Texture2D Tex(int w, int h, TextureWrapMode wrap = TextureWrapMode.Clamp, FilterMode f = FilterMode.Bilinear)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = f, hideFlags = HideFlags.HideAndDontSave };
            return t;
        }

        static readonly System.Collections.Generic.Dictionary<int, Sprite> _dash = new System.Collections.Generic.Dictionary<int, Sprite>();

        /// <summary>One period (3 x width) of a dashed border edge: 2 x width opaque, 1 x width clear. 1 texel = 1 design unit (ppu 100 = canvas reference).</summary>
        public static Sprite Dash(bool horizontal, int width)
        {
            width = Mathf.Max(1, width);
            int key = width * 2 + (horizontal ? 1 : 0);
            if (_dash.TryGetValue(key, out var sp)) return sp;
            int n = 3 * width;
            var t = Tex(horizontal ? n : 1, horizontal ? 1 : n, TextureWrapMode.Repeat, FilterMode.Point);
            for (int i = 0; i < n; i++) t.SetPixel(horizontal ? i : 0, horizontal ? 0 : i, new Color(1, 1, 1, i < 2 * width ? 1f : 0f));
            t.Apply();
            sp = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _dash[key] = sp;
            return sp;
        }

        /// <summary>9-sliced rounded square (radius 4 px of 16) for checkboxes.</summary>
        public static Sprite RoundBox
        {
            get
            {
                if (_round != null) return _round;
                const int n = 16; const float r = 4.5f;
                var t = Tex(n, n);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Max(r - (x + 0.5f), (x + 0.5f) - (n - r))), dy = Mathf.Max(0, Mathf.Max(r - (y + 0.5f), (y + 0.5f) - (n - r)));
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f)));
                    }
                t.Apply();
                _round = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(5, 5, 5, 5));
                return _round;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (_circle != null) return _circle;
                const int n = 64; var t = Tex(n, n);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                        t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(n / 2f - d)));
                    }
                t.Apply();
                _circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                return _circle;
            }
        }

        // outline of the Feather "settings" gear path (viewBox 24, 200 points sampled from the original SVG with getPointAtLength, closed)
        static readonly float[] GearPath =
        {
            19.4f, 15f, 19.28f, 15.4f, 19.27f, 15.81f, 19.35f, 16.22f, 19.54f, 16.59f, 19.81f, 16.9f, 20.07f, 17.23f, 20.25f, 17.6f, 20.36f, 18.01f, 20.37f, 18.42f,
            20.3f, 18.83f, 20.15f, 19.22f, 19.92f, 19.57f, 19.63f, 19.86f, 19.28f, 20.08f, 18.89f, 20.23f, 18.48f, 20.29f, 18.06f, 20.27f, 17.66f, 20.17f, 17.29f, 19.98f,
            16.97f, 19.72f, 16.65f, 19.45f, 16.27f, 19.27f, 15.87f, 19.18f, 15.45f, 19.21f, 15.06f, 19.33f, 14.7f, 19.55f, 14.41f, 19.84f, 14.21f, 20.21f, 14.1f, 20.61f,
            14.08f, 21.02f, 14.03f, 21.43f, 13.9f, 21.83f, 13.69f, 22.19f, 13.41f, 22.49f, 13.07f, 22.74f, 12.69f, 22.9f, 12.28f, 22.99f, 11.87f, 22.99f, 11.46f, 22.9f,
            11.08f, 22.73f, 10.75f, 22.49f, 10.47f, 22.18f, 10.26f, 21.82f, 10.13f, 21.43f, 10.08f, 21.01f, 10.04f, 20.6f, 9.91f, 20.21f, 9.67f, 19.86f, 9.36f, 19.59f,
            8.99f, 19.4f, 8.6f, 19.28f, 8.18f, 19.27f, 7.77f, 19.36f, 7.4f, 19.55f, 7.09f, 19.82f, 6.76f, 20.07f, 6.39f, 20.26f, 5.99f, 20.36f, 5.57f, 20.37f,
            5.16f, 20.3f, 4.77f, 20.15f, 4.43f, 19.92f, 4.14f, 19.62f, 3.91f, 19.27f, 3.77f, 18.88f, 3.71f, 18.47f, 3.73f, 18.05f, 3.84f, 17.65f, 4.03f, 17.28f,
            4.29f, 16.96f, 4.56f, 16.65f, 4.75f, 16.28f, 4.84f, 15.87f, 4.82f, 15.45f, 4.71f, 15.06f, 4.51f, 14.69f, 4.22f, 14.39f, 3.88f, 14.16f, 3.48f, 14.03f,
            3.07f, 14f, 2.65f, 13.97f, 2.25f, 13.86f, 1.89f, 13.66f, 1.57f, 13.39f, 1.31f, 13.07f, 1.12f, 12.7f, 1.02f, 12.29f, 1f, 11.88f, 1.07f, 11.47f,
            1.22f, 11.08f, 1.45f, 10.73f, 1.75f, 10.44f, 2.1f, 10.21f, 2.49f, 10.07f, 2.9f, 10f, 3.31f, 9.98f, 3.71f, 9.87f, 4.07f, 9.67f, 4.37f, 9.38f,
            4.59f, 9.03f, 4.71f, 8.63f, 4.74f, 8.21f, 4.65f, 7.81f, 4.47f, 7.43f, 4.21f, 7.12f, 3.94f, 6.79f, 3.76f, 6.42f, 3.65f, 6.02f, 3.63f, 5.6f,
            3.69f, 5.19f, 3.84f, 4.8f, 4.06f, 4.45f, 4.35f, 4.16f, 4.7f, 3.93f, 5.09f, 3.78f, 5.5f, 3.71f, 5.91f, 3.72f, 6.32f, 3.83f, 6.69f, 4.01f,
            7.02f, 4.27f, 7.33f, 4.54f, 7.69f, 4.74f, 8.1f, 4.84f, 8.51f, 4.83f, 8.91f, 4.72f, 9.28f, 4.53f, 9.59f, 4.25f, 9.82f, 3.91f, 9.96f, 3.51f,
            10f, 3.1f, 10.02f, 2.68f, 10.13f, 2.28f, 10.32f, 1.91f, 10.58f, 1.59f, 10.9f, 1.33f, 11.27f, 1.14f, 11.68f, 1.03f, 12.09f, 1f, 12.5f, 1.06f,
            12.89f, 1.21f, 13.24f, 1.43f, 13.54f, 1.72f, 13.77f, 2.07f, 13.92f, 2.45f, 14f, 2.86f, 14.01f, 3.28f, 14.11f, 3.68f, 14.31f, 4.05f, 14.59f, 4.35f,
            14.95f, 4.58f, 15.34f, 4.71f, 15.75f, 4.74f, 16.16f, 4.66f, 16.54f, 4.49f, 16.86f, 4.23f, 17.18f, 3.96f, 17.55f, 3.77f, 17.95f, 3.65f, 18.36f, 3.62f,
            18.77f, 3.68f, 19.17f, 3.82f, 19.52f, 4.04f, 19.82f, 4.33f, 20.06f, 4.67f, 20.21f, 5.05f, 20.29f, 5.46f, 20.28f, 5.88f, 20.19f, 6.28f, 20.01f, 6.66f,
            19.76f, 6.99f, 19.49f, 7.31f, 19.3f, 7.68f, 19.21f, 8.08f, 19.23f, 8.5f, 19.35f, 8.9f, 19.54f, 9.26f, 19.82f, 9.58f, 20.16f, 9.81f, 20.55f, 9.96f,
            20.96f, 10f, 21.37f, 10.04f, 21.77f, 10.15f, 22.14f, 10.35f, 22.45f, 10.63f, 22.71f, 10.96f, 22.89f, 11.33f, 22.98f, 11.74f, 22.99f, 12.15f, 22.92f, 12.56f,
            22.76f, 12.94f, 22.53f, 13.29f, 22.23f, 13.58f, 21.88f, 13.8f, 21.49f, 13.94f, 21.08f, 14f, 20.66f, 14.02f, 20.26f, 14.14f, 19.9f, 14.35f, 19.61f, 14.64f
        };

        /// <summary>The Feather "settings" gear of the original (24x24 viewBox, stroke 2, round caps/joins): the sampled SVG outline stroked with distance-field anti-aliasing + the r=3 centre circle.</summary>
        public static Sprite Gear
        {
            get
            {
                if (_gear != null) return _gear;
                const int n = 128; const float k = n / 24f; var t = Tex(n, n);
                int cnt = GearPath.Length / 2;
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    {
                        // SVG y runs down, texture y runs up
                        float px = (x + 0.5f) / k, py = (n - y - 0.5f) / k;
                        float best = float.MaxValue;
                        for (int i = 0; i < cnt; i++)
                        {
                            int j = (i + 1) % cnt;
                            float ax = GearPath[2 * i], ay = GearPath[2 * i + 1], bx = GearPath[2 * j], by = GearPath[2 * j + 1];
                            float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy;
                            float u = l2 > 0f ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / l2) : 0f;
                            float ex = ax + u * dx - px, ey = ay + u * dy - py;
                            float d2 = ex * ex + ey * ey; if (d2 < best) best = d2;
                        }
                        float d1 = Mathf.Sqrt(best);
                        float d2c = Mathf.Abs(Mathf.Sqrt((px - 12f) * (px - 12f) + (py - 12f) * (py - 12f)) - 3f);
                        float cov = Mathf.Clamp01(1f - (Mathf.Min(d1, d2c) - 1f) * k + 0.5f);   // stroke half width 1 viewBox unit
                        t.SetPixel(x, y, new Color(1, 1, 1, cov));
                    }
                t.Apply();
                _gear = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                return _gear;
            }
        }

        /// <summary>linear-gradient(90deg, #3c8cff, #7fd8ff) of the boss bar.</summary>
        public static Sprite BossGradient
        {
            get
            {
                if (_bossGrad != null) return _bossGrad;
                const int n = 64; var t = Tex(n, 1);
                var a = OrigColors.Hex("3c8cff"); var b = OrigColors.Hex("7fd8ff");
                for (int x = 0; x < n; x++) t.SetPixel(x, 0, Color.Lerp(a, b, x / (n - 1f)));
                t.Apply();
                _bossGrad = Sprite.Create(t, new Rect(0, 0, n, 1), new Vector2(0.5f, 0.5f), 100f);
                return _bossGrad;
            }
        }
    }

    /// <summary>Icon keys of the original (ICONS in the HTML) for items, level-up upgrades and abilities.</summary>
    public static class OrigIcons
    {
        public static string ForItem(string id)
        {
            if (id == "i_speedult") return "g09";
            if (id == "i_weste") return "n10";
            if (id == "i_ausw") return "u_dodge";
            return OriginalSprites.Has("r_" + id) ? "r_" + id : id;
        }

        public static string ForUpgrade(string upgradeId)
        {
            switch (upgradeId)
            {
                case "u_hp": return "s_heart";
                case "u_steal": return "n04";
                case "u_kdmg": return "g02";
                case "u_atk": return "g01";
                case "u_crit": return "n07";
                case "u_range": return "g05";
                case "u_armor": return "s_armor";
                case "u_speed": return "g04";
                case "u_interest": return "s_interest";
                default: return upgradeId;      // u_regen, u_dmg, u_pdmg, u_luck have their own file
            }
        }

        public static string ForAbility(string id)
        {
            switch (id)
            {
                case "ult": return "g09";
                case "subwoofer": return "r_i_knock";
                case "hypnose": return "l10";
                case "dash": return "g08";
                case "bats": return "n08";
                case "mist": return "c27";
                case "surf": return "b06";
                default: return "g09";
            }
        }

        public static Sprite Sprite(string key) => OriginalSprites.Get(key);
    }
}
