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
        public static TMP_FontAsset Font;   // null = TMP default font
        public static readonly Color Text = new Color(0.93f, 0.92f, 0.95f);
        public static readonly Color TextDim = new Color(0.54f, 0.53f, 0.56f);
        public static readonly Color Panel = new Color(0.05f, 0.04f, 0.07f, 0.92f);
        public static readonly Color Overlay = new Color(0f, 0f, 0f, 0.72f);
        public static readonly Color Button = new Color(0.9f, 0.12f, 0.19f, 1f);
        public static readonly Color ButtonGhost = new Color(0.16f, 0.15f, 0.2f, 1f);
        public static readonly Color ButtonDisabled = new Color(0.12f, 0.12f, 0.14f, 1f);
        public static readonly Color Accent = new Color(0.9f, 0.12f, 0.19f);
        public static readonly Color Marks = new Color(0.35f, 0.63f, 1f);
        public static readonly Color Hp = new Color(0.77f, 0.79f, 0.84f);
        public static readonly Color Xp = new Color(0.16f, 0.9f, 0.43f);
        public static readonly Color Ability = new Color(0.55f, 0.05f, 0.1f);
        public static readonly Color BarBack = new Color(0f, 0f, 0f, 0.55f);
        public static readonly Color Good = new Color(0.3f, 0.9f, 0.45f);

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
