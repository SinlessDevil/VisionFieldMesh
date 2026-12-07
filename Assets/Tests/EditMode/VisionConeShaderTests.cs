using System.Collections.Generic;
using System.Linq;
using Code.VisionCone;
using SinlessDevil.Vision;
using Code.VisionCone.Factory;
using SinlessDevil.Vision.Occlusion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Tests.EditMode
{
    /// <summary>
    /// Renders GPU-occluded cones from above and checks the final pixels: with nothing blocking, the whole shape
    /// must be drawn right up to its farthest points (corners, tips, the top of an arc).
    /// </summary>
    public class VisionConeShaderTests : VisionTestSandbox
    {
        private const int Resolution = 512;
        private const float InwardDistance = 0.2f;
        private const float MinimumRed = 0.08f;

        [TestCaseSource(nameof(AllVisionTypes))]
        public void UnblockedField_IsDrawnUpToItsFarthestPoints(VisionType visionType)
        {
            VisionField field = SpawnVision(visionType);
            Regenerate(field);
            VisionOcclusion.RenderImmediately();

            Vector3 center = field.FanCenterWorld;
            List<Vector3> farthest = FarthestOutlinePoints(field);
            Vector3 centroid = Centroid(field);
            Texture2D image = RenderFromAbove(field, out Camera camera);

            List<string> missing = new();
            foreach (Vector3 outlinePoint in farthest)
            {
                Vector3 sample = Inward(outlinePoint, center, centroid);
                Color pixel = SamplePixel(image, camera, sample);
                if (pixel.r < MinimumRed)
                    missing.Add($"({sample.x - Origin.x:F1}, {sample.z - Origin.z:F1}) red={pixel.r:F2}");
            }

            Debug.Log($"[ConeShader] {visionType}: slot {field.Mesh.OcclusionSlot}, reach {field.WorldReach:F2}, farthest {farthest.Count}, " +
                      "red at samples: " + string.Join(" ", farthest.Select(p => SamplePixel(image, camera, Inward(p, center, centroid)).r.ToString("F2"))));

            Color inside = SamplePixel(image, camera, center + (farthest[0] - center) * 0.5f);
            Assert.Greater(inside.r, MinimumRed, "Precondition: the field should be visible halfway out.");
            Assert.IsEmpty(missing, "The field is cut short at its farthest points: " + string.Join(", ", missing));
        }

        // A few pixels inside the shape: towards both the fan centre and the centroid, so a corner whose two sides
        // run towards those points (a triangle's far corners) isn't sampled on its boundary.
        private static Vector3 Inward(Vector3 outlinePoint, Vector3 center, Vector3 centroid) =>
            outlinePoint +
            Vector3.ClampMagnitude(center - outlinePoint, 1f).normalized * InwardDistance +
            Vector3.ClampMagnitude(centroid - outlinePoint, 1f).normalized * InwardDistance;

        private static Vector3 Centroid(VisionField field)
        {
            List<Vector2> outline = new();
            field.Shape.GetOutline(outline);
            outline.Add(field.Shape.FanCenter);
            Vector2 sum = Vector2.zero;
            foreach (Vector2 point in outline)
                sum += point;

            return field.ToWorld(sum / outline.Count);
        }

        private static List<Vector3> FarthestOutlinePoints(VisionField field)
        {
            List<Vector2> outline = new();
            field.Shape.GetOutline(outline);
            Vector2 center = field.Shape.FanCenter;
            float reach = outline.Max(p => (p - center).magnitude);

            // Every outline point within 2% of the farthest one: square corners, triangle ends, the top of an arc.
            return outline.Where(p => (p - center).magnitude >= reach * 0.98f).Select(field.ToWorld).ToList();
        }

        private Texture2D RenderFromAbove(VisionField field, out Camera camera)
        {
            float reach = field.WorldReach + Vector3.Distance(field.FanCenterWorld, field.transform.position) + 1f;
            GameObject cameraObject = new("ShaderTestCamera");
            Track(cameraObject);
            camera = cameraObject.AddComponent<Camera>();
            camera.transform.SetPositionAndRotation(field.transform.position + Vector3.up * 50f, Quaternion.Euler(90f, 0f, 0f));
            camera.orthographic = true;
            camera.orthographicSize = reach;
            camera.aspect = 1f; // Matches the square target; otherwise WorldToViewportPoint uses the screen aspect.
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.enabled = false;

            RenderTexture target = new(Resolution, Resolution, 24, RenderTextureFormat.ARGB32);
            target.Create();
            try
            {
                RenderPipeline.StandardRequest request = new() { destination = target };
                Assert.IsTrue(RenderPipeline.SupportsRenderRequest(camera, request), "The render pipeline can't render on request.");
                RenderPipeline.SubmitRenderRequest(camera, request);

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = target;
                Texture2D image = new(Resolution, Resolution, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, Resolution, Resolution), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                Track(image);
                return image;
            }
            finally
            {
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static Color SamplePixel(Texture2D image, Camera camera, Vector3 world)
        {
            Vector3 viewport = camera.WorldToViewportPoint(world);
            int x = Mathf.Clamp(Mathf.RoundToInt(viewport.x * Resolution), 0, Resolution - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(viewport.y * Resolution), 0, Resolution - 1);
            return image.GetPixel(x, y);
        }
    }
}
