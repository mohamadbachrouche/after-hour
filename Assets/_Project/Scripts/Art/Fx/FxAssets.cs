using UnityEngine;

namespace AfterHour.Art.Fx
{
    /// <summary>
    /// Shared resources of the club VFX: the additive / alpha material templates from Resources/Fx (so the
    /// shader survives player builds), procedurally generated soft textures and the flat quad / cone
    /// meshes. Everything is created once; effects clone materials from the templates, never the shader.
    /// </summary>
    public static class FxAssets
    {
        static Material _add, _alpha;
        static Texture2D _soft, _ring, _streak;
        static Mesh _quad, _cone;

        public static Texture2D Soft { get { if (_soft == null) _soft = MakeTex(64, (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return Mathf.Pow(Mathf.Clamp01(1f - r), 2f); }); return _soft; } }

        /// <summary>Thin annulus peaking at 0.9 of the radius (blast rings, markers).</summary>
        public static Texture2D Ring
        {
            get
            {
                if (_ring == null) _ring = MakeTex(128, (u, v) =>
                {
                    float r = Mathf.Sqrt(u * u + v * v);
                    float d = Mathf.Abs(r - 0.9f) / 0.1f;
                    float edge = Mathf.Clamp01(1f - d); edge *= edge;
                    float haze = Mathf.Clamp01(1f - r) * 0.12f;
                    return Mathf.Clamp01(edge + haze);
                });
                return _ring;
            }
        }

        /// <summary>Bright centre line fading to the sides along v (lasers, telegraph lines).</summary>
        public static Texture2D Streak { get { if (_streak == null) _streak = MakeTex(32, (u, v) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 1.6f)); return _streak; } }

        static Texture2D MakeTex(int n, System.Func<float, float, float> f)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "FxTex" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float a = Mathf.Clamp01(f((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f));
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, b);
                }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        static Material Template(bool additive)
        {
            var m = Resources.Load<Material>(additive ? "Fx/FxAdditive" : "Fx/FxAlpha");
            if (m != null) return m;
            // editor / test fallback only (builds always have the Resources material)
            var sh = Shader.Find("AfterHour/FxUnlit");
            m = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", additive ? 1 : 10);
            return m;
        }

        /// <summary>A fresh material instance (additive or alpha) using <paramref name="tex"/>.</summary>
        public static Material Clone(bool additive, Texture tex)
        {
            if (additive) { if (_add == null) _add = Template(true); }
            else if (_alpha == null) _alpha = Template(false);
            var m = new Material(additive ? _add : _alpha) { mainTexture = tex };
            m.name = (additive ? "FxAdd_" : "FxAlpha_") + (tex != null ? tex.name : "none");
            return m;
        }

        /// <summary>Flat unit quad on the XZ plane (y up), centred, with white vertex colours.</summary>
        public static Mesh Quad
        {
            get
            {
                if (_quad != null) return _quad;
                _quad = new Mesh { name = "FxQuad" };
                _quad.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) };
                _quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                _quad.colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
                _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                _quad.RecalculateBounds();
                return _quad;
            }
        }

        /// <summary>Open cone: apex at the origin, base (radius 1) at z = 1; alpha fades apex (strong) to base.</summary>
        public static Mesh Cone
        {
            get
            {
                if (_cone != null) return _cone;
                const int seg = 14;
                var v = new Vector3[seg + 2]; var c = new Color32[seg + 2]; var tri = new int[seg * 3];
                v[0] = Vector3.zero; c[0] = new Color32(255, 255, 255, 130);
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    v[1 + i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 1f); c[1 + i] = new Color32(255, 255, 255, 40);
                }
                for (int i = 0; i < seg; i++) { tri[i * 3] = 0; tri[i * 3 + 1] = 1 + i; tri[i * 3 + 2] = 2 + i; }
                _cone = new Mesh { name = "FxCone", vertices = v, colors32 = c, triangles = tri, uv = new Vector2[seg + 2] };
                _cone.RecalculateBounds();
                return _cone;
            }
        }

        /// <summary>Creates a mesh renderer object with an FX material (clone).</summary>
        public static MeshRenderer MakeMeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return r;
        }
    }
}
