using System.Collections.Generic;
using System.Linq;
using Code.VisionCone;
using SinlessDevil.Vision;
using Code.VisionCone.Factory;
using SinlessDevil.Vision.Shapes;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    public class VisionMeshGeometryTests : VisionTestSandbox
    {
        private const float Tolerance = 0.05f;

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Mesh_HasValidTriangles(VisionType visionType)
        {
            Mesh mesh = Regenerate(SpawnVision(visionType));
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;

            Assert.Greater(vertices.Length, 3, "Too few vertices");
            Assert.AreEqual(0, triangles.Length % 3, "Index count must be a multiple of 3");
            Assert.IsTrue(triangles.All(i => i >= 0 && i < vertices.Length), "Triangle index out of range");
            Assert.IsTrue(vertices.All(v => IsFinite(v)), "Vertex contains NaN or Infinity");
            Assert.AreEqual(vertices.Length, mesh.normals.Length, "Normals per vertex");
            Assert.AreEqual(vertices.Length, mesh.uv.Length, "UVs per vertex");
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Mesh_AllTrianglesFaceUp(VisionType visionType)
        {
            Mesh mesh = Regenerate(SpawnVision(visionType));
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            List<int> facingDown = new();

            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 normal = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (normal.y < -1e-4f)
                    facingDown.Add(i / 3);
            }

            Assert.IsEmpty(facingDown, $"{facingDown.Count} triangle(s) face down and are culled from the top-down camera: " +
                                       string.Join(", ", facingDown.Take(10)));
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Mesh_InOpenSpace_FillsTheConfiguredShape(VisionType visionType)
        {
            VisionField vision = SpawnVision(visionType);
            Vector3[] vertices = Regenerate(vision).vertices;
            (Vector2 min, Vector2 max) expected = ExpectedBoundsXZ(vision);

            float minX = vertices.Min(p => p.x), maxX = vertices.Max(p => p.x);
            float minZ = vertices.Min(p => p.z), maxZ = vertices.Max(p => p.z);

            Assert.AreEqual(expected.min.x, minX, Tolerance, "min X");
            Assert.AreEqual(expected.max.x, maxX, Tolerance, "max X");
            Assert.AreEqual(expected.min.y, minZ, Tolerance, "min Z");
            Assert.AreEqual(expected.max.y, maxZ, Tolerance, "max Z");
            Assert.IsTrue(vertices.All(p => Mathf.Abs(p.y) < 1e-4f), "The field must be flat (y = 0 in local space).");
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Mesh_WithWallInFront_IsClippedBeforeTheWall(VisionType visionType)
        {
            VisionField vision = SpawnVision(visionType);
            vision.Mesh.OcclusionMode = VisionOcclusionMode.CpuRaycasts;
            Mesh mesh = Regenerate(vision);
            (Vector3 center, List<Vector3> outline) = GetWorldOutline(vision, mesh);

            int farthest = Enumerable.Range(0, outline.Count).OrderByDescending(i => Flat(outline[i] - center).magnitude).First();
            Vector3 direction = Flat(outline[farthest] - center).normalized;
            float fullDistance = Flat(outline[farthest] - center).magnitude;
            float wallDistance = fullDistance * 0.5f;
            SpawnWall(center + direction * wallDistance, direction, 0.5f);

            (_, List<Vector3> clipped) = GetWorldOutline(vision, Regenerate(vision));
            float raycastOffset = TestReflection.GetField<float>(vision.Mesh, "_raycastOffset");
            float expected = Mathf.Max(0f, wallDistance - 0.1f - raycastOffset);

            Assert.AreEqual(expected, Flat(clipped[farthest] - center).magnitude, Tolerance,
                "The edge on the blocked ray should stop at the wall minus the raycast offset.");
        }

        [Test]
        public void CircleMesh_FullCircle_AreaMatchesPiRSquared()
        {
            VisionField vision = SpawnVision(VisionType.VisionCircle);
            float range = ((CircleShape)vision.Shape).Range;

            float area = MeshArea(Regenerate(vision));

            Assert.AreEqual(Mathf.PI * range * range, area, Mathf.PI * range * range * 0.02f);
        }

        [TestCase(90f)]
        [TestCase(180f)]
        [TestCase(270f)]
        public void CircleMesh_Sector_AreaMatchesAngle(float angle)
        {
            VisionField vision = SpawnVision(VisionType.VisionCircle);
            CircleShape circle = (CircleShape)vision.Shape;
            circle.Angle = angle;
            float range = circle.Range;
            float expected = Mathf.PI * range * range * angle / 360f;

            float area = MeshArea(Regenerate(vision));

            Assert.AreEqual(expected, area, expected * 0.03f,
                $"A {angle}° sector should not cover more than its angle (extra area usually means a closing triangle across the gap).");
        }

        [Test]
        public void CircleMesh_AngleChangedAfterFirstBuild_IsRebuiltWithNewAngle()
        {
            VisionField vision = SpawnVision(VisionType.VisionCircle);
            Regenerate(vision);

            ((CircleShape)vision.Shape).Angle = 90f;
            Vector3[] vertices = Regenerate(vision).vertices;
            float widestAngle = vertices.Skip(1).Max(p => Vector3.Angle(Vector3.forward, Flat(p)));

            Assert.AreEqual(45f, widestAngle, 1f, "Directions are cached on the first build and never recalculated.");
        }

        private static (Vector2 min, Vector2 max) ExpectedBoundsXZ(VisionField vision)
        {
            switch (vision.Shape)
            {
                case RectangleShape r:
                    return (new Vector2(-r.Width / 2f, -r.Height / 2f), new Vector2(r.Width / 2f, r.Height / 2f));
                case RhombusShape r:
                {
                    float half = r.AngleDegrees * Mathf.Deg2Rad / 2f;
                    float h = Mathf.Cos(half) * r.SideLength;
                    float v = Mathf.Sin(half) * r.SideLength;
                    return (new Vector2(-h, -v), new Vector2(h, v));
                }
                case ArrowShape a:
                    return (new Vector2(-a.Width / 2f, 0f), new Vector2(a.Width / 2f, a.Height / 2f));
                case CircleShape c:
                    return (new Vector2(-c.Range, -c.Range), new Vector2(c.Range, c.Range));
                case HalfEllipseShape e:
                    return (new Vector2(-e.Width / 2f, Mathf.Min(e.CenterOffset.y, e.PreLength)),
                        new Vector2(e.Width / 2f, e.PreLength + e.Height));
                case OffsetTriangleShape t:
                    return (new Vector2(-t.Width / 2f, Mathf.Min(t.CenterOffset.y, t.Height)), new Vector2(t.Width / 2f, t.Height));
                default:
                    Assert.Fail("No expected bounds for " + vision.Shape.GetType().Name);
                    return default;
            }
        }

        private static float MeshArea(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            float area = 0f;
            for (int i = 0; i < t.Length; i += 3)
                area += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude / 2f;

            return area;
        }

        private static bool IsFinite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }
}
