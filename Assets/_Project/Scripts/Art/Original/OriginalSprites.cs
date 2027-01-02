using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Runtime access to the original textures as sprites with a Phaser origin baked into the pivot
    /// (cached per key + origin). Presentation-only static cache (docs/archive/ASSUMPTIONS.md A4).
    /// Missing keys return a magenta 8x8 placeholder and log once, so a missing texture never breaks the game.
    /// </summary>
    public static class OriginalSprites
    {
        static Dictionary<string, Texture2D> _tex;
        static readonly Dictionary<(string, int, int), Sprite> _sprites = new Dictionary<(string, int, int), Sprite>();
        static readonly HashSet<string> _warned = new HashSet<string>();
        static Texture2D _missing;

        static void Load()
        {
            if (_tex != null) return;
            _tex = new Dictionary<string, Texture2D>();
            var lib = Resources.Load<OriginalSpriteLibrary>("Original/SpriteLibrary");
            if (lib == null) { Debug.LogWarning("[AfterHour] Original sprite library missing (Tools/AfterHour/Build Original Sprite Library)"); return; }
            for (int i = 0; i < lib.Keys.Length && i < lib.Textures.Length; i++)
                if (lib.Textures[i] != null) _tex[lib.Keys[i]] = lib.Textures[i];
        }

        public static bool Has(string key) { Load(); return _tex.ContainsKey(key); }

        public static IEnumerable<string> AllKeys { get { Load(); return _tex.Keys; } }

        /// <summary>The raw texture of a key (null if missing).</summary>
        public static Texture2D Texture(string key)
        {
            Load();
            return key != null && _tex.TryGetValue(key, out var t) ? t : null;
        }

        /// <summary>Sprite of <paramref name="key"/> whose pivot is the Phaser origin (0..1, y down).</summary>
        public static Sprite Get(string key, float originX = 0.5f, float originY = 0.5f)
        {
            Load();
            int ox = Mathf.RoundToInt(originX * 1000f), oy = Mathf.RoundToInt(originY * 1000f);
            var k = (key ?? "", ox, oy);
            if (_sprites.TryGetValue(k, out var s) && s != null) return s;
            var tex = Texture(key);
            if (tex == null)
            {
                if (_warned.Add(key ?? "<null>")) Debug.LogWarning("[AfterHour] original texture missing: " + key);
                tex = Missing();
            }
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(originX, 1f - originY), Px.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = key;
            _sprites[k] = s;
            return s;
        }

        /// <summary>Sub-rectangle of a texture (Phaser frame; x/y from the top-left) as a sprite.</summary>
        public static Sprite Frame(string key, int fx, int fy, int fw, int fh, float originX = 0.5f, float originY = 0.5f)
        {
            var tex = Texture(key);
            if (tex == null) return Get(key, originX, originY);
            var s = Sprite.Create(tex, new Rect(fx, tex.height - fy - fh, fw, fh), new Vector2(originX, 1f - originY), Px.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = key + "@" + fx + "," + fy;
            return s;
        }

        static Texture2D Missing()
        {
            if (_missing != null) return _missing;
            _missing = new Texture2D(8, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "missing" };
            var px = new Color32[64]; for (int i = 0; i < 64; i++) px[i] = new Color32(255, 0, 255, 255);
            _missing.SetPixels32(px); _missing.Apply(false, true);
            return _missing;
        }
    }
}
