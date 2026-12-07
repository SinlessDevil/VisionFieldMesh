using System;
using System.Collections.Generic;
using Code;
using Code.VisionCone;
using SinlessDevil.Vision;
using Code.VisionCone.Factory;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode
{
    /// <summary>
    /// Spawns test objects far from the origin, so colliders in whatever scene is open can't
    /// interfere with raycasts, and destroys everything it spawned after each test.
    /// </summary>
    public abstract class VisionTestSandbox
    {
        protected static readonly Vector3 Origin = new(5000f, 200f, 5000f);
        protected const int EnemyLayer = 6;
        protected const float EnemyRadius = 1f;

        private readonly List<Object> _spawned = new();

        public static IEnumerable<VisionType> AllVisionTypes => (VisionType[])Enum.GetValues(typeof(VisionType));

        [SetUp]
        public void AssertSandboxIsEmpty() =>
            Assert.IsEmpty(Physics.OverlapSphere(Origin, 50f), "Something already occupies the test area.");

        [TearDown]
        public void DestroySpawned()
        {
            foreach (Object spawned in _spawned)
            {
                if (spawned != null)
                    Object.DestroyImmediate(spawned);
            }

            _spawned.Clear();
            Physics.SyncTransforms();
        }

        protected VisionField SpawnVision(VisionType visionType)
        {
            GameObject prefab = Resources.Load<GameObject>("VisionField/" + visionType);
            Assert.IsNotNull(prefab, $"Prefab Resources/VisionCone/{visionType} is missing.");

            GameObject instance = Object.Instantiate(prefab, Origin, Quaternion.identity);
            Track(instance);

            VisionField field = instance.GetComponent<VisionField>();
            // Instances share the prefab's shape object; give each its own so tests can change it freely.
            field.Shape = Clone(field.Shape);

            // Tests drive Update() directly, so check on every call instead of on the runtime interval.
            TestReflection.SetField(field.Detector, "_detectionInterval", 0f);
            return field;
        }

        private static SinlessDevil.Vision.Shapes.VisionShape Clone(SinlessDevil.Vision.Shapes.VisionShape shape) =>
            (SinlessDevil.Vision.Shapes.VisionShape)JsonUtility.FromJson(JsonUtility.ToJson(shape), shape.GetType());

        protected Enemy SpawnEnemy(Vector3 planePosition)
        {
            GameObject prefab = Resources.Load<GameObject>("Enemies/Enemy");
            Vector3 rootPosition = new(planePosition.x, Origin.y - 1f, planePosition.z);
            GameObject instance = Object.Instantiate(prefab, rootPosition, Quaternion.identity);
            Track(instance);
            Physics.SyncTransforms();
            return instance.GetComponent<Enemy>();
        }

        protected GameObject SpawnWall(Vector3 center, Vector3 forward, float width)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Track(wall);
            wall.layer = 0;
            wall.transform.position = new Vector3(center.x, Origin.y, center.z);
            wall.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            wall.transform.localScale = new Vector3(width, 10f, 0.2f);
            Physics.SyncTransforms();
            return wall;
        }

        protected void Track(Object obj)
        {
            if (obj != null)
                _spawned.Add(obj);
        }

        protected static Mesh Regenerate(VisionField vision)
        {
            Physics.SyncTransforms();
            vision.Mesh.Rebuild();
            return vision.Mesh.Mesh;
        }

        protected static Enemy FindTarget(VisionFieldDetector detector)
        {
            Physics.SyncTransforms();
            return (Enemy)TestReflection.Invoke(detector, "FindVisibleTarget");
        }

        /// <summary>The fan centre of the mesh (vertex 0) and its outline vertices, in world space.</summary>
        protected static (Vector3 center, List<Vector3> outline) GetWorldOutline(VisionField vision, Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            Vector3 center = vision.transform.TransformPoint(vertices[0]);
            List<Vector3> outline = new();
            for (int i = 1; i < vertices.Length; i++)
                outline.Add(vision.transform.TransformPoint(vertices[i]));

            return (center, outline);
        }

        protected static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
