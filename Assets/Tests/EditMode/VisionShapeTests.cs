using System.Collections.Generic;
using System.Linq;
using SinlessDevil.Vision.Shapes;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>
    /// Each shape's analytic <see cref="VisionShape.Contains"/> must agree with the fan its outline describes —
    /// the outline is what gets drawn, the formula is what detects (and later what the GPU shades).
    /// </summary>
    public class VisionShapeTests
    {
        private const float BoundaryMargin = 0.05f;
        private const int GridSteps = 60;

        private static IEnumerable<TestCaseData> Shapes()
        {
            yield return new TestCaseData(new CircleShape { Range = 6f, Angle = 360f }).SetName("Circle 360");
            yield return new TestCaseData(new CircleShape { Range = 6f, Angle = 90f }).SetName("Circle 90");
            yield return new TestCaseData(new CircleShape { Range = 6f, Angle = 270f }).SetName("Circle 270");
            yield return new TestCaseData(new RectangleShape { Width = 15f, Height = 15f }).SetName("Rectangle");
            yield return new TestCaseData(new RectangleShape { Width = 4f, Height = 12f }).SetName("Rectangle narrow");
            yield return new TestCaseData(new RhombusShape { SideLength = 12f, AngleDegrees = 120f }).SetName("Rhombus 120");
            yield return new TestCaseData(new RhombusShape { SideLength = 6f, AngleDegrees = 40f }).SetName("Rhombus 40");
            yield return new TestCaseData(new ArrowShape { Width = 12f, Height = 20f }).SetName("Arrow");
            yield return new TestCaseData(new ArrowShape { Width = 12f, Height = 20f, TiltAngle = 30f }).SetName("Arrow tilted");
            yield return new TestCaseData(new OffsetTriangleShape { Width = 10f, Height = 10f }).SetName("Offset triangle");
            yield return new TestCaseData(new OffsetTriangleShape { Width = 10f, Height = 10f, CenterOffset = new Vector2(1f, -5f) }).SetName("Offset triangle shifted");
            yield return new TestCaseData(new HalfEllipseShape { Width = 12f, Height = 5f, PreLength = 10f, Length = 2f }).SetName("Half ellipse");
            yield return new TestCaseData(new HalfEllipseShape { Width = 12f, Height = 5f, PreLength = 10f, Length = 2f, CenterOffset = new Vector2(0f, -5f) }).SetName("Half ellipse shifted");
        }

        [TestCaseSource(nameof(Shapes))]
        public void Contains_AgreesWithTheDrawnFan(VisionShape shape)
        {
            List<Vector2> fan = FanPolygon(shape);
            float reach = shape.ReachRadius + 1f;
            List<string> mismatches = new();
            int inside = 0;

            for (int ix = 0; ix <= GridSteps; ix++)
            {
                for (int iz = 0; iz <= GridSteps; iz++)
                {
                    Vector2 point = new(Mathf.Lerp(-reach, reach, ix / (float)GridSteps), Mathf.Lerp(-reach, reach, iz / (float)GridSteps));
                    if (DistanceToPolygon(point, fan) < BoundaryMargin)
                        continue;

                    bool expected = VisionShapeMath.InPolygon(point, fan);
                    inside += expected ? 1 : 0;
                    if (shape.Contains(point) != expected)
                        mismatches.Add($"({point.x:F2}, {point.y:F2}) drawn={expected}");
                }
            }

            Assert.Greater(inside, 0, "No grid point fell inside the shape.");
            Assert.IsEmpty(mismatches, $"{mismatches.Count} points disagree:\n" + string.Join("\n", mismatches.Take(15)));
        }

        [TestCaseSource(nameof(Shapes))]
        public void ReachRadius_IsTheFarthestOutlinePoint(VisionShape shape)
        {
            List<Vector2> outline = new();
            shape.GetOutline(outline);
            float farthest = Mathf.Max(outline.Max(p => p.magnitude), shape.FanCenter.magnitude);

            Assert.AreEqual(farthest, shape.ReachRadius, 0.05f);
        }

        [TestCaseSource(nameof(Shapes))]
        public void GeometryHash_ChangesWithSegments(VisionShape shape)
        {
            int before = shape.GetGeometryHash();
            shape.Segments += 12;

            Assert.AreNotEqual(before, shape.GetGeometryHash());
        }

        [Test]
        public void PolygonalShapes_SampleEveryCorner()
        {
            ArrowShape arrow = new() { Width = 12f, Height = 20f, Segments = 64 };
            RectangleShape rectangle = new() { Width = 15f, Height = 15f, Segments = 30 };

            Assert.AreEqual(0, arrow.Segments % 3, "Arrow segments must be a multiple of its 3 edges.");
            Assert.AreEqual(0, rectangle.Segments % 4, "Rectangle segments must be a multiple of its 4 edges.");
        }

        private static List<Vector2> FanPolygon(VisionShape shape)
        {
            List<Vector2> outline = new();
            shape.GetOutline(outline);
            if (!shape.IsClosedLoop)
                outline.Insert(0, shape.FanCenter);

            return outline;
        }

        private static float DistanceToPolygon(Vector2 point, List<Vector2> polygon)
        {
            float best = float.MaxValue;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[j];
                Vector2 b = polygon[i];
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, (a + ab * t - point).magnitude);
            }

            return best;
        }
    }
}
