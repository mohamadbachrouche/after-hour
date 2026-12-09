using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// Seam for the graphics pass: builds the "Visual" object of a simulated entity. The default
    /// <see cref="PrimitiveVisualFactory"/> makes coloured primitives; a model-based factory can replace it
    /// through <c>ArtDirector.Factory</c> without touching gameplay.
    /// </summary>
    public interface IVisualFactory
    {
        /// <summary>Returns a new object named "Visual" (not yet parented), or null for "no visual".</summary>
        GameObject Create(SimEntity entity, Arena arena);
        /// <summary>
        /// The entity is about to be destroyed: a pooling factory may take its visual back (reparent it and
        /// return true). Wrapping factories must forward to their inner factory. Default: not pooled.
        /// </summary>
        bool Release(SimEntity entity, GameObject visual) => false;
    }

    /// <summary>
    /// Fallback visuals ("missing model → coloured primitive"): a flat square in <c>SimEntity.VisualColor</c>, sized by
    /// the entity radius, drawn with the Original sprite material. Used when no art module replaced the factory or
    /// when the Original factory has no sprite for a key.
    /// </summary>
    public sealed class PrimitiveVisualFactory : IVisualFactory
    {
        static Texture2D _white;
        static Sprite _sprite;

        public GameObject Create(SimEntity e, Arena arena)
        {
            if (_sprite == null)
            {
                _white = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "white" };
                var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
                _white.SetPixels32(px); _white.Apply(false, true);
                _sprite = Sprite.Create(_white, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);   // 1 world unit wide
            }
            var go = new GameObject("Visual");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _sprite;
            sr.sharedMaterial = AfterHour.Art.Original.OriginalMaterials.Sprite(AfterHour.Art.Original.PBlend.Normal);
            var col = e.VisualColor; if (col.a <= 0f) col.a = 1f;
            sr.color = col;
            float sizePx = Mathf.Max(4f, e.Radius * 2f) * Mathf.Max(0.05f, e.VisualScale);
            go.transform.localRotation = AfterHour.Art.Original.Px.Flat;
            go.transform.localScale = Vector3.one * (sizePx * arena.WorldScale);   // sprite is 1 world unit wide
            go.transform.localPosition = new Vector3(0f, (e.Position.y + 1f) * AfterHour.Art.Original.Px.DepthScale, 0f);
            return go;
        }
    }
}
