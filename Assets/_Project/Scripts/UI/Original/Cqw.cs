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

        /// <summary>The Feather "settings" gear (24x24 viewBox, stroke 2, round caps) approximated by a polar outline + centre ring.</summary>
        public static Sprite Gear
        {
            get
            {
                if (_gear != null) return _gear;
                const int n = 128; const float k = n / 24f; var t = Tex(n, n);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    {
                        float px = (x + 0.5f) / k - 12f, py = (y + 0.5f) / k - 12f;
                        float r = Mathf.Sqrt(px * px + py * py), th = Mathf.Atan2(py, px);
                        float s = Mathf.Cos(8f * th);                               // 8 teeth
                        float tooth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s + 0.35f) / 0.7f));
                        float g = Mathf.Lerp(8.3f, 10.6f, tooth);
                        float a1 = 1f - Mathf.Abs(r - g) + 0.5f;                    // stroke half width 1
                        float a2 = 1f - Mathf.Abs(r - 3f) + 0.5f;
                        t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(Mathf.Max(a1, a2))));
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
