using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Art.Club
{
    /// <summary>
    /// The one place where the club environment gets its materials. Everything is cloned from templates in
    /// <c>Art/Club/Resources/Club</c> (URP Lit, Lit+emission, Unlit, Unlit alpha, Unlit additive) so shaders
    /// are never stripped from builds. To restyle the club (e.g. with the toon shader) change only this file.
    /// </summary>
    public static class ClubMaterials
    {
        public const string LitPath = "Club/AH_ClubLit", GlowPath = "Club/AH_ClubLitEmissive", UnlitPath = "Club/AH_ClubUnlit",
            AlphaPath = "Club/AH_ClubUnlitAlpha", AddPath = "Club/AH_ClubUnlitAdd";

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        /// <summary>Forget cached materials (tests / preview rebuilds).</summary>
        public static void Reset() { Cache.Clear(); }

        /// <summary>Creates a fresh (uncached) material from a template; falls back to the greybox material if missing.</summary>
        public static Material Make(string path, Color c)
        {
            var t = Resources.Load<Material>(path);
            Material m = t != null ? new Material(t) : new Material(ArtMaterials.Get(c, path != LitPath).shader);
            m.name = path.Substring(5) + "_" + ColorUtility.ToHtmlStringRGBA(c);
            SetColor(m, c);
            return m;
        }

        static void SetColor(Material m, Color c)
        {
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        static string Key(string p, Color c, float a, float b)
            => p + ColorUtility.ToHtmlStringRGBA(new Color(Mathf.Min(c.r, 1f), Mathf.Min(c.g, 1f), Mathf.Min(c.b, 1f), c.a)) + c.maxColorComponent.ToString("F2") + a + b;

        /// <summary>Opaque lit surface.</summary>
        public static Material Lit(Color c, float smooth = 0.25f, float metal = 0f)
        {
            string k = Key(LitPath, c, smooth, metal);
            if (Cache.TryGetValue(k, out var m) && m != null) return m;
            m = Make(LitPath, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            return Cache[k] = m;
        }

        /// <summary>Lit surface that also glows (backlit bottles, LED panels, neon tubes). Emission = colour * glow.</summary>
        public static Material Glow(Color c, float glow = 1f, float smooth = 0.3f)
        {
            string k = Key(GlowPath, c, glow, smooth);
            if (Cache.TryGetValue(k, out var m) && m != null) return m;
            m = Make(GlowPath, c);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * glow);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return Cache[k] = m;
        }

        /// <summary>Flat unlit colour (HDR values &gt; 1 bloom).</summary>
        public static Material Unlit(Color c)
        {
            string k = Key(UnlitPath, c, 0, 0);
            if (Cache.TryGetValue(k, out var m) && m != null) return m;
            return Cache[k] = Make(UnlitPath, c);
        }

        /// <summary>Unlit textured materials (posters, signs, LED screens, glows). Not cached: textures are unique.</summary>
        public static Material UnlitTex(Texture tex, Color tint) => WithTex(UnlitPath, tex, tint);
        public static Material AlphaTex(Texture tex, Color tint) => WithTex(AlphaPath, tex, tint);
        public static Material AddTex(Texture tex, Color tint) => WithTex(AddPath, tex, tint);

        /// <summary>Lit textured material (concrete floor, graffiti walls).</summary>
        public static Material LitTex(Texture tex, Color tint, float smooth = 0.2f)
        {
            var m = WithTex(LitPath, tex, tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// <summary>Lit material whose emission is driven by a (dynamic) texture: the LED dance floor.</summary>
        public static Material EmissiveTex(Texture tex, Color baseColor, float intensity)
        {
            var m = Make(GlowPath, baseColor);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", Color.white * intensity);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.55f);
            return m;
        }

        static Material WithTex(string path, Texture tex, Color tint)
        {
            var m = Make(path, tint);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            return m;
        }
    }
}
