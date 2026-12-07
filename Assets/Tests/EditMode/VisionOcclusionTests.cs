using System.Collections.Generic;
using Code.VisionCone;
using SinlessDevil.Vision;
using Code.VisionCone.Factory;
using SinlessDevil.Vision.Occlusion;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tests.EditMode
{
    /// <summary>
    /// The GPU occlusion atlas must agree with physics: for every one of the 512 directions, the distance it stores
    /// equals a horizontal raycast from the cone's fan centre at eye height.
    /// </summary>
    public class VisionOcclusionTests : VisionTestSandbox
    {
        private const float DistanceTolerance = 0.2f;
        private const float AllowedMismatchShare = 0.03f;

        [TestCaseSource(nameof(AllVisionTypes))]
        public void GpuAtlas_MatchesPhysicsRaycasts(VisionType visionType)
        {
            VisionField field = SpawnVision(visionType);
            Assert.AreEqual(VisionOcclusionMode.Gpu, field.Mesh.OcclusionMode, "Prefabs should use GPU occlusion.");
            Assert.GreaterOrEqual(field.Mesh.OcclusionSlot, 0, "The cone should get an atlas row.");

            Vector3 origin = field.FanCenterWorld;
            float reach = field.WorldReach;
            BuildObstacles(origin, reach);

            List<string> mismatches = CompareWithPhysics(field, origin, reach, out int blockedBins);

            Assert.Greater(blockedBins, VisionOcclusion.AngleBins / 10, "Precondition: the walls should block part of the field.");
            Assert.LessOrEqual(mismatches.Count, VisionOcclusion.AngleBins * AllowedMismatchShare,
                $"{mismatches.Count}/{VisionOcclusion.AngleBins} directions disagree with physics:\n" + string.Join("\n", mismatches.GetRange(0, Mathf.Min(15, mismatches.Count))));
        }

        [Test]
        public void GpuAtlas_LowBoxBelowEyeAndRoofAboveEye_DoNotBlock()
        {
            VisionField field = SpawnVision(VisionType.VisionCircle);
            Vector3 origin = field.FanCenterWorld;
            float reach = field.WorldReach;

            SpawnBlock(origin + new Vector3(reach * 0.5f, -0.6f, 0f), new Vector3(1f, 0.8f, 6f));
            SpawnBlock(origin + new Vector3(-reach * 0.5f, 3f, 0f), new Vector3(1f, 1f, 6f));

            float[] row = RenderAndReadRow(field.Mesh.OcclusionSlot);
            float east = row[BinFor(0f)];
            float west = row[BinFor(Mathf.PI)];

            Assert.AreEqual(reach, east, DistanceTolerance, "A box whose top is below eye height must not block.");
            Assert.AreEqual(reach, west, DistanceTolerance, "A roof above eye height must not block.");
        }

        [Test]
        public void GpuAtlas_FollowsAMovingCone()
        {
            VisionField field = SpawnVision(VisionType.VisionCircle);
            Vector3 origin = field.FanCenterWorld;
            SpawnWall(origin + new Vector3(3f, 0f, 0f), Vector3.right, 4f);

            float before = RenderAndReadRow(field.Mesh.OcclusionSlot)[BinFor(0f)];
            field.transform.position += new Vector3(-1f, 0f, 0f);
            Physics.SyncTransforms();
            float after = RenderAndReadRow(field.Mesh.OcclusionSlot)[BinFor(0f)];

            Assert.AreEqual(3f - 0.1f, before, DistanceTolerance);
            Assert.AreEqual(4f - 0.1f, after, DistanceTolerance);
        }

        // The level's colliders are large open/one-sided meshes, unlike the sandbox cubes; occlusion must still match physics.
        [Test]
        public void GpuAtlas_MatchesPhysicsRaycasts_InTheGameLevel()
        {
            const string gameScenePath = "Assets/Scenes/Game.unity";
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(gameScenePath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
                scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(gameScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);

            try
            {
                LevelPathMoverPoints(scene, out Vector3[] points);
                int compared = 0;
                List<string> report = new();
                int totalMismatches = 0;
                int totalBlocked = 0;

                for (int p = 0; p < points.Length; p += 3)
                {
                    VisionField field = SpawnVision(VisionType.VisionCircle);
                    field.transform.position = points[p] + Vector3.up;
                    Physics.SyncTransforms();

                    List<string> mismatches = CompareWithPhysics(field, field.FanCenterWorld, field.WorldReach, out int blocked);
                    totalMismatches += mismatches.Count;
                    totalBlocked += blocked;
                    compared += VisionOcclusion.AngleBins;
                    report.Add($"point {p}: {mismatches.Count} mismatches, {blocked} blocked bins");
                    Object.DestroyImmediate(field.gameObject);
                }

                Debug.Log("[Occlusion] Game level: " + string.Join("; ", report));
                Assert.Greater(totalBlocked, 0, "Precondition: some level geometry should block the sampled cones.");
                Assert.LessOrEqual(totalMismatches, compared * 0.05f,
                    $"{totalMismatches}/{compared} directions disagree with physics in the Game level:\n" + string.Join("\n", report));
            }
            finally
            {
                if (openedHere)
                    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void LevelPathMoverPoints(UnityEngine.SceneManagement.Scene scene, out Vector3[] points)
        {
            Code.Levels.LevelPathMover path = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                path = root.GetComponentInChildren<Code.Levels.LevelPathMover>(true);
                if (path != null)
                    break;
            }

            Assert.IsNotNull(path, "Game scene has no LevelPathMover.");
            points = path.GetWorldPoints();
        }

        [Test]
        public void MeshInGpuMode_StaysStaticNextToWalls()
        {
            VisionField field = SpawnVision(VisionType.VisionSquare);
            SpawnWall(field.FanCenterWorld + new Vector3(0f, 0f, 2f), Vector3.forward, 6f);

            Regenerate(field);

            Assert.IsFalse(field.Mesh.IsClipped, "GPU mode must not clip vertices on the CPU.");
        }

        private void BuildObstacles(Vector3 origin, float reach)
        {
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f + 15f;
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                SpawnWall(origin + direction * reach * (0.35f + 0.08f * i), direction, reach * 0.3f);
            }
        }

        private List<string> CompareWithPhysics(VisionField field, Vector3 origin, float reach, out int blockedBins)
        {
            float[] row = RenderAndReadRow(field.Mesh.OcclusionSlot);
            int mask = field.Mesh.ObstacleMask;
            List<string> mismatches = new();
            blockedBins = 0;

            for (int bin = 0; bin < VisionOcclusion.AngleBins; bin++)
            {
                float angle = (bin + 0.5f) / VisionOcclusion.AngleBins * Mathf.PI * 2f - Mathf.PI;
                Vector3 direction = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float expected = Physics.Raycast(origin, direction, out RaycastHit hit, reach, mask, QueryTriggerInteraction.Ignore)
                    ? hit.distance
                    : reach;

                if (expected < reach - DistanceTolerance)
                    blockedBins++;

                if (Mathf.Abs(row[bin] - expected) > DistanceTolerance)
                    mismatches.Add($"angle {angle * Mathf.Rad2Deg:F1}°: gpu {row[bin]:F2} vs physics {expected:F2}");
            }

            return mismatches;
        }

        private GameObject SpawnBlock(Vector3 center, Vector3 size)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Track(block);
            block.transform.position = center;
            block.transform.localScale = size;
            Physics.SyncTransforms();
            return block;
        }

        private static int BinFor(float angle) =>
            Mathf.Clamp(Mathf.FloorToInt((angle + Mathf.PI) / (Mathf.PI * 2f) * VisionOcclusion.AngleBins), 0, VisionOcclusion.AngleBins - 1);

        private static float[] RenderAndReadRow(int slot)
        {
            Physics.SyncTransforms();
            VisionOcclusion.RenderImmediately();
            RenderTexture atlas = VisionOcclusion.Atlas;
            Assert.IsNotNull(atlas, "The occlusion atlas was not created (shaders missing or unsupported?).");

            AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(atlas, 0, 0, atlas.width, slot, 1, 0, 1);
            request.WaitForCompletion();
            Assert.IsFalse(request.hasError, "GPU readback failed.");

            float[] row = new float[atlas.width];
            if (atlas.format == RenderTextureFormat.RHalf)
            {
                NativeArray<ushort> data = request.GetData<ushort>();
                for (int i = 0; i < row.Length; i++)
                    row[i] = Mathf.HalfToFloat(data[i]);
            }
            else
            {
                NativeArray<float> data = request.GetData<float>();
                for (int i = 0; i < row.Length; i++)
                    row[i] = data[i];
            }

            return row;
        }
    }
}
