using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Coordinate helpers of the Original (Phaser) presentation. The original draws in a 640x360 canvas with
    /// y pointing down; the arena keeps the same pixel units on the XZ plane (sim (x,y) → world (x*s, h, -y*s)).
    /// Phaser's <c>depth</c> becomes the world height (<see cref="DepthScale"/> m per depth unit): the camera looks
    /// straight down, so transparent objects sorted by camera distance draw in Phaser depth order.
    /// Why one place: every sprite, Graphics mesh and text uses the same mapping and pixel snapping (roundPixels).
    /// </summary>
    public static class Px
    {
        /// <summary>World metres per Phaser depth unit. Depths -10000..20000 → -1..2 m.</summary>
        public const float DepthScale = 1e-4f;
        /// <summary>Canvas size of the original.</summary>
        public const int W = 640, H = 360;
        /// <summary>Sprite pixels per world unit (1 px = 0.05 m = Arena.WorldScale).</summary>
        public const float PixelsPerUnit = 20f;
        /// <summary>Rotation that lays a SpriteRenderer / text flat on the floor, facing the top-down camera.</summary>
        public static readonly Quaternion Flat = Quaternion.Euler(90f, 0f, 0f);

        /// <summary>World position of canvas pixel (x, y) at Phaser depth <paramref name="depth"/>.</summary>
        public static Vector3 World(Arena a, float x, float y, float depth)
        {
            float s = a != null ? a.WorldScale : 0.05f;
            var o = a != null ? a.transform.position : Vector3.zero;
            return o + new Vector3(x * s, depth * DepthScale, -y * s);
        }

        /// <summary>Same as <see cref="World"/> with x/y rounded to whole canvas pixels (Phaser roundPixels).</summary>
        public static Vector3 WorldSnapped(Arena a, float x, float y, float depth)
            => World(a, Mathf.Round(x), Mathf.Round(y), depth);

        /// <summary>Phaser colour int (0xRRGGBB) → Color with alpha.</summary>
        public static Color Rgb(int hex, float alpha = 1f)
            => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, alpha);

        /// <summary>CSS hex "#rrggbb" → Color.</summary>
        public static Color Css(string hex, float alpha = 1f)
        {
            if (hex != null && hex.StartsWith("#")) hex = hex.Substring(1);
            if (hex != null && hex.Length == 3) hex = new string(new[] { hex[0], hex[0], hex[1], hex[1], hex[2], hex[2] });
            int v = 0;
            if (hex != null) int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out v);
            return Rgb(v, alpha);
        }
    }
}
