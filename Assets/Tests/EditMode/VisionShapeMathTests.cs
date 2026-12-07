using System.Collections.Generic;
using SinlessDevil.Vision.Shapes;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    public class VisionShapeMathTests
    {
        [TestCase(0f, 5f, true)]
        [TestCase(0f, 6.1f, false)]
        [TestCase(-5.9f, 0f, true)]
        [TestCase(0f, -5f, true)]
        public void InSector_FullCircle(float x, float z, bool expected) =>
            Assert.AreEqual(expected, VisionShapeMath.InSector(new Vector2(x, z), 6f, 360f));

        [TestCase(0f, 5f, true)]
        [TestCase(3f, 3.1f, true)]
        [TestCase(3.1f, 3f, false)]
        [TestCase(0f, -1f, false)]
        [TestCase(0f, 0f, true)]
        public void InSector_NinetyDegrees(float x, float z, bool expected) =>
            Assert.AreEqual(expected, VisionShapeMath.InSector(new Vector2(x, z), 6f, 90f));

        [TestCase(7f, 7f, true)]
        [TestCase(-7.5f, -7.5f, true)]
        [TestCase(7.6f, 0f, false)]
        [TestCase(0f, -7.6f, false)]
        public void InRectangle(float x, float z, bool expected) =>
            Assert.AreEqual(expected, VisionShapeMath.InRectangle(new Vector2(x, z), 15f, 15f));

        [TestCase(5.9f, 0f, true)]
        [TestCase(0f, 10f, true)]
        [TestCase(3f, 5f, true)]
        [TestCase(4f, 5f, false)]
        [TestCase(0f, -10.5f, false)]
        public void InRhombus(float x, float z, bool expected)
        {
            Vector2 half = VisionShapeMath.RhombusHalfDiagonals(12f, 120f);

            Assert.AreEqual(expected, VisionShapeMath.InRhombus(new Vector2(x, z), half.x, half.y));
        }

        [Test]
        public void RhombusHalfDiagonals_MatchSideAndAngle()
        {
            Vector2 half = VisionShapeMath.RhombusHalfDiagonals(12f, 120f);

            Assert.AreEqual(6f, half.x, 1e-4f);
            Assert.AreEqual(12f * Mathf.Sin(60f * Mathf.Deg2Rad), half.y, 1e-4f);
        }

        [TestCase(0f, 5f, true)]
        [TestCase(-3f, 1f, true)]
        [TestCase(0f, 10.5f, false)]
        [TestCase(5f, 5f, false)]
        [TestCase(0f, -0.5f, false)]
        public void InTriangle(float x, float z, bool expected) =>
            Assert.AreEqual(expected, VisionShapeMath.InTriangle(new Vector2(x, z), new Vector2(-6f, 0f), new Vector2(6f, 0f), new Vector2(0f, 10f)));

        [Test]
        public void InTriangle_IgnoresVertexOrder()
        {
            Vector2 point = new(0f, 2f);

            Assert.IsTrue(VisionShapeMath.InTriangle(point, new Vector2(-6f, 0f), new Vector2(6f, 0f), new Vector2(0f, 10f)));
            Assert.IsTrue(VisionShapeMath.InTriangle(point, new Vector2(6f, 0f), new Vector2(-6f, 0f), new Vector2(0f, 10f)));
        }

        [TestCase(1f, 1f, true)]
        [TestCase(3f, 3f, true)]
        [TestCase(1f, 3f, false)]
        [TestCase(5f, 1f, false)]
        public void InPolygon_ConcaveL(float x, float z, bool expected)
        {
            List<Vector2> lShape = new() { new(0f, 0f), new(4f, 0f), new(4f, 4f), new(2f, 4f), new(2f, 2f), new(0f, 2f) };

            Assert.AreEqual(expected, VisionShapeMath.InPolygon(new Vector2(x, z), lShape));
        }

        [Test]
        public void RotateY_MatchesUnityRotation()
        {
            Vector2 rotated = VisionShapeMath.RotateY(new Vector2(0f, 1f), 90f);

            Assert.AreEqual(1f, rotated.x, 1e-5f);
            Assert.AreEqual(0f, rotated.y, 1e-5f);
        }

        [Test]
        public void HalfEllipseEdge_EndsAtPreLengthAndPeaksInTheMiddle()
        {
            Vector2 left = VisionShapeMath.HalfEllipseEdge(0f, 12f, 5f, 10f, 2f);
            Vector2 middle = VisionShapeMath.HalfEllipseEdge(0.5f, 12f, 5f, 10f, 2f);
            Vector2 right = VisionShapeMath.HalfEllipseEdge(1f, 12f, 5f, 10f, 2f);

            Assert.AreEqual(new Vector2(-6f, 10f), left);
            Assert.AreEqual(new Vector2(0f, 15f), middle);
            Assert.AreEqual(new Vector2(6f, 10f), right);
        }
    }
}
