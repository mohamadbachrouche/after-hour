using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>Which material template (all use the AfterHour/Toon shader) a clone is made from.</summary>
    public enum ToonKind { Char, Emissive, Prop }

    /// <summary>Optional per-material look: rim light, outline, emission, texture. Defaults give the club look.</summary>
    public struct ToonStyle
    {
        public Color Rim; public float RimStrength;
        public Color Outline; public float OutlineWidth;
        public Color Emission;
        public Texture Map;
        public float Bands;

        public static ToonStyle Default => new ToonStyle
        {
            Rim = new Color(1f, 0.55f, 1f), RimStrength = -1f,           // negative = keep the template value
            Outline = new Color(0.05f, 0.02f, 0.1f), OutlineWidth = -1f,
            Emission = Color.black, Map = null, Bands = -1f
        };
    }

    /// <summary>
    /// Shared toon materials: clones the Resources templates (<c>ToonChar</c>, <c>ToonCharEmissive</c>, <c>ToonProp</c>)
    /// per colour/style and caches them, so every art module gets SRP-batchable materials without
    /// allocating per entity. Templates come from Resources (never a bare Shader.Find) so the shader is
    /// never stripped from player builds; falls back to URP Lit greybox materials if the shader is missing.
    /// </summary>
    public static class ToonMaterials
    {
        static readonly Dictionary<int, Material> Cache = new Dictionary<int, Material>();
        static readonly Material[] Templates = new Material[3];
        static readonly string[] TemplateNames = { "Materials/ToonChar", "Materials/ToonCharEmissive", "Materials/ToonProp" };

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int RimColor = Shader.PropertyToID("_RimColor");
        static readonly int RimStrength = Shader.PropertyToID("_RimStrength");
        static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor");
        static readonly int OutlineWidth = Shader.PropertyToID("_OutlineWidth");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int Bands = Shader.PropertyToID("_Bands");

        /// <summary>True when the toon shader template could be loaded (otherwise greybox fallbacks are returned).</summary>
        public static bool Available => Template(ToonKind.Char) != null && Template(ToonKind.Char).HasProperty(RimColor);

        /// <summary>The (shared, do not modify) template material of a kind, or null.</summary>
        public static Material Template(ToonKind kind)
        {
            int i = (int)kind;
            if (Templates[i] != null) return Templates[i];
            var m = Resources.Load<Material>(TemplateNames[i]);
            if (m == null)
            {
                var sh = Shader.Find("AfterHour/Toon");
                if (sh != null) { m = new Material(sh) { name = "Toon_Fallback_" + kind }; }
            }
            Templates[i] = m;
            return m;
        }

        public static Material Get(Color baseColor, ToonKind kind = ToonKind.Char) => Get(baseColor, ToonStyle.Default, kind);

        /// <summary>Cached material for a colour (+ style). Emissive colours go through <see cref="ToonStyle.Emission"/>.</summary>
        public static Material Get(Color baseColor, in ToonStyle s, ToonKind kind = ToonKind.Char)
        {
            int key = Hash(baseColor, s, kind);
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var tpl = Template(kind);
            Material m;
            if (tpl == null) m = new Material(ArtMaterials.Get(baseColor, s.Emission.maxColorComponent > 0.01f));   // greybox fallback
            else
            {
                m = new Material(tpl);
                m.SetColor(BaseColor, baseColor);
                if (s.Map != null) m.SetTexture(BaseMap, s.Map);
                m.SetColor(RimColor, s.Rim);
                if (s.RimStrength >= 0f) m.SetFloat(RimStrength, s.RimStrength);
                m.SetColor(OutlineColor, s.Outline);
                if (s.OutlineWidth >= 0f) m.SetFloat(OutlineWidth, s.OutlineWidth);
                if (s.Bands > 0f) m.SetFloat(Bands, s.Bands);
                m.SetColor(EmissionColor, s.Emission);
            }
            m.name = "Toon_" + kind + "_" + ColorUtility.ToHtmlStringRGB(baseColor) + "_" + (key & 0xFFFF).ToString("X4");
            Cache[key] = m;
            return m;
        }

        static int Hash(Color c, in ToonStyle s, ToonKind k)
        {
            var h = new HashCode();
            h.Add((Color32)c); h.Add((int)k);
            h.Add((Color32)s.Rim); h.Add(Mathf.RoundToInt(s.RimStrength * 100f));
            h.Add((Color32)s.Outline); h.Add(Mathf.RoundToInt(s.OutlineWidth * 100f));
            h.Add(Mathf.RoundToInt(s.Emission.r * 100f)); h.Add(Mathf.RoundToInt(s.Emission.g * 100f)); h.Add(Mathf.RoundToInt(s.Emission.b * 100f));
            h.Add(s.Map != null ? s.Map.GetInstanceID() : 0); h.Add(Mathf.RoundToInt(s.Bands * 10f));
            return h.ToHashCode();
        }

        /// <summary>Clears the cache (editor domain-reload-less play mode restarts).</summary>
        public static void Clear() { Cache.Clear(); Array.Clear(Templates, 0, Templates.Length); }
    }
}
