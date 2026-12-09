using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>Phaser blend modes used by the original.</summary>
    public enum PBlend { Normal, Add }

    /// <summary>
    /// A Phaser image/sprite in Unity: texture key, canvas position (x, y; y down), origin, depth, scale, angle,
    /// flip, alpha, tint, tint-fill and blend mode, drawn by a SpriteRenderer lying flat under the top-down camera.
    /// Positions are absolute canvas pixels (rounded like Phaser roundPixels), so code ported from the original reads
    /// the same: <c>img.X = e.x; img.Depth = e.y; img.Apply();</c>.
    /// Why a wrapper: hundreds of original draw calls port 1:1 without re-deriving Unity transforms each time.
    /// </summary>
    public sealed class PImage : MonoBehaviour
    {
        public float X, Y, Depth, ScaleX = 1f, ScaleY = 1f, AngleDeg, Alpha = 1f;
        public float OriginX = 0.5f, OriginY = 0.5f;
        public bool FlipX, FlipY, Visible = true;
        public Color Tint = Color.white;
        /// <summary>Solid fill colour (Phaser setTintFill); a = 0 → off.</summary>
        public Color Fill = new Color(1, 1, 1, 0);
        public PBlend Blend = PBlend.Normal;

        public SpriteRenderer Renderer { get; private set; }
        public string Key { get; private set; }
        Arena _arena;
        Sprite _frameSprite;
        Color _appliedFill = new Color(-1, -1, -1, -1);
        PBlend _appliedBlend = (PBlend)(-1);
        Texture _appliedTex;
        static MaterialPropertyBlock _mpb;

        /// <summary>Creates an image under <paramref name="parent"/> (like <c>scene.add.image(x, y, key)</c>).</summary>
        public static PImage Create(Transform parent, Arena arena, string key, float x, float y, float originX = 0.5f, float originY = 0.5f, float depth = 0f, string name = null)
        {
            var go = new GameObject(name ?? key);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<PImage>();
            img._arena = arena;
            img.Renderer = go.AddComponent<SpriteRenderer>();
            img.OriginX = originX; img.OriginY = originY; img.X = x; img.Y = y; img.Depth = depth;
            img.SetTexture(key);
            img.Apply();
            return img;
        }

        /// <summary>Changes the texture (Phaser setTexture) keeping the origin.</summary>
        public void SetTexture(string key)
        {
            if (Key == key && Renderer.sprite != null && _frameSprite == null) return;
            Key = key; _frameSprite = null;
            Renderer.sprite = OriginalSprites.Get(key, OriginX, OriginY);
        }

        /// <summary>Uses a sub-rectangle of the texture (Phaser frame).</summary>
        public void SetFrame(string key, int fx, int fy, int fw, int fh)
        {
            Key = key;
            _frameSprite = OriginalSprites.Frame(key, fx, fy, fw, fh, OriginX, OriginY);
            Renderer.sprite = _frameSprite;
        }

        /// <summary>Shows an arbitrary sprite (e.g. a CPU-drawn canvas texture) instead of a library texture.</summary>
        public void SetCustomSprite(Sprite s)
        {
            Key = null; _frameSprite = s; Renderer.sprite = s;
        }

        /// <summary>Changes the origin (re-picks the cached sprite with that pivot).</summary>
        public void SetOrigin(float ox, float oy)
        {
            if (Mathf.Approximately(ox, OriginX) && Mathf.Approximately(oy, OriginY)) return;
            OriginX = ox; OriginY = oy;
            if (_frameSprite == null && Key != null) Renderer.sprite = OriginalSprites.Get(Key, ox, oy);
        }

        public float Width => Renderer.sprite != null ? Renderer.sprite.rect.width : 0f;
        public float Height => Renderer.sprite != null ? Renderer.sprite.rect.height : 0f;

        /// <summary>Writes all fields to the transform and renderer. Call after changing fields.</summary>
        public void Apply()
        {
            if (Renderer == null) return;
            bool on = Visible && Alpha > 0f;
            if (Renderer.enabled != on) Renderer.enabled = on;
            if (!on) return;
            var t = transform;
            t.position = Px.WorldSnapped(_arena, X, Y, Depth);
            t.rotation = Px.Flat * Quaternion.Euler(0f, 0f, -AngleDeg);
            t.localScale = new Vector3(FlipX ? -ScaleX : ScaleX, FlipY ? -ScaleY : ScaleY, 1f);
            if ((FlipX || FlipY) && Renderer.sprite != null)
            {
                // Phaser mirrors the image inside its own box (origin unchanged); a negative scale mirrors about the pivot,
                // so shift by (1-2*pivot)*size along the sprite axes to keep the box where it was
                var sp = Renderer.sprite;
                float sx = FlipX ? (1f - 2f * (sp.pivot.x / sp.rect.width)) * sp.rect.width / Px.PixelsPerUnit * ScaleX : 0f;
                float sy = FlipY ? (1f - 2f * (sp.pivot.y / sp.rect.height)) * sp.rect.height / Px.PixelsPerUnit * ScaleY : 0f;
                t.position += t.rotation * new Vector3(sx, sy, 0f);
            }
            var c = Tint; c.a = Alpha * Tint.a;
            Renderer.color = c;
            if (_appliedBlend != Blend)
            {
                _appliedBlend = Blend;
                Renderer.sharedMaterial = OriginalMaterials.Sprite(Blend);
            }
            var tex = Renderer.sprite != null ? Renderer.sprite.texture : null;
            if (_appliedFill != Fill || _appliedTex != tex)
            {
                // the texture goes into the property block explicitly: with a custom sprite shader the renderer's own
                // texture binding is not reliable when sprites of different textures are batched
                _appliedFill = Fill; _appliedTex = tex;
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _mpb.Clear();
                if (tex != null) _mpb.SetTexture("_MainTex", tex);
                _mpb.SetColor("_Fill", Fill);
                Renderer.SetPropertyBlock(_mpb);
            }
        }

        public void SetVisible(bool v) { Visible = v; Apply(); }
    }

    /// <summary>Shared materials of the Original presentation (loaded from Resources/Original so the shader ships).</summary>
    public static class OriginalMaterials
    {
        static Material _normal, _add;

        public static Material Sprite(PBlend blend)
        {
            if (blend == PBlend.Add) return _add != null ? _add : (_add = Load("Original/SpriteAdd", 5, 1));
            return _normal != null ? _normal : (_normal = Load("Original/SpriteNormal", 5, 10));
        }

        static Material Load(string path, int src, int dst)
        {
            var m = Resources.Load<Material>(path);
            if (m != null) return m;
            var sh = Shader.Find("AfterHour/OriginalSprite");
            m = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            m.SetFloat("_SrcBlend", src); m.SetFloat("_DstBlend", dst);
            return m;
        }
    }
}
