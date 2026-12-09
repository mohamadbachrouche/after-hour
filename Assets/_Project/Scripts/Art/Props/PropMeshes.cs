using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Art.Props
{
    /// <summary>
    /// Procedural meshes (built once, shared by all instances) for the small-object art: the red crescent wave
    /// and the glass shard. Flat-shaded triangles whose winding is fixed from an "outward" hint, so the
    /// shapes never depend on hand-checked vertex order.
    /// </summary>
    public static class PropMeshes
    {
        static Mesh _crescent, _shard;

        static void Tri(List<Vector3> v, List<int> t, List<Vector3> n, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            var nrm = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(nrm, outward) < 0f) { var x = b; b = c; c = x; nrm = -nrm; }
            nrm.Normalize();
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); n.Add(nrm); n.Add(nrm); n.Add(nrm);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        static Mesh Finish(string name, List<Vector3> v, List<int> t, List<Vector3> n)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Unit crescent in the XZ plane, convex towards +Z (travel direction), +-0.5 thick in Y.</summary>
        public static Mesh Crescent()
        {
            if (_crescent != null) return _crescent;
            const int N = 14; const float half = 70f * Mathf.Deg2Rad;
            var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>();
            var o = new Vector3[N + 1]; var inn = new Vector3[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float u = (i / (float)N) * 2f - 1f;
                float x = Mathf.Sin(u * half), z = Mathf.Cos(u * half);
                float th = 0.55f * Mathf.Pow(1f - u * u, 0.8f);
                o[i] = new Vector3(x, 0f, z - 0.3f);
                inn[i] = new Vector3(x * 0.92f, 0f, z - 0.3f - th);
            }
            Vector3 up = Vector3.up * 0.5f, dn = Vector3.down * 0.5f;
            for (int i = 0; i < N; i++)
            {
                Tri(v, t, n, o[i] + up, o[i + 1] + up, inn[i + 1] + up, Vector3.up);
                Tri(v, t, n, o[i] + up, inn[i + 1] + up, inn[i] + up, Vector3.up);
                Tri(v, t, n, o[i] + dn, o[i + 1] + dn, inn[i + 1] + dn, Vector3.down);
                Tri(v, t, n, o[i] + dn, inn[i + 1] + dn, inn[i] + dn, Vector3.down);
                var oc = (o[i] + o[i + 1]) * 0.5f; var ic = (inn[i] + inn[i + 1]) * 0.5f;
                var oOut = new Vector3(oc.x, 0, oc.z + 0.3f); var iOut = -new Vector3(ic.x, 0, ic.z + 0.3f);
                Tri(v, t, n, o[i] + up, o[i + 1] + up, o[i + 1] + dn, oOut);
                Tri(v, t, n, o[i] + up, o[i + 1] + dn, o[i] + dn, oOut);
                Tri(v, t, n, inn[i] + up, inn[i + 1] + up, inn[i + 1] + dn, iOut);
                Tri(v, t, n, inn[i] + up, inn[i + 1] + dn, inn[i] + dn, iOut);
            }
            return _crescent = Finish("PropCrescent", v, t, n);
        }

        /// <summary>Unit glass shard: a flat, stretched bipyramid lying along +Z, about 1 long.</summary>
        public static Mesh Shard()
        {
            if (_shard != null) return _shard;
            var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>();
            var tip = new Vector3(0f, 0.04f, 0.5f); var back = new Vector3(0.05f, 0.0f, -0.5f);
            var l = new Vector3(-0.22f, 0f, -0.05f); var r = new Vector3(0.2f, 0f, 0.1f);
            var topP = new Vector3(0f, 0.16f, 0f); var botP = new Vector3(0f, -0.02f, 0f);
            Vector3[] ring = { tip, r, back, l };
            for (int i = 0; i < 4; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % 4];
                Tri(v, t, n, a, b, topP, (a + b + topP) / 3f);
                Tri(v, t, n, a, b, botP, (a + b + botP) / 3f - new Vector3(0, 0.1f, 0));
            }
            return _shard = Finish("PropShard", v, t, n);
        }
    }
}
