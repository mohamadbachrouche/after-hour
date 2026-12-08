using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>A solid axis-aligned box in arena pixels (bar counter, DJ booth, sofa...).</summary>
    [System.Serializable]
    public struct ObstacleBox
    {
        public string id;
        public float x, y, w, h;      // top-left corner + size, like Phaser rectangles
        public bool blocksProjectiles;
        public Rect Rect => new Rect(x, y, w, h);
    }

    /// <summary>A solid circle in arena pixels (pillars).</summary>
    [System.Serializable]
    public struct ObstacleCircle
    {
        public string id;
        public float x, y, r;
        public bool blocksProjectiles;
    }

    /// <summary>
    /// Static collision world of one arena: bounds plus solid boxes/circles.
    /// Why custom instead of PhysX: deterministic, allocation-free, identical at any timeScale,
    /// and each arena owns its own copy so many arenas can run side by side.
    /// </summary>
    public sealed class ArenaGeometry
    {
        public readonly Rect Bounds;
        public readonly List<ObstacleBox> Boxes = new List<ObstacleBox>();
        public readonly List<ObstacleCircle> Circles = new List<ObstacleCircle>();

        public ArenaGeometry(Rect bounds) { Bounds = bounds; }

        /// <summary>Pushes a circle out of all obstacles and keeps it inside the bounds.</summary>
        public Vector2 ResolveCircle(Vector2 p, float r, bool clampToBounds = true)
        {
            for (int iter = 0; iter < 2; iter++)
            {
                foreach (var b in Boxes)
                {
                    float cx = Mathf.Clamp(p.x, b.x, b.x + b.w), cy = Mathf.Clamp(p.y, b.y, b.y + b.h);
                    var d = new Vector2(p.x - cx, p.y - cy);
                    float sq = d.sqrMagnitude;
                    if (sq >= r * r) continue;
                    if (sq > 1e-6f) { float len = Mathf.Sqrt(sq); p += d / len * (r - len); }
                    else
                    {
                        // centre inside the box: push out along the shortest axis
                        float l = p.x - b.x, rr = b.x + b.w - p.x, t = p.y - b.y, bt = b.y + b.h - p.y;
                        float m = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(t, bt));
                        if (m == l) p.x = b.x - r; else if (m == rr) p.x = b.x + b.w + r;
                        else if (m == t) p.y = b.y - r; else p.y = b.y + b.h + r;
                    }
                }
                foreach (var c in Circles)
                {
                    var d = p - new Vector2(c.x, c.y);
                    float min = c.r + r, sq = d.sqrMagnitude;
                    if (sq >= min * min) continue;
                    float len = Mathf.Sqrt(sq);
                    p = len > 1e-4f ? new Vector2(c.x, c.y) + d / len * min : new Vector2(c.x + min, c.y);
                }
            }
            if (clampToBounds)
            {
                p.x = Mathf.Clamp(p.x, Bounds.xMin + r, Bounds.xMax - r);
                p.y = Mathf.Clamp(p.y, Bounds.yMin + r, Bounds.yMax - r);
            }
            return p;
        }

        /// <summary>True if a point (with radius) overlaps a projectile-blocking obstacle or leaves the bounds.</summary>
        public bool BlocksProjectile(Vector2 p, float r = 0f)
        {
            if (!Bounds.Contains(p)) return true;
            foreach (var b in Boxes)
                if (b.blocksProjectiles && p.x + r > b.x && p.x - r < b.x + b.w && p.y + r > b.y && p.y - r < b.y + b.h) return true;
            foreach (var c in Circles)
                if (c.blocksProjectiles && (p - new Vector2(c.x, c.y)).sqrMagnitude < (c.r + r) * (c.r + r)) return true;
            return false;
        }

        /// <summary>Is a point free (not inside any obstacle, inside bounds)?</summary>
        public bool IsFree(Vector2 p, float r)
        {
            if (p.x < Bounds.xMin + r || p.x > Bounds.xMax - r || p.y < Bounds.yMin + r || p.y > Bounds.yMax - r) return false;
            foreach (var b in Boxes)
            {
                float cx = Mathf.Clamp(p.x, b.x, b.x + b.w), cy = Mathf.Clamp(p.y, b.y, b.y + b.h);
                if ((p - new Vector2(cx, cy)).sqrMagnitude < r * r) return false;
            }
            foreach (var c in Circles)
                if ((p - new Vector2(c.x, c.y)).sqrMagnitude < (c.r + r) * (c.r + r)) return false;
            return true;
        }

        /// <summary>Sampled line-of-sight test against projectile-blocking obstacles.</summary>
        public bool HasLineOfSight(Vector2 a, Vector2 b, float step = 12f)
        {
            float dist = Vector2.Distance(a, b);
            int n = Mathf.Max(1, Mathf.CeilToInt(dist / step));
            for (int i = 1; i < n; i++)
                if (BlocksProjectile(Vector2.Lerp(a, b, i / (float)n))) return false;
            return true;
        }
    }
}
