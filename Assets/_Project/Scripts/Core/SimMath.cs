using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// Small math helpers that reproduce JavaScript behaviour of the original game
    /// (Math.round rounds .5 up, C#'s Mathf.RoundToInt rounds to even) and angle utilities.
    /// </summary>
    public static class SimMath
    {
        public static int Round(float v) => Mathf.FloorToInt(v + 0.5f);
        public static float Round1(float v) => Mathf.Floor(v * 10f + 0.5f) / 10f;
        public static float WrapAngle(float a) { a = Mathf.Repeat(a + Mathf.PI, Mathf.PI * 2f); return a - Mathf.PI; }
        public static Vector2 FromAngle(float a, float len = 1f) => new Vector2(Mathf.Cos(a) * len, Mathf.Sin(a) * len);
        public static float Angle(Vector2 from, Vector2 to) => Mathf.Atan2(to.y - from.y, to.x - from.x);
        /// <summary>Distance with y stretched (original blasts are ellipses: y / 0.65).</summary>
        public static float EllipseDist(Vector2 a, Vector2 b, float yScale) => new Vector2(a.x - b.x, (a.y - b.y) / yScale).magnitude;
    }
}
