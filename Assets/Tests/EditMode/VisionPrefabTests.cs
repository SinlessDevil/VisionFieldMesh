using System;
using System.Collections.Generic;
using System.Linq;
using Code.VisionCone.Detectors;
using Code.VisionCone.Factory;
using Code.VisionCone.Visions;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    public class VisionPrefabTests
    {
        private const int EnemyLayer = 6;

        private static readonly Dictionary<VisionType, (Type mesh, Type detector)> ExpectedComponents = new()
        {
            { VisionType.VisionArrow, (typeof(VisionArrowMesh), typeof(TargetArrowDetector)) },
            { VisionType.VisionCircle, (typeof(VisionCircleMesh), typeof(TargetCircleDetector)) },
            { VisionType.VisionHalfEllipse, (typeof(VisionHalfEllipseMesh), typeof(TargetHalfEllipseDetector)) },
            { VisionType.VisionOffsetTriangle, (typeof(VisionOffsetTriangleMesh), typeof(TargetOffsetTriangleDetector)) },
            { VisionType.VisionSquare, (typeof(VisionSquareMesh), typeof(TargetSquareDetector)) },
            { VisionType.VisisonRhombus, (typeof(VisionRhombusMesh), typeof(TargetRhombusDetector)) },
        };

        // Shape parameters that must be identical on the mesh and the detector of one prefab.
        private static readonly string[] SharedShapeFields =
        {
            "_width", "_height", "_tiltAngle", "_centerOffset", "_preLength", "_length", "_sideLength", "_angleDegrees",
        };

        private static IEnumerable<VisionType> AllVisionTypes => VisionTestSandbox.AllVisionTypes;

        [Test]
        public void VisionType_ValuesAreContiguousFromZero_SoDropdownIndexMapsToType()
        {
            int[] values = ((VisionType[])Enum.GetValues(typeof(VisionType))).Select(v => (int)v).OrderBy(v => v).ToArray();

            CollectionAssert.AreEqual(Enumerable.Range(0, values.Length).ToArray(), values);
        }

        [Test]
        public void EveryVisionType_HasAnExpectedComponentPair() =>
            CollectionAssert.AreEquivalent(AllVisionTypes, ExpectedComponents.Keys);

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Prefab_ExistsWithMatchingMeshAndDetector(VisionType visionType)
        {
            GameObject prefab = LoadPrefab(visionType);
            (Type meshType, Type detectorType) = ExpectedComponents[visionType];

            Assert.AreEqual(meshType, prefab.GetComponent<BaseVisionMesh>()?.GetType(), "Vision mesh component");
            Assert.AreEqual(detectorType, prefab.GetComponent<BaseTargetDetector>()?.GetType(), "Detector component");
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Prefab_RequiredReferencesAreAssigned(VisionType visionType)
        {
            GameObject prefab = LoadPrefab(visionType);
            BaseVisionMesh mesh = prefab.GetComponent<BaseVisionMesh>();
            BaseTargetDetector detector = prefab.GetComponent<BaseTargetDetector>();

            Assert.IsTrue(TestReflection.GetField<MeshFilter>(mesh, "_meshFilter") != null, "_meshFilter");
            Assert.IsTrue(TestReflection.GetField<MeshRenderer>(mesh, "_meshRenderer") != null, "_meshRenderer");
            Assert.IsTrue(TestReflection.GetField<Material>(mesh, "_coneMaterial") != null, "_coneMaterial");
            Assert.IsTrue(TestReflection.GetField<Transform>(detector, "_body") != null, "detector _body");
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Prefab_LayerMasks_TargetEnemiesAndDoNotTreatEnemiesAsObstacles(VisionType visionType)
        {
            GameObject prefab = LoadPrefab(visionType);
            BaseVisionMesh mesh = prefab.GetComponent<BaseVisionMesh>();
            BaseTargetDetector detector = prefab.GetComponent<BaseTargetDetector>();

            int targetMask = TestReflection.GetField<LayerMask>(detector, "_targetMask").value;
            int detectorObstacles = TestReflection.GetField<LayerMask>(detector, "_obstacleMask").value;
            int meshObstacles = TestReflection.GetField<LayerMask>(mesh, "_obstacleMask").value;

            Assert.AreNotEqual(0, targetMask & (1 << EnemyLayer), "Target mask must include the Enemy layer.");
            Assert.AreEqual(0, detectorObstacles & (1 << EnemyLayer), "Detector obstacle mask must not include the Enemy layer.");
            Assert.AreEqual(meshObstacles, detectorObstacles, "Mesh and detector should be blocked by the same layers.");
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Prefab_MeshAndDetectorShapeParametersMatch(VisionType visionType)
        {
            GameObject prefab = LoadPrefab(visionType);
            BaseVisionMesh mesh = prefab.GetComponent<BaseVisionMesh>();
            BaseTargetDetector detector = prefab.GetComponent<BaseTargetDetector>();
            List<string> mismatches = new();

            if (mesh is VisionCircleMesh)
            {
                CompareFields(mesh, "_visionAngle", detector, "_viewAngle", mismatches);
                CompareFields(mesh, "_visionRange", detector, "_range", mismatches);
            }

            foreach (string field in SharedShapeFields)
            {
                if (TestReflection.HasField(mesh.GetType(), field) && TestReflection.HasField(detector.GetType(), field))
                    CompareFields(mesh, field, detector, field, mismatches);
            }

            Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
        }

        private static void CompareFields(object mesh, string meshField, object detector, string detectorField, List<string> mismatches)
        {
            object meshValue = TestReflection.GetField<object>(mesh, meshField);
            object detectorValue = TestReflection.GetField<object>(detector, detectorField);
            if (!Equals(meshValue, detectorValue))
                mismatches.Add($"mesh.{meshField}={meshValue} vs detector.{detectorField}={detectorValue}");
        }

        private static GameObject LoadPrefab(VisionType visionType)
        {
            GameObject prefab = Resources.Load<GameObject>("VisionCone/" + visionType);
            Assert.IsNotNull(prefab, $"Resources/VisionCone/{visionType}.prefab is missing.");
            return prefab;
        }
    }
}
