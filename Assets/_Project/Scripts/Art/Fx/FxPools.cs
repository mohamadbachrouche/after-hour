using AfterHour.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace AfterHour.Art.Fx
{
    /// <summary>
    /// Shared particle system driven only through <c>Emit</c> (no emission module): one per effect family
    /// (sparks, mist, dust, glow, confetti, shards, smoke) so spawning a hit effect never allocates or
    /// creates objects. World-space simulation, fade-out and size curve configured once in code.
    /// </summary>
    public sealed class FxEmitter
    {
        readonly ParticleSystem _ps;
        ParticleSystem.EmitParams _ep;

        public FxEmitter(string name, Transform parent, bool additive, int max, float gravity, float endScale)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = false; main.loop = true;
            main.maxParticles = max; main.gravityModifier = gravity; main.startLifetime = 1f; main.startSize = 1f; main.duration = 5f;
            var em = _ps.emission; em.enabled = false;
            var sh = _ps.shape; sh.enabled = false;
            var col = _ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var sz = _ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, endScale)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FxAssets.Clone(additive, FxAssets.Soft);
            r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _ps.Play();
        }

        public void Emit(Vector3 pos, Vector3 vel, Color c, float size, float life)
        {
            _ep.position = pos; _ep.velocity = vel; _ep.startColor = c; _ep.startSize = size; _ep.startLifetime = life;
            _ps.Emit(_ep, 1);
        }
    }

    /// <summary>One flat pooled effect on the floor: a soft / streak quad (<see cref="Quad"/>) or a ring / arc mesh.</summary>
    public sealed class FloorFx
    {
        public enum Kind { Expand, Fade, Pulse, Line, LinePulse, Contract, Arc, Follow }
        public bool On;
        public Kind Type;
        public float T0, Dur;
        public Vector3 A, B;              // centre (or line start) / line end, world
        public float Rx, Aspect = 0.65f, Width = 0.3f, W2;   // ellipse radius, z squash, ring/line thickness
        public float A0, A1, Trail, SweepT;                  // arc angles (world XZ), trail gradient power, sweep time
        public Color C;
        public float Alpha = 1f;
        public SimEntity Follow;
        public int Tag;                                       // follow flavour: 1 bass ring, 2 toxic, 3 elite
        public Transform Tr; public MeshRenderer Rend; public Material Mat;
        public Mesh Mesh;                                     // ring / arc only
    }

    /// <summary>
    /// Pool of <see cref="FloorFx"/> of one family. Quad pools use the shared unit quad (soft discs, streak
    /// lines); mesh pools rewrite a preallocated annulus strip every frame so rings keep a constant thickness
    /// at any radius (needed for the 20 m bass ring). Nothing is allocated after construction.
    /// </summary>
    public sealed class FloorPool
    {
        const int Seg = 48;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        public readonly FloorFx[] Items;
        readonly bool _mesh;
        int _next;
        Vector3[] _v; Color32[] _col;

        public FloorPool(string name, Transform parent, int count, bool additive, Texture tex, bool mesh)
        {
            _mesh = mesh;
            Items = new FloorFx[count];
            var root = new GameObject(name).transform; root.SetParent(parent, false);
            int[] tri = null;
            if (mesh)
            {
                _v = new Vector3[3 * (Seg + 1)]; _col = new Color32[3 * (Seg + 1)];
                tri = new int[Seg * 12];
                int t = 0;
                for (int i = 0; i < Seg; i++)
                    for (int row = 0; row < 2; row++)
                    {
                        int a = i * 3 + row, b = a + 1, c = a + 3, d = a + 4;
                        tri[t++] = a; tri[t++] = b; tri[t++] = c; tri[t++] = b; tri[t++] = d; tri[t++] = c;
                    }
            }
            for (int i = 0; i < count; i++)
            {
                var f = new FloorFx { Mat = FxAssets.Clone(additive, tex) };
                if (mesh)
                {
                    f.Mesh = new Mesh { name = "FxRing" };
                    f.Mesh.MarkDynamic();
                    f.Mesh.SetVertices(new Vector3[3 * (Seg + 1)]);
                    f.Mesh.SetTriangles(tri, 0);
                    f.Mesh.bounds = new Bounds(Vector3.zero, new Vector3(2000f, 2f, 2000f));
                    f.Rend = FxAssets.MakeMeshObject("Ring", root, f.Mesh, f.Mat);
                }
                else f.Rend = FxAssets.MakeMeshObject("Fx", root, FxAssets.Quad, f.Mat);
                f.Tr = f.Rend.transform; f.Rend.enabled = false;
                Items[i] = f;
            }
        }

        /// <summary>Returns a free item (or recycles the oldest) reset for a new effect.</summary>
        public FloorFx Take(FloorFx.Kind type, float dur, Color c)
        {
            FloorFx f = null;
            for (int i = 0; i < Items.Length; i++) if (!Items[(_next + i) % Items.Length].On) { f = Items[(_next + i) % Items.Length]; _next = (_next + i + 1) % Items.Length; break; }
            if (f == null) { f = Items[_next]; _next = (_next + 1) % Items.Length; }
            f.On = true; f.Type = type; f.T0 = Time.time; f.Dur = dur; f.C = c; f.Alpha = 1f; f.Follow = null; f.Tag = 0;
            f.Aspect = 0.65f; f.Width = 0.3f; f.Trail = 0f; f.SweepT = 0f; f.A0 = 0f; f.A1 = Mathf.PI * 2f; f.Rx = 1f;
            f.Rend.enabled = true;
            return f;
        }

        public FloorFx FindFollow(SimEntity e)
        {
            for (int i = 0; i < Items.Length; i++) if (Items[i].On && Items[i].Follow == e) return Items[i];
            return null;
        }

        public void Update(float now)
        {
            for (int i = 0; i < Items.Length; i++)
            {
                var f = Items[i];
                if (!f.On) continue;
                float t = now - f.T0;
                float k = f.Dur > 0f ? t / f.Dur : 0f;
                if (f.Type != FloorFx.Kind.Follow && k >= 1f) { Off(f); continue; }
                float alpha = f.Alpha, rx = f.Rx, w = f.Width, a0 = f.A0, a1 = f.A1;
                Vector3 pos = f.A;
                switch (f.Type)
                {
                    case FloorFx.Kind.Expand: rx = f.Rx * (1f - (1f - k) * (1f - k)); alpha *= 1f - k; w = f.Width * (1f - 0.6f * k) + 0.05f; break;
                    case FloorFx.Kind.Fade: alpha *= 1f - k; break;
                    case FloorFx.Kind.Pulse: alpha *= 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * 16f)) * (0.5f + 0.5f * k); break;
                    case FloorFx.Kind.Contract: rx = Mathf.Lerp(f.Rx * 2.2f, f.Rx, k); alpha *= 0.35f + 0.65f * k; break;
                    case FloorFx.Kind.LinePulse: alpha *= (0.25f + 0.6f * k) * (0.7f + 0.3f * Mathf.Sin(t * 30f)); w = f.Width * (0.35f + 0.65f * k); break;
                    case FloorFx.Kind.Line: alpha *= 1f - k * k; w = f.Width * (1f - 0.7f * k); break;
                    case FloorFx.Kind.Arc:
                        {
                            float head = f.SweepT > 0f ? 1f - Mathf.Pow(1f - Mathf.Clamp01(t / f.SweepT), 2f) : 1f;
                            a1 = f.A0 + (f.A1 - f.A0) * head;
                            float fade = f.SweepT > 0f ? Mathf.Clamp01((t - f.SweepT) / Mathf.Max(0.01f, f.Dur - f.SweepT)) : k;
                            alpha *= 1f - fade;
                            break;
                        }
                    case FloorFx.Kind.Follow:
                        if (f.Follow == null || f.Follow.Removed || (f.Follow is HostileBody hb && hb.Dying)) { Off(f); continue; }
                        break;
                }
                f.Mat.SetColor(ColorId, new Color(f.C.r, f.C.g, f.C.b, f.C.a * alpha));
                if (_mesh) BuildRing(f, pos, rx, w, a0, a1);
                else
                {
                    if (f.Type == FloorFx.Kind.Line || f.Type == FloorFx.Kind.LinePulse)
                    {
                        var d = f.B - f.A; d.y = 0f;
                        float len = d.magnitude;
                        f.Tr.position = (f.A + f.B) * 0.5f;
                        f.Tr.rotation = Quaternion.Euler(0f, Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg, 0f);
                        f.Tr.localScale = new Vector3(len, 1f, Mathf.Max(0.01f, w));
                    }
                    else
                    {
                        f.Tr.position = pos;
                        f.Tr.rotation = Quaternion.identity;
                        f.Tr.localScale = new Vector3(rx * 2f, 1f, rx * 2f * f.Aspect);
                    }
                }
            }
        }

        static void Off(FloorFx f) { f.On = false; f.Rend.enabled = false; f.Follow = null; }

        void BuildRing(FloorFx f, Vector3 centre, float rx, float w, float a0, float a1)
        {
            f.Tr.position = centre; f.Tr.rotation = Quaternion.identity; f.Tr.localScale = Vector3.one;
            float inner = Mathf.Max(0.001f, rx - w), outer = rx + w;
            for (int i = 0; i <= Seg; i++)
            {
                float fr = i / (float)Seg, ang = a0 + (a1 - a0) * fr;
                float ux = Mathf.Cos(ang), uz = Mathf.Sin(ang) * f.Aspect;
                float along = f.Trail > 0f ? Mathf.Pow(fr, f.Trail) : 1f;
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * along), 0, 255);
                int o = i * 3;
                _v[o] = new Vector3(ux * inner, 0f, uz * inner); _col[o] = new Color32(255, 255, 255, 0);
                _v[o + 1] = new Vector3(ux * rx, 0f, uz * rx); _col[o + 1] = new Color32(255, 255, 255, a);
                _v[o + 2] = new Vector3(ux * outer, 0f, uz * outer); _col[o + 2] = new Color32(255, 255, 255, (byte)(a / 3));
            }
            f.Mesh.SetVertices(_v); f.Mesh.SetColors(_col);
        }
    }
}
