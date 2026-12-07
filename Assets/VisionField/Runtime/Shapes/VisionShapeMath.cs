using System.Collections.Generic;
using UnityEngine;

namespace SinlessDevil.Vision.Shapes
{
    /// <summary>
    /// Point-in-shape tests for the vision fields, in the observer's local XZ plane:
    /// <c>x</c> is right and <c>y</c> holds the local Z (forward). No physics involved.
    /// </summary>
    public static class VisionShapeMath
    {
        /// <summary>A circle sector of <paramref name="angle"/> degrees centred on forward; 360 or more is a full circle.</summary>
        public static bool InSector(Vector2 point, float range, float angle)
        {
            if (point.sqrMagnitude > range * range)
                return false;

            return angle >= 360f || Vector2.Angle(Vector2.up, point) <= angle * 0.5f;
        }

        /// <summary>An axis-aligned rectangle centred on the origin.</summary>
        public static bool InRectangle(Vector2 point, float width, float height) =>
            Mathf.Abs(point.x) <= width * 0.5f && Mathf.Abs(point.y) <= height * 0.5f;

        /// <summary>A rhombus centred on the origin with the given half-diagonals along X and forward.</summary>
        public static bool InRhombus(Vector2 point, float halfDiagonalX, float halfDiagonalZ) =>
            Mathf.Abs(point.x) / halfDiagonalX + Mathf.Abs(point.y) / halfDiagonalZ <= 1f;

        /// <summary>The rhombus half-diagonals for a side length and an inner angle in degrees.</summary>
        public static Vector2 RhombusHalfDiagonals(float sideLength, float angleDegrees)
        {
            float halfAngle = angleDegrees * Mathf.Deg2Rad * 0.5f;
            return new Vector2(Mathf.Cos(halfAngle) * sideLength, Mathf.Sin(halfAngle) * sideLength);
        }

        public static bool InTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(point, a, b);
            float d2 = Cross(point, b, c);
            float d3 = Cross(point, c, a);
            bool hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
            bool hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(hasNegative && hasPositive);
        }

        /// <summary>Even-odd test against a closed polygon (the last vertex connects back to the first).</summary>
        public static bool InPolygon(Vector2 point, IReadOnlyList<Vector2> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }

            return inside;
        }

        /// <summary>Rotates a local XZ point around the origin by <paramref name="degrees"/> about the Y axis.</summary>
        public static Vector2 RotateY(Vector2 point, float degrees)
        {
            Vector3 rotated = Quaternion.Euler(0f, degrees, 0f) * new Vector3(point.x, 0f, point.y);
            return new Vector2(rotated.x, rotated.z);
        }

        /// <summary>A point on the half-ellipse outline for <paramref name="t"/> in [0, 1] (left to right).</summary>
        public static Vector2 HalfEllipseEdge(float t, float width, float height, float preLength, float length)
        {
            float x = Mathf.Lerp(-width * 0.5f, width * 0.5f, t);
            float fromCenter = Mathf.Clamp01(Mathf.Abs(t - 0.5f) * length);
            float curve = Mathf.Sin((1f - fromCenter) * Mathf.PI * 0.5f);
            return new Vector2(x, preLength + height * curve);
        }

        private static float Cross(Vector2 p, Vector2 a, Vector2 b) =>
            (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
    }
}
