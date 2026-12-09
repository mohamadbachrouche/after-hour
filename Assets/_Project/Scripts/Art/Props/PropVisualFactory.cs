using AfterHour.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace AfterHour.Art.Props
{
    /// <summary>
    /// Art module hook (order 15): wraps the current <see cref="ArtDirector.Factory"/> with the small-object
    /// visuals (Pfand token, tracers, wave shot, vinyl disc, bottle, glass shards, reward chest).
    /// </summary>
    public static class PropArtModule
    {
        [ArtModule(15)]
        static void Attach(Arena a, CameraRig rig, ArtDirector art)
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterhourNoProps") >= 0) return;   // A/B perf switch
            if (ThemePrefs.IsNeon) art.Factory = new Neon.PropVisualFactory(art.Factory);   // overnight props
            else art.Factory = new PropVisualFactory(art.Factory);
        }
    }

    /// <summary>
    /// <see cref="IVisualFactory"/> for pickups, projectiles, the Scherben hazard and the chest: stylised toon-shaded
    /// props built from shared primitive/procedural meshes and cached materials, animated by
    /// <see cref="PropAnimator"/>. Every other key goes to the wrapped factory.
    /// </summary>
    public sealed class PropVisualFactory : IVisualFactory
    {
        readonly IVisualFactory _inner;
        public PropVisualFactory(IVisualFactory inner) { _inner = inner ?? new PrimitiveVisualFactory(); }

        /// <summary>Props are cheap and not pooled; forward so the character factory can recycle its models.</summary>
        public bool Release(SimEntity e, GameObject visual) => _inner.Release(e, visual);

        static readonly Color Gold = new Color(1f, 0.78f, 0.14f);
        static readonly Color Blue = new Color(0.2f, 0.45f, 1f);

        public GameObject Create(SimEntity e, Arena arena)
        {
            GameObject go = null;
            switch (e.VisualKey)
            {
                case "mark": go = Mark(e); break;
                case "bullet": go = Tracer(e, e.VisualColor == Color.white ? new Color(1f, 0.85f, 0.25f) : e.VisualColor); break;
                case "bullet.partner": go = Tracer(e, new Color(0.2f, 0.9f, 1f)); break;
                case "waveshot": go = Wave(e, arena); break;
                case "boss_disc": go = Disc(e); break;
                case "bottle": go = Bottle(e); break;
                case "shard": go = Shards(e, arena); break;
                case "chest": go = Chest(e); break;
                default: return _inner.Create(e, arena);
            }
            return go;
        }

        // ------------------------------------------------------------------ helpers
        static Material Lit(Color c, float outline = 0.8f)
        {
            var s = ToonStyle.Default; s.OutlineWidth = outline;
            return ToonMaterials.Get(c, s, ToonKind.Prop);
        }

        static Material Glow(Color c, float strength = 1.6f, float outline = 0.4f)
        {
            var s = ToonStyle.Default; s.Emission = c * strength; s.Rim = c; s.RimStrength = 1f; s.OutlineWidth = outline;
            s.Outline = c * 0.35f;
            return ToonMaterials.Get(c, s, ToonKind.Emissive);
        }

        static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material m, bool shadow = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos; t.localEulerAngles = euler; t.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return t;
        }

        static Transform MeshPart(Transform parent, Mesh mesh, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos; t.localEulerAngles = euler; t.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.localPosition = pos;
            return t;
        }

        static PropAnimator Anim(GameObject root, PropAnimator.Mode mode, SimEntity e)
        {
            var a = root.AddComponent<PropAnimator>();
            a.Kind = mode; a.Entity = e;
            return a;
        }

        // ------------------------------------------------------------------ pickups / projectiles
        static GameObject Mark(SimEntity e)
        {
            var root = new GameObject("Visual");
            var piv = Pivot(root.transform, "Coin", new Vector3(0f, 0.55f, 0f));
            var gold = Glow(Gold, 0.9f, 0.6f); var face = Glow(Blue, 0.7f, 0.5f); var emb = Glow(new Color(1f, 0.92f, 0.55f), 1.2f, 0f);
            const float d = 0.46f;
            var Z = new Vector3(90f, 0f, 0f);
            Part(piv, PrimitiveType.Cylinder, "Rim", Vector3.zero, Z, new Vector3(d, 0.045f, d), gold);
            Part(piv, PrimitiveType.Cylinder, "Face", Vector3.zero, Z, new Vector3(d * 0.8f, 0.052f, d * 0.8f), face);
            for (int s = -1; s <= 1; s += 2)     // embossed bottle, front and back
            {
                float z = s * 0.058f;
                Part(piv, PrimitiveType.Cube, "BottleBody", new Vector3(0f, -0.04f, z), Vector3.zero, new Vector3(0.09f, 0.15f, 0.012f), emb);
                Part(piv, PrimitiveType.Cube, "BottleNeck", new Vector3(0f, 0.095f, z), Vector3.zero, new Vector3(0.04f, 0.09f, 0.012f), emb);
            }
            var a = Anim(root, PropAnimator.Mode.Coin, e); a.Pivot = piv; a.BaseY = 0.55f;
            return root;
        }

        static GameObject Tracer(SimEntity e, Color c)
        {
            var root = new GameObject("Visual");
            var piv = Pivot(root.transform, "Tracer", new Vector3(0f, 0.8f, 0f));
            var core = Glow(Color.Lerp(c, Color.white, 0.75f), 2.2f, 0f);
            var halo = Glow(c, 1.6f, 0f);
            var X = new Vector3(90f, 0f, 0f);
            Part(piv, PrimitiveType.Capsule, "Halo", Vector3.zero, X, new Vector3(0.24f, 0.25f, 0.24f), halo);
            Part(piv, PrimitiveType.Capsule, "Core", Vector3.zero, X, new Vector3(0.13f, 0.22f, 0.13f), core);
            Part(piv, PrimitiveType.Sphere, "Tail", new Vector3(0f, 0f, -0.34f), Vector3.zero, new Vector3(0.1f, 0.1f, 0.3f), halo);
            Anim(root, PropAnimator.Mode.Tracer, e).Pivot = piv;
            return root;
        }

        static GameObject Wave(SimEntity e, Arena arena)
        {
            var root = new GameObject("Visual");
            float w = Mathf.Clamp(e.Radius * 2f * arena.WorldScale, 1.3f, 3.2f) * Mathf.Max(0.5f, e.VisualScale);
            var piv = Pivot(root.transform, "Wave", new Vector3(0f, 0.7f, 0f));
            var red = e.VisualColor == Color.white ? new Color(1f, 0.12f, 0.2f) : e.VisualColor;
            var inner = Glow(Color.Lerp(red, Color.white, 0.2f), 1.5f, 0f);
            var outer = Glow(red, 1.1f, 0.5f);
            var cres = PropMeshes.Crescent();
            MeshPart(piv, cres, "Outer", Vector3.zero, Vector3.zero, new Vector3(w * 0.6f, 0.3f, w * 0.7f), outer);
            MeshPart(piv, cres, "Inner", new Vector3(0f, 0.05f, 0.04f), Vector3.zero, new Vector3(w * 0.5f, 0.3f, w * 0.5f), inner);
            var a = Anim(root, PropAnimator.Mode.Wave, e); a.Pivot = piv; a.Amp = 1f;
            return root;
        }

        static GameObject Disc(SimEntity e)
        {
            var root = new GameObject("Visual");
            var tilt = Pivot(root.transform, "Tilt", new Vector3(0f, 0.9f, 0f));
            tilt.localEulerAngles = new Vector3(16f, 0f, 0f);
            var spin = Pivot(tilt, "Spin", Vector3.zero);
            var vinyl = Lit(new Color(0.06f, 0.05f, 0.08f), 0.8f);
            var groove = Lit(new Color(0.2f, 0.2f, 0.28f), 0f);
            var label = Glow(new Color(1f, 0.12f, 0.15f), 1.1f, 0.2f);
            var hole = Lit(Color.white, 0f);
            Part(tilt, PrimitiveType.Cylinder, "Halo", new Vector3(0f, -0.03f, 0f), Vector3.zero, new Vector3(0.84f, 0.01f, 0.84f), Glow(new Color(0.6f, 0.05f, 0.08f), 0.9f, 0f));
            Part(spin, PrimitiveType.Cylinder, "Vinyl", Vector3.zero, Vector3.zero, new Vector3(0.8f, 0.02f, 0.8f), vinyl, true);
            Part(spin, PrimitiveType.Cylinder, "Grooves", new Vector3(0f, 0.001f, 0f), Vector3.zero, new Vector3(0.62f, 0.021f, 0.62f), groove);
            Part(spin, PrimitiveType.Cylinder, "Vinyl2", new Vector3(0f, 0.002f, 0f), Vector3.zero, new Vector3(0.56f, 0.022f, 0.56f), vinyl);
            Part(spin, PrimitiveType.Cylinder, "Label", new Vector3(0f, 0.004f, 0f), Vector3.zero, new Vector3(0.28f, 0.024f, 0.28f), label);
            Part(spin, PrimitiveType.Cube, "Notch", new Vector3(0.07f, 0.018f, 0f), Vector3.zero, new Vector3(0.08f, 0.01f, 0.03f), hole);
            var a = Anim(root, PropAnimator.Mode.Disc, e); a.Spin = spin;
            return root;
        }

        static GameObject Bottle(SimEntity e)
        {
            var root = new GameObject("Visual");
            var piv = Pivot(root.transform, "Bottle", new Vector3(0f, 0.5f, 0f));
            var glass = Glow(new Color(0.15f, 0.7f, 0.3f), 0.35f, 0.6f);
            var lab = Lit(new Color(0.95f, 0.9f, 0.7f), 0.3f);
            var cap = Lit(new Color(0.9f, 0.75f, 0.2f), 0.3f);
            var Z = new Vector3(90f, 0f, 0f);     // lie along Z (travel)
            Part(piv, PrimitiveType.Cylinder, "Body", new Vector3(0f, 0f, -0.13f), Z, new Vector3(0.2f, 0.15f, 0.2f), glass, true);
            Part(piv, PrimitiveType.Sphere, "Shoulder", new Vector3(0f, 0f, 0.03f), Vector3.zero, new Vector3(0.2f, 0.2f, 0.18f), glass);
            Part(piv, PrimitiveType.Cylinder, "Neck", new Vector3(0f, 0f, 0.17f), Z, new Vector3(0.085f, 0.1f, 0.085f), glass);
            Part(piv, PrimitiveType.Cylinder, "Cap", new Vector3(0f, 0f, 0.28f), Z, new Vector3(0.1f, 0.02f, 0.1f), cap);
            Part(piv, PrimitiveType.Cylinder, "Label", new Vector3(0f, 0f, -0.12f), Z, new Vector3(0.215f, 0.05f, 0.215f), lab);
            Anim(root, PropAnimator.Mode.Bottle, e).Pivot = piv;
            return root;
        }

        static GameObject Shards(SimEntity e, Arena arena)
        {
            var root = new GameObject("Visual");
            var mesh = PropMeshes.Shard();
            var glass = Glow(new Color(0.65f, 0.9f, 1f), 0.5f, 0.3f);
            var pale = Glow(new Color(0.9f, 0.98f, 1f), 0.9f, 0.3f);
            float seed = Mathf.Abs(e.Position.x * 0.37f + e.Position.y * 0.91f);
            for (int i = 0; i < 5; i++)
            {
                float a = (seed + i * 1.256f) * 1f, r = i == 0 ? 0f : 0.22f + 0.1f * ((i * 7 + (int)seed) % 3);
                var pos = new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r);
                float len = i == 0 ? 0.6f : 0.32f + 0.1f * ((i * 5 + (int)seed) % 3);
                var t = MeshPart(root.transform, mesh, "Shard" + i, pos, new Vector3(-6f + i * 4f, (a * 57.3f * 2.3f) % 360f, 0f), new Vector3(len * 0.8f, len, len), i % 2 == 0 ? glass : pale);
            }
            var glint = MeshPart(root.transform, mesh, "Glint", new Vector3(0.05f, 0.2f, 0f), Vector3.zero, Vector3.one * 0.1f, Glow(Color.white, 3f, 0f));
            var an = Anim(root, PropAnimator.Mode.Shard, e); an.Aux = glint;
            return root;
        }

        static GameObject Chest(SimEntity e)
        {
            var root = new GameObject("Visual");
            var gold = Glow(Gold, 0.35f, 1.0f);
            var dark = Lit(new Color(0.55f, 0.32f, 0.08f), 1.0f);
            var neon = Glow(new Color(0.2f, 1f, 0.9f), 2.2f, 0f);
            var halo = Glow(new Color(1f, 0.7f, 0.1f), 0.35f, 0f);
            var ring = Part(root.transform, PrimitiveType.Cylinder, "GlowRing", new Vector3(0f, 0.015f, 0f), Vector3.zero, new Vector3(2f, 0.02f, 2f), halo);
            // base
            Part(root.transform, PrimitiveType.Cube, "Base", new Vector3(0f, 0.28f, 0f), Vector3.zero, new Vector3(1.25f, 0.56f, 0.85f), gold, true);
            Part(root.transform, PrimitiveType.Cube, "BandL", new Vector3(-0.42f, 0.29f, 0f), Vector3.zero, new Vector3(0.14f, 0.58f, 0.88f), dark);
            Part(root.transform, PrimitiveType.Cube, "BandR", new Vector3(0.42f, 0.29f, 0f), Vector3.zero, new Vector3(0.14f, 0.58f, 0.88f), dark);
            Part(root.transform, PrimitiveType.Cube, "Gap", new Vector3(0f, 0.575f, 0f), Vector3.zero, new Vector3(1.15f, 0.04f, 0.75f), neon);
            // lid (bobs)
            var lid = Pivot(root.transform, "Lid", new Vector3(0f, 0.62f, 0f));
            Part(lid, PrimitiveType.Cube, "LidTop", new Vector3(0f, 0.17f, 0f), Vector3.zero, new Vector3(1.3f, 0.34f, 0.9f), gold, true);
            Part(lid, PrimitiveType.Cube, "LidBandL", new Vector3(-0.42f, 0.18f, 0f), Vector3.zero, new Vector3(0.14f, 0.36f, 0.93f), dark);
            Part(lid, PrimitiveType.Cube, "LidBandR", new Vector3(0.42f, 0.18f, 0f), Vector3.zero, new Vector3(0.14f, 0.36f, 0.93f), dark);
            Part(lid, PrimitiveType.Cube, "Lock", new Vector3(0f, 0.04f, -0.46f), Vector3.zero, new Vector3(0.2f, 0.22f, 0.05f), neon);
            // floating "!"
            var bang = Pivot(root.transform, "Bang", new Vector3(0f, 1.6f, 0f));
            Part(bang, PrimitiveType.Capsule, "Bar", new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.3f, 0.36f, 0.3f), neon);
            Part(bang, PrimitiveType.Sphere, "Dot", new Vector3(0f, -0.28f, 0f), Vector3.zero, new Vector3(0.32f, 0.32f, 0.32f), neon);
            // light
            var lg = new GameObject("Glow").AddComponent<Light>();
            lg.transform.SetParent(root.transform, false); lg.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            lg.type = LightType.Point; lg.color = new Color(1f, 0.85f, 0.35f); lg.range = 6f; lg.intensity = 2f; lg.shadows = LightShadows.None;
            var a = Anim(root, PropAnimator.Mode.Chest, e);
            a.Pivot = lid; a.Aux = bang; a.Aux2 = ring; a.GlowLight = lg;
            return root;
        }
    }
}
