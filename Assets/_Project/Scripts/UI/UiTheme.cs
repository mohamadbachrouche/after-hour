using TMPro;
using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// Central look of the greybox UI (colours, font sizes, font asset). A style pass only has to
    /// change this class (or assign <see cref="Font"/>) to re-skin every screen built by <see cref="UiKit"/>.
    /// </summary>
    public static class UiTheme
    {
        static TMP_FontAsset _font; static bool _fontTried;
        /// <summary>Chunky display font (Resources/UI/LilitaOneSDF, built by UiFontBuilder); null = TMP default.</summary>
        public static TMP_FontAsset Font
        {
            get { if (!_fontTried) { _fontTried = true; _font = Resources.Load<TMP_FontAsset>("UI/LilitaOneSDF"); } return _font; }
            set { _font = value; _fontTried = true; }
        }
        public static readonly Color Text = new Color(1f, 1f, 1f);
        // Shared "steel + neon" look that sits between the Neon and Bunker clubs: graphite panels,
        // hot magenta-red primary actions, cyan secondary accent, teal for "on".
        public static readonly Color TextDim = new Color(0.74f, 0.78f, 0.86f);
        public static readonly Color Panel = new Color(0.17f, 0.18f, 0.22f, 0.97f);          // graphite
        public static readonly Color PanelDark = new Color(0.085f, 0.09f, 0.12f, 0.97f);      // near-black steel
        public static readonly Color Overlay = new Color(0.025f, 0.03f, 0.045f, 0.9f);
        public static readonly Color OverlayLose = new Color(0.11f, 0.025f, 0.05f, 0.93f);    // game over: graphite with a red cast
        public static readonly Color OverlayWin = new Color(0.025f, 0.09f, 0.085f, 0.93f);     // win: graphite with a teal cast
        public static readonly Color Button = new Color(0.93f, 0.13f, 0.36f, 1f);             // primary: red-magenta
        public static readonly Color ButtonGhost = new Color(0.25f, 0.27f, 0.33f, 1f);        // secondary: dark steel (cyan strip added by UiKit)
        public static readonly Color ButtonGreen = new Color(0.04f, 0.60f, 0.54f, 1f);        // "on" / positive: teal
        public static readonly Color ButtonDisabled = new Color(0.30f, 0.30f, 0.32f, 1f);     // "off": neutral dark grey
        public static readonly Color Ribbon = new Color(0.62f, 0.10f, 0.40f, 1f);             // title ribbons / wave badge: deep magenta
        public static readonly Color Steel = new Color(0.20f, 0.22f, 0.27f, 1f);              // small key chips
        public static readonly Color Accent = new Color(1f, 0.25f, 0.45f);                    // hot magenta-red (sliders, boss bar)
        public static readonly Color AccentCyan = new Color(0.20f, 0.88f, 1f);                // secondary accent
        public static readonly Color EdgeMagenta = new Color(1f, 0.22f, 0.50f, 0.85f);        // thin panel edge
        public static readonly Color EdgeCyan = new Color(0.20f, 0.88f, 1f, 0.55f);           // thin chip/bar edge
        public static readonly Color Gold = new Color(1f, 0.85f, 0.25f);
        public static readonly Color Marks = new Color(1f, 0.85f, 0.25f);
        public static readonly Color Hp = new Color(1f, 0.32f, 0.4f);
        public static readonly Color Xp = new Color(0.3f, 0.95f, 0.5f);
        public static readonly Color Ability = new Color(0.45f, 0.75f, 1f);
        public static readonly Color BarBack = new Color(0.04f, 0.045f, 0.065f, 0.95f);
        public static readonly Color Good = new Color(0.4f, 1f, 0.5f);
        public static readonly Color Bad = new Color(1f, 0.42f, 0.42f);

        public const int SizeTitle = 96, SizeH1 = 64, SizeH2 = 40, SizeBody = 28, SizeSmall = 22, SizeHud = 26, SizeBanner = 84;
        public const float Margin = 36f;

        static readonly Color[] RarityFallback =
        {
            new Color32(163, 163, 171, 255), new Color32(40, 230, 110, 255), new Color32(60, 140, 255, 255),
            new Color32(176, 92, 255, 255), new Color32(255, 48, 64, 255)
        };
        public static Color Rarity(Core.GameConfig cfg, int tier)
        {
            var rc = cfg?.Economy?.rarityColors;
            if (rc != null && tier >= 0 && tier < rc.Length) return rc[tier];
            return RarityFallback[Mathf.Clamp(tier, 0, 4)];
        }
    }
}
