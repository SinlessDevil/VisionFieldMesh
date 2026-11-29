using System.Collections.Generic;
using System.Linq;
using Code;
using Code.VisionCone.Detectors;
using Code.VisionCone.Factory;
using Code.VisionCone.Visions;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>
    /// The detector must agree with what the player sees: an enemy standing inside the drawn
    /// field is detected, one clearly outside it is not.
    /// </summary>
    public class TargetDetectorTests : VisionTestSandbox
    {
        private const int SampleRays = 12;
        private static readonly float[] InsideFractions = { 0.5f, 0.85f };

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Detector_SeesEnemyAnywhereInsideTheDrawnField(VisionType visionType)
        {
            BaseVisionMesh vision = SpawnVision(visionType);
            AssertDetectorMatchesMesh(vision);
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Detector_IgnoresEnemyOutsideTheDrawnField(VisionType visionType)
        {
            BaseVisionMesh vision = SpawnVision(visionType);
            BaseTargetDetector detector = vision.GetComponent<BaseTargetDetector>();
            (Vector3 center, List<Vector3> outline) = GetWorldOutline(vision, Regenerate(vision));
            List<string> falsePositives = new();

            foreach (Vector3 edge in SampleOutline(center, outline))
            {
                Vector3 direction = Flat(edge - center).normalized;
                Vector3 outside = edge + direction * (EnemyRadius + 1.5f);
                if (IsInsideOutline(center, outline, outside, EnemyRadius + 0.5f))
                    continue;

                Enemy enemy = SpawnEnemy(outside);
                if (FindTarget(detector) == enemy)
                    falsePositives.Add(Describe(outside));

                Object.DestroyImmediate(enemy.gameObject);
            }

            Assert.IsEmpty(falsePositives, "Detected enemies outside the drawn field at: " + string.Join(", ", falsePositives));
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Detector_DoesNotSeeEnemyBehindWall(VisionType visionType)
        {
            BaseVisionMesh vision = SpawnVision(visionType);
            BaseTargetDetector detector = vision.GetComponent<BaseTargetDetector>();
            (Vector3 center, List<Vector3> outline) = GetWorldOutline(vision, Regenerate(vision));
            Vector3 edge = outline.OrderByDescending(p => Flat(p - center).magnitude).First();
            Vector3 direction = Flat(edge - center).normalized;
            float distance = Flat(edge - center).magnitude;

            Enemy enemy = SpawnEnemy(center + direction * distance * 0.75f);
            Assert.AreEqual(enemy, FindTarget(detector), "Precondition: enemy is visible without the wall.");

            SpawnWall(center + direction * distance * 0.35f, direction, 6f);

            Assert.IsNull(FindTarget(detector), "Enemy behind a wall must not be detected.");
        }

        [TestCaseSource(nameof(AllVisionTypes))]
        public void Detector_PrefersTheNearestEnemy(VisionType visionType)
        {
            BaseVisionMesh vision = SpawnVision(visionType);
            BaseTargetDetector detector = vision.GetComponent<BaseTargetDetector>();
            (Vector3 center, List<Vector3> outline) = GetWorldOutline(vision, Regenerate(vision));
            List<Vector3> edges = outline.Where(p => Flat(p - center).magnitude > 3f).ToList();
            Vector3 longEdge = edges.OrderByDescending(p => Flat(p - center).magnitude).First();
            Vector3 shortEdge = edges
                .Where(p => Vector3.Angle(Flat(p - center), Flat(longEdge - center)) > 20f)
                .OrderBy(p => Flat(p - center).magnitude)
                .First();

            // Near enemy on the longest ray, far enemy on a short ray: picking by ray length gets it wrong.
            Vector3 nearPos = center + (longEdge - center) * 0.15f;
            Vector3 farPos = center + (shortEdge - center) * 0.9f;
            Assume.That(Flat(nearPos - center).magnitude, Is.LessThan(Flat(farPos - center).magnitude - 1f));
            Enemy near = SpawnEnemy(nearPos);
            Enemy far = SpawnEnemy(farPos);

            Enemy target = FindTarget(detector);

            Assert.AreEqual(near, target, $"Expected the nearer enemy at {Describe(nearPos)}, got {(target == far ? "the farther one" : "none")}.");
        }

        [Test]
        public void Detector_RaisesDetectedOnceAndLostWhenTargetLeaves()
        {
            BaseVisionMesh vision = SpawnVision(VisionType.VisionCircle);
            BaseTargetDetector detector = vision.GetComponent<BaseTargetDetector>();
            List<string> events = new();
            detector.OnTargetDetected += e => events.Add("detected");
            detector.OnTargetLost += e => events.Add("lost");
            Enemy enemy = SpawnEnemy(Origin + new Vector3(0f, 0f, 3f));

            Tick(detector);
            Tick(detector);
            enemy.transform.position += new Vector3(0f, 0f, 100f);
            Tick(detector);

            CollectionAssert.AreEqual(new[] { "detected", "lost" }, events);
        }

        [Test]
        public void Detector_SwitchingTargets_RaisesLostThenDetected()
        {
            BaseVisionMesh vision = SpawnVision(VisionType.VisionCircle);
            BaseTargetDetector detector = vision.GetComponent<BaseTargetDetector>();
            List<string> events = new();
            Enemy first = SpawnEnemy(Origin + new Vector3(0f, 0f, 3f));
            Enemy second = SpawnEnemy(Origin + new Vector3(0f, 0f, -4.5f));
            detector.OnTargetDetected += e => events.Add("detected " + (e == first ? "first" : "second"));
            detector.OnTargetLost += e => events.Add("lost " + (e == first ? "first" : "second"));

            Tick(detector);
            first.transform.position += new Vector3(0f, 0f, 100f);
            Tick(detector);

            CollectionAssert.AreEqual(new[] { "detected first", "lost first", "detected second" }, events);
        }

        // Prefabs use a zero centre offset and no tilt; these cover the other values the inspector allows.

        [TestCase(VisionType.VisionOffsetTriangle)]
        [TestCase(VisionType.VisionHalfEllipse)]
        public void Detector_WithCenterOffset_StillMatchesMesh(VisionType visionType)
        {
            BaseVisionMesh vision = SpawnVision(visionType);
            Vector3 offset = new(0f, 0f, -5f);
            TestReflection.SetField(vision, "_centerOffset", offset);
            TestReflection.SetField(vision.GetComponent<BaseTargetDetector>(), "_centerOffset", offset);

            AssertDetectorMatchesMesh(vision);
        }

        [Test]
        public void Detector_WithArrowTilt_StillMatchesMesh()
        {
            BaseVisionMesh vision = SpawnVision(VisionType.VisionArrow);
            TestReflection.SetField(vision, "_tiltAngle", 30f);
            TestReflection.SetField(vision.GetComponent<BaseTargetDetector>(), "_tiltAngle", 30f);

            AssertDetectorMatchesMesh(vision);
        }

        [Test]
        public void ArrowMesh_TiltAngle_RotatesTheField()
        {
            BaseVisionMesh vision = SpawnVision(VisionType.VisionArrow);
            Vector3 apexBefore = Regenerate(vision).vertices.OrderByDescending(p => p.z).First();

            TestReflection.SetField(vision, "_tiltAngle", 30f);
            Vector3 apexAfter = Regenerate(vision).vertices.OrderByDescending(p => p.magnitude).First();

            Assert.AreEqual(30f, Vector3.Angle(Flat(apexBefore), Flat(apexAfter)), 2f, "_tiltAngle is exposed on the mesh but not applied to its geometry.");
        }

        private void AssertDetectorMatchesMesh(BaseVisionMesh vision)
        {
            BaseTargetDetector detector = vision.GetComponent<BaseTargetDetector>();
            (Vector3 center, List<Vector3> outline) = GetWorldOutline(vision, Regenerate(vision));
            List<string> missed = new();
            int checkedPoints = 0;

            foreach (Vector3 edge in SampleOutline(center, outline))
            {
                foreach (float fraction in InsideFractions)
                {
                    Vector3 position = center + (edge - center) * fraction;
                    if (Flat(position - center).magnitude < EnemyRadius * 1.5f)
                        continue;

                    Enemy enemy = SpawnEnemy(position);
                    checkedPoints++;
                    if (FindTarget(detector) != enemy)
                        missed.Add($"{Describe(position)} ({fraction:P0} to edge)");

                    Object.DestroyImmediate(enemy.gameObject);
                }
            }

            Assert.Greater(checkedPoints, 0, "No sample points were checked.");
            Assert.IsEmpty(missed, $"Missed {missed.Count}/{checkedPoints} enemies inside the drawn field at:\n" + string.Join("\n", missed));
        }

        private static IEnumerable<Vector3> SampleOutline(Vector3 center, List<Vector3> outline)
        {
            List<Vector3> usable = outline.Where(p => Flat(p - center).magnitude > EnemyRadius * 2f).ToList();
            int step = Mathf.Max(1, usable.Count / SampleRays);
            for (int i = 0; i < usable.Count; i += step)
                yield return usable[i];
        }

        private static bool IsInsideOutline(Vector3 center, List<Vector3> outline, Vector3 point, float margin)
        {
            Vector3 direction = Flat(point - center);
            float distance = direction.magnitude;
            List<Vector3> sameDirection = outline.Where(p => Vector3.Angle(Flat(p - center), direction) < 3f).ToList();
            if (sameDirection.Count == 0)
                sameDirection.Add(outline.OrderBy(p => Vector3.Angle(Flat(p - center), direction)).First());

            float edgeDistance = sameDirection.Max(p => Flat(p - center).magnitude);
            return distance < edgeDistance + margin;
        }

        private static void Tick(BaseTargetDetector detector)
        {
            Physics.SyncTransforms();
            TestReflection.Invoke(detector, "Update");
        }

        private static string Describe(Vector3 world)
        {
            Vector3 local = world - Origin;
            return $"({local.x:F1}, {local.z:F1})";
        }
    }
}
