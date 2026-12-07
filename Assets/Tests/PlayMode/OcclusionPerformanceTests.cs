using System;
using System.Collections;
using System.Collections.Generic;
using Code.Levels;
using Code.Players;
using Code.UI.Levels;
using Code.VisionCone.Factory;
using SinlessDevil.Vision.Occlusion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zenject;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    /// <summary>50 GPU-occluded cones on the real Game level; logs the occlusion pass cost.</summary>
    public class OcclusionPerformanceTests
    {
        private const int Cones = 50;
        private const int WarmupFrames = 5;
        private const int MeasuredFrames = 60;
        private const double CpuBudgetMilliseconds = 3.0;

        private readonly List<GameObject> _spawned = new();

        [UnitySetUp]
        public IEnumerator LoadGameScene()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene(ProjectContext.HasInstance ? "Game" : "Boot");
            yield return null;

            float deadline = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != "Game" ||
                   Object.FindAnyObjectByType<Player>() == null ||
                   Object.FindAnyObjectByType<LevelView>() == null)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "Game scene did not finish loading.");
                yield return null;
            }

            yield return new WaitForSecondsRealtime(1f);
            LogAssert.ignoreFailingMessages = false;
        }

        [TearDown]
        public void DestroyCones()
        {
            foreach (GameObject cone in _spawned)
            {
                if (cone != null)
                    Object.Destroy(cone);
            }

            _spawned.Clear();
        }

        [UnityTest]
        [Category("Performance")]
        public IEnumerator FiftyCones_OcclusionPassStaysWithinBudget()
        {
            Vector3[] points = Object.FindAnyObjectByType<LevelPathMover>().GetWorldPoints();
            VisionType[] shapes = (VisionType[])Enum.GetValues(typeof(VisionType));
            for (int i = 0; i < Cones; i++)
            {
                Vector3 side = Vector3.right * (i / points.Length) * 3f;
                GameObject prefab = Resources.Load<GameObject>("VisionField/" + shapes[i % shapes.Length]);
                _spawned.Add(Object.Instantiate(prefab, points[i % points.Length] + side + Vector3.up, Quaternion.Euler(0f, i * 37f, 0f)));
            }

            // Run the pass explicitly: in batch mode no camera renders, so the per-frame hook never fires.
            Recorder recorder = Recorder.Get(VisionOcclusion.ProfilerSampleName);
            recorder.enabled = true;
            for (int i = 0; i < WarmupFrames; i++)
            {
                VisionOcclusion.RenderImmediately();
                yield return null;
            }

            System.Diagnostics.Stopwatch watch = new();
            double gpu = 0;
            int gpuFrames = 0;
            for (int i = 0; i < MeasuredFrames; i++)
            {
                watch.Start();
                VisionOcclusion.RenderImmediately();
                watch.Stop();
                yield return null;

                if (recorder.gpuElapsedNanoseconds > 0)
                {
                    gpu += recorder.gpuElapsedNanoseconds / 1e6;
                    gpuFrames++;
                }
            }

            recorder.enabled = false;
            Assert.Greater(VisionOcclusion.Region.z, 0f, "The occlusion pass did not run.");
            double cpuPerFrame = watch.Elapsed.TotalMilliseconds / MeasuredFrames;
            string gpuText = gpuFrames > 0 ? $"{gpu / gpuFrames:F3} ms" : "unavailable";
            Debug.Log($"[OcclusionLoad] {VisionOcclusion.RegisteredCount} cones, region {VisionOcclusion.Region.z:F0} m: " +
                      $"CPU {cpuPerFrame:F3} ms, GPU {gpuText} per frame ({SystemInfo.graphicsDeviceType}).");

            Assert.GreaterOrEqual(VisionOcclusion.RegisteredCount, Cones, "Every cone should get an atlas row.");
            Assert.Less(cpuPerFrame, CpuBudgetMilliseconds, "The occlusion pass is over its CPU budget.");
        }
    }
}
