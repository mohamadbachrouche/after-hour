using System.Collections.Generic;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Phaser <c>Graphics</c> in Unity: an immediate-mode shape list (fillRect, fillCircle, fillEllipse, fillTriangle,
    /// fillPoints, strokes, lines, arcs) rebuilt into one vertex-coloured mesh whenever it changes. Coordinates are
    /// canvas pixels relative to (<see cref="X"/>, <see cref="Y"/>), y down, exactly like the original's
    /// <c>this.add.graphics()</c>; depth and blend mode as in Phaser. Typical per-frame use: <c>Clear()</c>, draw, (auto
    /// rebuilt in LateUpdate). Why: the original draws light beams, rings, telegraphs, bars and effects with Graphics.
    /// </summary>
    public sealed class PGraphics : MonoBehaviour
    {
        public float X, Y, Depth, Alpha = 1f;
        public bool Visible = true;
        public PBlend Blend = PBlend.Normal;

        Arena _arena;
        Mesh _mesh;
        MeshRenderer _mr;
        readonly List<Vector3> _v = new List<Vector3>(512);
        readonly List<Color> _c = new List<Color>(512);
        readonly List<int> _i = new List<int>(1024);
        readonly List<Color> _ca = new List<Color>(512);
        float _appliedAlpha = 1f;
        Color _fill = Color.white, _line = Color.white;
        float _lineW = 1f;
        bool _dirty = true;
        PBlend _appliedBlend = (PBlend)(-1);
        float _s = 0.05f;
        // path (beginPath/moveTo/lineTo/arc)
        readonly List<Vector2> _path = new List<Vector2>(64);

        public static PGraphics Create(Transform parent, Arena arena, float depth = 0f, PBlend blend = PBlend.Normal, string name = "Graphics")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<PGraphics>();
            g._arena = arena; g.Depth = depth; g.Blend = blend;
            g._s = arena != null ? arena.WorldScale : 0.05f;
            g._mesh = new Mesh { name = name };
            g._mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = g._mesh;
            g._mr = go.AddComponent<MeshRenderer>();
            g._mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g._mr.receiveShadows = false;
            g.Place();
            return g;
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

        // ------------------------------------------------------------------ style
        public PGraphics Clear() { _v.Clear(); _c.Clear(); _i.Clear(); _path.Clear(); _dirty = true; return this; }
        public PGraphics FillStyle(int hex, float alpha = 1f) { _fill = Px.Rgb(hex, alpha); return this; }
        public PGraphics FillStyle(Color c) { _fill = c; return this; }
        public PGraphics LineStyle(float width, int hex, float alpha = 1f) { _lineW = width; _line = Px.Rgb(hex, alpha); return this; }
        public PGraphics LineStyle(float width, Color c) { _lineW = width; _line = c; return this; }

        // ------------------------------------------------------------------ fills
        public PGraphics FillRect(float x, float y, float w, float h)
        {
            int b = _v.Count;
            AddV(x, y, _fill); AddV(x + w, y, _fill); AddV(x + w, y + h, _fill); AddV(x, y + h, _fill);
            Tri(b, b + 1, b + 2); Tri(b, b + 2, b + 3);
            return this;
        }

        public PGraphics FillTriangle(float x0, float y0, float x1, float y1, float x2, float y2)
        {
            int b = _v.Count;
            AddV(x0, y0, _fill); AddV(x1, y1, _fill); AddV(x2, y2, _fill);
            Tri(b, b + 1, b + 2);
            return this;
        }

        /// <summary>Filled triangle with a colour per corner (gradient beams).</summary>
        public PGraphics FillTriangleColors(float x0, float y0, Color c0, float x1, float y1, Color c1, float x2, float y2, Color c2)
        {
            int b = _v.Count;
            AddV(x0, y0, c0); AddV(x1, y1, c1); AddV(x2, y2, c2);
            Tri(b, b + 1, b + 2);
            return this;
        }

        public PGraphics FillCircle(float x, float y, float r) => FillEllipse(x, y, r * 2f, r * 2f);

        /// <summary>Phaser fillEllipse: centre x/y, full width/height.</summary>
        public PGraphics FillEllipse(float x, float y, float w, float h, int segments = 0)
        {
            float rx = w * 0.5f, ry = h * 0.5f;
            int n = segments > 0 ? segments : Segs(Mathf.Max(rx, ry));
            int c = _v.Count;
            AddV(x, y, _fill);
            for (int k = 0; k <= n; k++)
            {
                float a = k * Mathf.PI * 2f / n;
                AddV(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry, _fill);
                if (k > 0) Tri(c, c + k, c + k + 1);
            }
            return this;
        }

        /// <summary>Convex or simple polygon (fan from the first point), Phaser fillPoints.</summary>
        public PGraphics FillPoints(IList<Vector2> pts)
        {
            if (pts == null || pts.Count < 3) return this;
            int b = _v.Count;
            for (int k = 0; k < pts.Count; k++) AddV(pts[k].x, pts[k].y, _fill);
            for (int k = 1; k < pts.Count - 1; k++) Tri(b, b + k, b + k + 1);
            return this;
        }

        /// <summary>Pie slice / arc fill from angle a0 to a1 (radians, clockwise on screen like Phaser).</summary>
        public PGraphics FillSlice(float x, float y, float r, float a0, float a1)
        {
            int n = Mathf.Max(3, Mathf.CeilToInt(Segs(r) * Mathf.Abs(a1 - a0) / (Mathf.PI * 2f)));
            int c = _v.Count;
            AddV(x, y, _fill);
            for (int k = 0; k <= n; k++)
            {
                float a = Mathf.Lerp(a0, a1, k / (float)n);
                AddV(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, _fill);
                if (k > 0) Tri(c, c + k, c + k + 1);
            }
            return this;
        }

        // ------------------------------------------------------------------ strokes
        public PGraphics LineBetween(float x0, float y0, float x1, float y1)
        {
            var d = new Vector2(x1 - x0, y1 - y0);
            float len = d.magnitude; if (len < 1e-4f) return this;
            var n = new Vector2(-d.y, d.x) / len * (_lineW * 0.5f);
            int b = _v.Count;
            AddV(x0 + n.x, y0 + n.y, _line); AddV(x1 + n.x, y1 + n.y, _line); AddV(x1 - n.x, y1 - n.y, _line); AddV(x0 - n.x, y0 - n.y, _line);
            Tri(b, b + 1, b + 2); Tri(b, b + 2, b + 3);
            return this;
        }

        public PGraphics StrokeRect(float x, float y, float w, float h)
        {
            float t = _lineW, hw = t * 0.5f;
            var f = _fill; _fill = _line;
            FillRect(x - hw, y - hw, w + t, t); FillRect(x - hw, y + h - hw, w + t, t);
            FillRect(x - hw, y + hw, t, h - t); FillRect(x + w - hw, y + hw, t, h - t);
            _fill = f;
            return this;
        }

        public PGraphics StrokeCircle(float x, float y, float r) => StrokeEllipse(x, y, r * 2f, r * 2f);

        public PGraphics StrokeEllipse(float x, float y, float w, float h, int segments = 0)
        {
            float rx = w * 0.5f, ry = h * 0.5f, hw = _lineW * 0.5f;
            int n = segments > 0 ? segments : Segs(Mathf.Max(rx, ry));
            int b = _v.Count;
            for (int k = 0; k <= n; k++)
            {
                float a = k * Mathf.PI * 2f / n, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                AddV(x + cs * (rx + hw), y + sn * (ry + hw), _line);
                AddV(x + cs * Mathf.Max(0f, rx - hw), y + sn * Mathf.Max(0f, ry - hw), _line);
                if (k > 0) { int p = b + (k - 1) * 2; Tri(p, p + 2, p + 3); Tri(p, p + 3, p + 1); }
            }
            return this;
        }

        /// <summary>Arc outline from a0 to a1 (radians).</summary>
        public PGraphics StrokeArc(float x, float y, float r, float a0, float a1)
        {
            float hw = _lineW * 0.5f;
            int n = Mathf.Max(2, Mathf.CeilToInt(Segs(r) * Mathf.Abs(a1 - a0) / (Mathf.PI * 2f)));
            int b = _v.Count;
            for (int k = 0; k <= n; k++)
            {
                float a = Mathf.Lerp(a0, a1, k / (float)n), cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                AddV(x + cs * (r + hw), y + sn * (r + hw), _line);
                AddV(x + cs * Mathf.Max(0f, r - hw), y + sn * Mathf.Max(0f, r - hw), _line);
                if (k > 0) { int p = b + (k - 1) * 2; Tri(p, p + 2, p + 3); Tri(p, p + 3, p + 1); }
            }
            return this;
        }

        // ------------------------------------------------------------------ paths
        public PGraphics BeginPath() { _path.Clear(); return this; }
        public PGraphics MoveTo(float x, float y) { _path.Clear(); _path.Add(new Vector2(x, y)); return this; }
        public PGraphics LineTo(float x, float y) { _path.Add(new Vector2(x, y)); return this; }
        public PGraphics Arc(float x, float y, float r, float a0, float a1, bool anticlockwise = false)
        {
            if (anticlockwise && a1 > a0) a1 -= Mathf.PI * 2f;
            if (!anticlockwise && a1 < a0) a1 += Mathf.PI * 2f;
            int n = Mathf.Max(2, Mathf.CeilToInt(Segs(r) * Mathf.Abs(a1 - a0) / (Mathf.PI * 2f)));
            for (int k = 0; k <= n; k++) { float a = Mathf.Lerp(a0, a1, k / (float)n); _path.Add(new Vector2(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r)); }
            return this;
        }
        public PGraphics FillPath() { FillPoints(_path); return this; }
        public PGraphics StrokePath(bool close = false)
        {
            for (int k = 1; k < _path.Count; k++) LineBetween(_path[k - 1].x, _path[k - 1].y, _path[k].x, _path[k].y);
            if (close && _path.Count > 2) LineBetween(_path[_path.Count - 1].x, _path[_path.Count - 1].y, _path[0].x, _path[0].y);
            return this;
        }

        // ------------------------------------------------------------------ internals
        static int Segs(float r) => Mathf.Clamp(Mathf.CeilToInt(r * 1.2f), 12, 96);

        void AddV(float x, float y, Color c)
        {
            // local space: canvas px → metres on the XZ plane (y down → -z)
            _v.Add(new Vector3(x * _s, 0f, -y * _s));
            _c.Add(c);
            _dirty = true;
        }

        void Tri(int a, int b, int c) { _i.Add(a); _i.Add(b); _i.Add(c); }

        void Place()
        {
            transform.position = Px.World(_arena, X, Y, Depth);
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        void LateUpdate()
        {
            Place();
            bool on = Visible && Alpha > 0f;
            if (_mr.enabled != on) _mr.enabled = on;
            if (_appliedBlend != Blend) { _appliedBlend = Blend; _mr.sharedMaterial = OriginalMaterials.Sprite(Blend); }
            if (!Mathf.Approximately(_appliedAlpha, Alpha)) { _appliedAlpha = Alpha; _dirty = true; }
            if (!_dirty) return;
            _dirty = false;
            _mesh.Clear();
            if (_v.Count == 0) return;
            _ca.Clear();
            for (int k = 0; k < _c.Count; k++) { var c = _c[k]; c.a *= Alpha; _ca.Add(c); }
            _mesh.indexFormat = _v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            _mesh.SetVertices(_v);
            _mesh.SetColors(_ca);
            _mesh.SetTriangles(_i, 0, false);
            _mesh.bounds = new Bounds(new Vector3(16f, 0f, -9f), new Vector3(200f, 10f, 200f));
        }
    }
}
