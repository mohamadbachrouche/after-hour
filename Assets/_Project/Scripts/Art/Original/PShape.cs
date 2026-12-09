using System.Collections.Generic;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Procedural hard-edged shapes drawn as sprites: filled ellipse / ring (Phaser Shape ellipse / circle with a stroke).
    /// Cached per size; the sprite is white so <see cref="PImage.Tint"/> colours it (shadows, rings, fog and glow circles).
    /// Why: dozens of shadows and rings exist at once; a sprite per shape is much cheaper than a mesh each.
    /// </summary>
    public static class PShape
    {
        static readonly Dictionary<(int, int, int), Sprite> _cache = new Dictionary<(int, int, int), Sprite>();

        /// <summary>Filled ellipse w x h px (centre origin), tinted <paramref name="rgb"/>.</summary>
        public static PImage Ellipse(Transform parent, Arena a, float w, float h, int rgb, float alpha, float depth, string name = "Ellipse")
        {
            var img = Make(parent, a, name, Get(Mathf.Max(1, Mathf.RoundToInt(w)), Mathf.Max(1, Mathf.RoundToInt(h)), 0), depth);
            img.Tint = Px.Rgb(rgb); img.Alpha = alpha; return img;
        }

        /// <summary>Ellipse outline (stroke width px, default 1) of outer size w x h.</summary>
        public static PImage Ring(Transform parent, Arena a, float w, float h, int rgb, float alpha, float depth, int stroke = 1, string name = "Ring")
        {
            var img = Make(parent, a, name, Get(Mathf.Max(2, Mathf.RoundToInt(w)), Mathf.Max(2, Mathf.RoundToInt(h)), stroke), depth);
            img.Tint = Px.Rgb(rgb); img.Alpha = alpha; return img;
        }

        public static void SetRing(PImage img, float w, float h, int stroke = 1) => img.SetCustomSprite(Get(Mathf.Max(2, Mathf.RoundToInt(w)), Mathf.Max(2, Mathf.RoundToInt(h)), stroke));
        public static void SetEllipse(PImage img, float w, float h) => img.SetCustomSprite(Get(Mathf.Max(1, Mathf.RoundToInt(w)), Mathf.Max(1, Mathf.RoundToInt(h)), 0));

        static PImage Make(Transform parent, Arena a, string name, Sprite s, float depth)
        {
            var img = PImage.Create(parent, a, "px1", 0, 0, 0.5f, 0.5f, depth, name);
            img.SetCustomSprite(s);
            return img;
        }

        static Sprite Get(int w, int h, int stroke)
        {
            var key = (w, h, stroke);
            if (_cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "ellipse" + w + "x" + h + "s" + stroke };
            var px = new Color32[w * h];
            float rx = w * 0.5f, ry = h * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - rx) / rx, dy = (y + 0.5f - ry) / ry;
                    bool on = dx * dx + dy * dy <= 1f;
                    if (on && stroke > 0)
                    {
                        float irx = Mathf.Max(0.01f, rx - stroke), iry = Mathf.Max(0.01f, ry - stroke);
                        float ix = (x + 0.5f - rx) / irx, iy = (y + 0.5f - ry) / iry;
                        on = ix * ix + iy * iy >= 1f;
                    }
                    px[y * w + x] = on ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Px.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            _cache[key] = s;
            return s;
        }
    }
}
