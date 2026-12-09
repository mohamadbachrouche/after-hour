using System.Collections.Generic;
using AfterHour.Core;
using UnityEngine;
using UnityEngine.Rendering;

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

    /// <summary>Shared URP Lit materials, one per colour (and emissive variant), created once and cached.</summary>
    public static class ArtMaterials
    {
        static readonly Dictionary<int, Material> Cache = new Dictionary<int, Material>();
        static Shader _shader;

        /// <summary>Fallback only; builds use the Resources templates so URP Lit (+ emission variant) is never stripped.</summary>
        public static Shader LitShader
        {
            get
            {
                if (_shader != null) return _shader;
                var rp = GraphicsSettings.currentRenderPipeline;
                if (rp != null && rp.defaultMaterial != null) _shader = rp.defaultMaterial.shader;
                if (_shader == null) _shader = Shader.Find("Universal Render Pipeline/Lit");
                if (_shader == null) _shader = Shader.Find("Standard");
                return _shader;
            }
        }

        public static Material Get(Color c, bool emissive = false)
        {
            var c32 = (Color32)c;
            int key = (c32.r << 24 | c32.g << 16 | c32.b << 8 | c32.a) ^ (emissive ? 0x5A5A5A5A : 0);
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            var template = Resources.Load<Material>(emissive ? "Materials/AH_LitEmissive" : "Materials/AH_Lit");
            m = (template != null ? new Material(template) : new Material(LitShader));
            m.name = "Grey_" + (emissive ? "E_" : "") + ColorUtility.ToHtmlStringRGBA(c);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2.2f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            Cache[key] = m;
            return m;
        }
    }

    /// <summary>
    /// Greybox visuals: capsules for characters, spheres for small things, flat discs for hazards.
    /// Colours come from <c>SimEntity.VisualColor</c>; materials are shared per colour (no per-frame allocations).
    /// </summary>
    public sealed class PrimitiveVisualFactory : IVisualFactory
    {
        public GameObject Create(SimEntity e, Arena arena)
        {
            float s = arena.WorldScale;
            string key = e.VisualKey ?? "";
            Color col = e.VisualColor;
            float vs = Mathf.Max(0.05f, e.VisualScale);
            PrimitiveType type; Vector3 scale; float y;
            switch (e.Kind)
            {
                case EntityKind.Player:
                case EntityKind.Partner:
                    type = PrimitiveType.Capsule; scale = new Vector3(0.6f, 0.6f, 0.6f) * vs; y = 0.6f * vs;      // 1.2 m tall
                    if (col == Color.white) col = e.Kind == EntityKind.Player ? new Color(0.95f, 0.95f, 1f) : new Color(0.4f, 0.8f, 1f);
                    break;
                case EntityKind.Vampire:
                    type = PrimitiveType.Capsule; scale = new Vector3(0.7f, 0.65f, 0.7f) * vs; y = 0.65f * vs; break;
                case EntityKind.Boss:
                    type = PrimitiveType.Capsule; scale = new Vector3(1.6f, 1.3f, 1.6f) * vs; y = 1.3f * vs; break;   // 2.6 m
                case EntityKind.Hazard:
                    {
                        float d = Mathf.Max(0.3f, e.Radius * 2f * s);
                        type = PrimitiveType.Cylinder; scale = new Vector3(d, 0.01f, d); y = 0.02f; break;
                    }
                case EntityKind.Prop:
                    type = PrimitiveType.Cube; scale = Vector3.one * 0.5f * vs; y = 0.25f * vs; break;
                default:   // projectiles, pickups, marks
                    {
                        float d = Mathf.Clamp(e.Radius * 2f * s, 0.18f, 0.7f) * vs;
                        type = PrimitiveType.Sphere; scale = Vector3.one * d; y = d * 0.5f + 0.3f;
                        break;
                    }
            }
            var go = GameObject.CreatePrimitive(type);
            go.name = "Visual";
            var col3 = go.GetComponent<Collider>();
            if (col3 != null) Object.Destroy(col3);          // logic never depends on art colliders
            go.transform.localScale = scale;
            go.transform.localPosition = new Vector3(0f, y, 0f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = ArtMaterials.Get(col, e.Kind == EntityKind.Pickup);
            r.shadowCastingMode = e.Kind == EntityKind.Hazard ? ShadowCastingMode.Off : ShadowCastingMode.On;
            return go;
        }
    }
}
