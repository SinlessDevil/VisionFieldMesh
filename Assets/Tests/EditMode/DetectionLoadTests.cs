using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Code;
using Code.VisionCone.Detectors;
using Code.VisionCone.Factory;
using Code.VisionCone.Visions;
using NUnit.Framework;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Tests.EditMode
{
    /// <summary>50 observers of every shape and 50 enemies on one field, as in a crowded stealth level.</summary>
    public class DetectionLoadTests : VisionTestSandbox
    {
        private const int Observers = 50;
        private const int Enemies = 50;
        private const float Spacing = 8f;
        private const int Frames = 200;

        // Generous Editor (Mono) budget for one detection pass of all 50 observers; a player build is faster.
        private const double BudgetMilliseconds = 5.0;

        [Test]
        [Category("Performance")]
        public void FiftyObservers_DetectWithinBudget_AndEachSeesTheEnemyInFrontOfIt()
        {
            VisionType[] shapes = (VisionType[])Enum.GetValues(typeof(VisionType));
            List<BaseTargetDetector> detectors = new();
            List<Enemy> enemiesInFront = new();

            for (int i = 0; i < Observers; i++)
            {
                Vector3 offset = new((i % 10) * Spacing * 3f, 0f, (i / 10) * Spacing * 3f);
                BaseVisionMesh vision = SpawnVision(shapes[i % shapes.Length]);
                vision.transform.position = Origin + offset;
                detectors.Add(vision.GetComponent<BaseTargetDetector>());

                // One enemy two metres ahead of every observer; every shape covers that point.
                enemiesInFront.Add(SpawnEnemy(Origin + offset + new Vector3(0f, 0f, 2f)));
            }

            Physics.SyncTransforms();
            Stopwatch watch = new();
            List<string> missed = new();

            for (int frame = 0; frame < Frames; frame++)
            {
                watch.Start();
                for (int i = 0; i < detectors.Count; i++)
                {
                    Enemy target = (Enemy)TestReflection.Invoke(detectors[i], "FindVisibleTarget");
                    if (frame == 0 && target != enemiesInFront[i])
                        missed.Add($"{detectors[i].GetType().Name} #{i}");
                }

                watch.Stop();
            }

            double perPass = watch.Elapsed.TotalMilliseconds / Frames;
            Debug.Log($"[Load] {Observers} observers × {Enemies} enemies: {perPass:F3} ms per detection pass " +
                      $"({perPass * 1000.0 / Observers:F1} µs per observer, Editor, reflection included).");

            Assert.IsEmpty(missed, "Observers that did not see the enemy right in front of them: " + string.Join(", ", missed));
            Assert.Less(perPass, BudgetMilliseconds, "Detection for 50 observers is over budget.");
        }
    }
}
