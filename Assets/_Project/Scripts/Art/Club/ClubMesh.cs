using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Art.Club
{
    /// <summary>
    /// Collects boxes, cylinders, quads and prisms per material and bakes them into one mesh per material.
    /// Why: the club has thousands of tiny props (bottles, tiles, clutter) but must stay at a few dozen draw calls.
    /// All coordinates are club-local metres (Y up). Winding is derived from the requested facing direction,
    /// so callers never worry about vertex order.
    /// </summary>
    public sealed class MeshBatch
    {
        sealed class Acc
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();
        }

        readonly Dictionary<Material, Acc> _acc = new Dictionary<Material, Acc>();
        public int Triangles { get; private set; }

        Acc Get(Material m) { if (!_acc.TryGetValue(m, out var a)) _acc[m] = a = new Acc(); return a; }

        static int Vert(Acc a, Vector3 p, Vector3 n, Vector2 uv) { a.V.Add(p); a.N.Add(n); a.UV.Add(uv); return a.V.Count - 1; }

        void Tri(Acc a, int i0, int i1, int i2, Vector3 facing)
        {
            var n = Vector3.Cross(a.V[i1] - a.V[i0], a.V[i2] - a.V[i0]);
            if (Vector3.Dot(n, facing) >= 0f) { a.T.Add(i0); a.T.Add(i1); a.T.Add(i2); }
            else { a.T.Add(i0); a.T.Add(i2); a.T.Add(i1); }
            Triangles++;
        }

        /// <summary>Flat quad with explicit corners and UVs, front face towards <paramref name="facing"/>.</summary>
        public void Quad(Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, Vector3 facing)
        {
            var a = Get(m);
            var n = Vector3.Cross(p1 - p0, p3 - p0).normalized;
            if (Vector3.Dot(n, facing) < 0f) n = -n;
            int i0 = Vert(a, p0, n, u0), i1 = Vert(a, p1, n, u1), i2 = Vert(a, p2, n, u2), i3 = Vert(a, p3, n, u3);
            Tri(a, i0, i1, i2, facing); Tri(a, i0, i2, i3, facing);
        }

        /// <summary>Quad from centre + two half-extent vectors, UV rect (x,y,w,h).</summary>
        public void Quad(Material m, Vector3 c, Vector3 halfU, Vector3 halfV, Vector4 uvRect, Vector3 facing)
        {
            Quad(m, c - halfU - halfV, c + halfU - halfV, c + halfU + halfV, c - halfU + halfV,
                new Vector2(uvRect.x, uvRect.y), new Vector2(uvRect.x + uvRect.z, uvRect.y), new Vector2(uvRect.x + uvRect.z, uvRect.y + uvRect.w), new Vector2(uvRect.x, uvRect.y + uvRect.w), facing);
        }

        /// <summary>Oriented box (6 flat faces, UV 0..1 per face).</summary>
        public void Box(Material m, Vector3 centre, Vector3 size, Quaternion rot)
        {
            var h = size * 0.5f;
            Face(m, centre, rot, Vector3.right, Vector3.up, Vector3.forward, h);
            Face(m, centre, rot, Vector3.left, Vector3.up, Vector3.forward, h);
            Face(m, centre, rot, Vector3.up, Vector3.right, Vector3.forward, h);
            Face(m, centre, rot, Vector3.down, Vector3.right, Vector3.forward, h);
            Face(m, centre, rot, Vector3.forward, Vector3.right, Vector3.up, h);
            Face(m, centre, rot, Vector3.back, Vector3.right, Vector3.up, h);
        }

        void Face(Material m, Vector3 c, Quaternion rot, Vector3 n, Vector3 u, Vector3 v, Vector3 h)
        {
            var fc = c + rot * Vector3.Scale(n, h);
            Quad(m, fc, rot * Vector3.Scale(u, h), rot * Vector3.Scale(v, h), new Vector4(0, 0, 1, 1), rot * n);
        }

        /// <summary>Cylinder around the local Y axis of <paramref name="rot"/>; <paramref name="centre"/> is the middle.</summary>
        public void Cylinder(Material m, Vector3 centre, float radius, float height, Quaternion rot, int seg = 10, bool caps = true, float topRadius = -1f)
        {
            var a = Get(m);
            float rt = topRadius < 0f ? radius : topRadius;
            float hh = height * 0.5f;
            var ring0 = new int[seg + 1]; var ring1 = new int[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float ang = i / (float)seg * Mathf.PI * 2f; var d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var nrm = rot * d;
                ring0[i] = Vert(a, centre + rot * (d * radius + Vector3.down * hh), nrm, new Vector2(i / (float)seg, 0f));
                ring1[i] = Vert(a, centre + rot * (d * rt + Vector3.up * hh), nrm, new Vector2(i / (float)seg, 1f));
            }
            for (int i = 0; i < seg; i++)
            {
                var fac = a.N[ring0[i]] + a.N[ring0[i + 1]];
                Tri(a, ring0[i], ring0[i + 1], ring1[i + 1], fac); Tri(a, ring0[i], ring1[i + 1], ring1[i], fac);
            }
            if (!caps) return;
            for (int side = 0; side < 2; side++)
            {
                float y = side == 0 ? -hh : hh; float r = side == 0 ? radius : rt;
                var up = rot * (side == 0 ? Vector3.down : Vector3.up);
                if (r <= 0.0001f) continue;
                int c0 = Vert(a, centre + rot * new Vector3(0, y, 0), up, new Vector2(0.5f, 0.5f));
                var ids = new int[seg + 1];
                for (int i = 0; i <= seg; i++)
                {
                    float ang = i / (float)seg * Mathf.PI * 2f; var d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    ids[i] = Vert(a, centre + rot * (d * r + new Vector3(0, y, 0)), up, new Vector2(0.5f + d.x * 0.5f, 0.5f + d.z * 0.5f));
                }
                for (int i = 0; i < seg; i++) Tri(a, c0, ids[i], ids[i + 1], up);
            }
        }

        /// <summary>Convex polygon prism (outline in XZ, metres) from y0 to y1, e.g. the coffin.</summary>
        public void Prism(Material m, IList<Vector2> outline, float y0, float y1)
        {
            var a = Get(m); int n = outline.Count;
            var c = Vector2.zero; for (int i = 0; i < n; i++) c += outline[i]; c /= n;
            for (int side = 0; side < 2; side++)
            {
                float y = side == 0 ? y0 : y1; var nn = side == 0 ? Vector3.down : Vector3.up;
                int ci = Vert(a, new Vector3(c.x, y, c.y), nn, Vector2.zero);
                var ids = new int[n];
                for (int i = 0; i < n; i++) ids[i] = Vert(a, new Vector3(outline[i].x, y, outline[i].y), nn, outline[i]);
                for (int i = 0; i < n; i++) Tri(a, ci, ids[i], ids[(i + 1) % n], nn);
            }
            for (int i = 0; i < n; i++)
            {
                var p = outline[i]; var q = outline[(i + 1) % n];
                var mid = new Vector3((p.x + q.x) * 0.5f - c.x, 0, (p.y + q.y) * 0.5f - c.y);
                Quad(m, new Vector3(p.x, y0, p.y), new Vector3(q.x, y0, q.y), new Vector3(q.x, y1, q.y), new Vector3(p.x, y1, p.y),
                    Vector2.zero, Vector2.right, Vector2.one, Vector2.up, mid);
            }
        }

        /// <summary>Bakes one mesh + renderer per material under <paramref name="parent"/>.</summary>
        public List<GameObject> Build(Transform parent, string namePrefix)
        {
            var list = new List<GameObject>();
            foreach (var kv in _acc)
            {
                if (kv.Value.V.Count == 0) continue;
                var go = new GameObject(namePrefix + "_" + kv.Key.name);
                go.transform.SetParent(parent, false);
                var mesh = new Mesh { name = go.name };
                if (kv.Value.V.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(kv.Value.V); mesh.SetNormals(kv.Value.N); mesh.SetUVs(0, kv.Value.UV); mesh.SetTriangles(kv.Value.T, 0);
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = kv.Key;
                r.receiveShadows = true;
                if (kv.Key.name.Contains("Unlit")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.isStatic = true;
                list.Add(go);
            }
            _acc.Clear();
            return list;
        }
    }
}
