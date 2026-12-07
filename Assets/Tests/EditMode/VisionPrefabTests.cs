using System;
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
    public class VisionPrefabTests
    {
        private const int EnemyLayer = 6;

        private static readonly Dictionary<VisionType, Type> ExpectedShapes = new()
        {
            { VisionType.VisionArrow, typeof(ArrowShape) },
            { VisionType.VisionCircle, typeof(CircleShape) },
            { VisionType.VisionHalfEllipse, typeof(HalfEllipseShape) },
            { VisionType.VisionOffsetTriangle, typeof(OffsetTriangleShape) },
            { VisionType.VisionSquare, typeof(RectangleShape) },
            { VisionType.VisisonRhombus, typeof(RhombusShape) },
        };

        private static IEnumerable<VisionType> AllVisionTypes => VisionTestSandbox.AllVisionTypes;

        [Test]
        public void VisionType_ValuesAreContiguousFromZero_SoDropdownIndexMapsToType()
        {
            int[] values = ((VisionType[])Enum.GetValues(typeof(VisionType))).Select(v => (int)v).OrderBy(v => v).ToArray();

            CollectionAssert.AreEqual(Enumerable.Range(0, values.Length).ToArray(), values);
        }

        [Test]
        public void EveryVisionType_HasAnExpectedShape() =>
            CollectionAssert.AreEquivalent(AllVisionTypes, ExpectedShapes.Keys);

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Prefab_HasFieldMeshAndDetector_WithTheExpectedShape(VisionType visionType)
        {
            GameObject prefab = LoadPrefab(visionType);
            VisionField field = prefab.GetComponent<VisionField>();

            Assert.IsNotNull(field, "VisionField");
            Assert.IsNotNull(prefab.GetComponent<VisionFieldMesh>(), "VisionFieldMesh");
            Assert.IsNotNull(prefab.GetComponent<VisionFieldDetector>(), "VisionFieldDetector");
            Assert.AreEqual(ExpectedShapes[visionType], field.Shape?.GetType(), "Shape type");
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Prefab_RenderingReferencesAreAssigned(VisionType visionType)
        {
            VisionFieldMesh mesh = LoadPrefab(visionType).GetComponent<VisionFieldMesh>();

            Assert.IsTrue(TestReflection.GetField<MeshFilter>(mesh, "_meshFilter") != null, "_meshFilter");
            Assert.IsTrue(TestReflection.GetField<MeshRenderer>(mesh, "_meshRenderer") != null, "_meshRenderer");
            Material material = TestReflection.GetField<Material>(mesh, "_coneMaterial");
            Assert.IsTrue(material != null, "_coneMaterial");
            Assert.AreEqual("VisionField/Cone", material.shader.name, "The cone material must use the occlusion-aware shader.");
            Assert.AreEqual(VisionOcclusionMode.Gpu, mesh.OcclusionMode, "Prefabs should use GPU occlusion.");
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Prefab_LayerMasks_TargetEnemiesAndDoNotTreatEnemiesAsObstacles(VisionType visionType)
        {
            GameObject prefab = LoadPrefab(visionType);
            VisionFieldMesh mesh = prefab.GetComponent<VisionFieldMesh>();
            VisionFieldDetector detector = prefab.GetComponent<VisionFieldDetector>();

            int targetMask = TestReflection.GetField<LayerMask>(detector, "_targetMask").value;
            int detectorObstacles = TestReflection.GetField<LayerMask>(detector, "_obstacleMask").value;
            int meshObstacles = TestReflection.GetField<LayerMask>(mesh, "_obstacleMask").value;

            Assert.AreNotEqual(0, targetMask & (1 << EnemyLayer), "Target mask must include the Enemy layer.");
            Assert.AreEqual(0, detectorObstacles & (1 << EnemyLayer), "Detector obstacle mask must not include the Enemy layer.");
            Assert.AreEqual(meshObstacles, detectorObstacles, "Mesh and detector should be blocked by the same layers.");
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Prefab_ShapeIsValid(VisionType visionType)
        {
            VisionShape shape = LoadPrefab(visionType).GetComponent<VisionField>().Shape;
            List<Vector2> outline = new();
            shape.GetOutline(outline);

            Assert.Greater(shape.ReachRadius, 0f, "Reach");
            Assert.GreaterOrEqual(outline.Count, 3, "Outline points");
            Assert.IsTrue(outline.All(p => p.magnitude <= shape.ReachRadius + 1e-3f), "Every outline point must be within the reach.");
            Assert.IsTrue(shape.Contains(shape.FanCenter + (outline[outline.Count / 2] - shape.FanCenter) * 0.5f),
                "A point halfway to the outline must be inside the shape.");
        }

        [Test]
        public void CirclePrefab_KeepsItsHeightWindow()
        {
            VisionFieldDetector detector = LoadPrefab(VisionType.VisionCircle).GetComponent<VisionFieldDetector>();

            Assert.IsTrue(TestReflection.GetField<bool>(detector, "_useHeightWindow"));
            Assert.AreEqual(1f, TestReflection.GetField<float>(detector, "_heightBelow"));
            Assert.AreEqual(1f, TestReflection.GetField<float>(detector, "_heightAbove"));
        }

        private static GameObject LoadPrefab(VisionType visionType)
        {
            GameObject prefab = Resources.Load<GameObject>("VisionField/" + visionType);
            Assert.IsNotNull(prefab, $"Resources/VisionCone/{visionType}.prefab is missing.");
            return prefab;
        }
    }
}
