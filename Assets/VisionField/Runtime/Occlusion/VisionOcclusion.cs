using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace SinlessDevil.Vision.Occlusion
{
    /// <summary>
    /// GPU occlusion for vision fields. Once per rendered frame it
    /// <list type="number">
    /// <item>draws the obstacle colliders around all registered cones into a top-down mask of their cross-section
    /// at the cones' eye height (the slice), and</item>
    /// <item>marches that mask from every cone's fan centre in <see cref="AngleBins"/> directions, writing the
    /// distance to the first obstacle into one row of the polar atlas per cone.</item>
    /// </list>
    /// The <c>VisionField/Cone</c> shader reads the atlas to hide the parts of each static field behind walls,
    /// so no per-frame raycasts or mesh rebuilds are needed.
    /// </summary>
    public static class VisionOcclusion
    {
        public const int MaxCones = 64;
        public const int AngleBins = 512;
        public const int SliceResolution = 1024;

        /// <summary>Profiler sample (CPU and GPU) around the occlusion work of a frame.</summary>
        public const string ProfilerSampleName = "VisionOcclusion";

        private const float MinRegionSize = 8f;
        private const float MaxRegionSize = 256f;
        private const float RegionMargin = 1f;
        private const float OccluderQueryHalfHeight = 1000f;

        // Matches MarchSteps in VisionPolarOcclusion.shader: slice lines are at least this fraction of a march step wide.
        private const int MarchSteps = 128;
        private const float LineWidthPerStep = 0.6f;

        private static readonly int RegionId = Shader.PropertyToID("_VisionOccluderRegion");
        private static readonly int SliceHeightId = Shader.PropertyToID("_VisionSliceHeight");
        private static readonly int MaskId = Shader.PropertyToID("_VisionOccluderMask");
        private static readonly int AtlasId = Shader.PropertyToID("_VisionOcclusionAtlas");
        private static readonly int OriginsId = Shader.PropertyToID("_VisionConeOrigins");
        private static readonly int DataId = Shader.PropertyToID("_VisionConeData");
        private static readonly int ParamsId = Shader.PropertyToID("_VisionOcclusionParams");
        private static readonly int LineHalfWidthId = Shader.PropertyToID("_VisionLineHalfWidth");
        private static readonly int VerticesId = Shader.PropertyToID("_OccluderVertices");
        private static readonly int IndicesId = Shader.PropertyToID("_OccluderIndices");
        private static readonly int Index32Id = Shader.PropertyToID("_OccluderIndex32");
        private static readonly int IndexStartId = Shader.PropertyToID("_OccluderIndexStart");
        private static readonly int BaseVertexId = Shader.PropertyToID("_OccluderBaseVertex");
        private static readonly int VertexStrideId = Shader.PropertyToID("_OccluderVertexStride");
        private static readonly int PositionOffsetId = Shader.PropertyToID("_OccluderPositionOffset");

        // Collects GPU timings too, unlike a plain named sample.
        private static readonly CustomSampler Sampler = CustomSampler.Create(ProfilerSampleName, true);

        private static readonly VisionFieldMesh[] Slots = new VisionFieldMesh[MaxCones];
        private static readonly Vector4[] Origins = new Vector4[MaxCones];
        private static readonly Vector4[] Data = new Vector4[MaxCones];
        private static readonly Collider[] Occluders = new Collider[4096];
        private static readonly Dictionary<Mesh, MeshBuffers> MeshBufferCache = new();

        private static int _registeredCount;
        private static int _lastRenderedFrame = -1;
        private static bool _isHooked;
        private static bool _hasWarnedFull;

        private static CommandBuffer _commands;
        private static MaterialPropertyBlock _properties;
        private static RenderTexture _sliceMask;
        private static RenderTexture _atlas;
        private static Material _sliceMaterial;
        private static Material _polarMaterial;
        private static Mesh _cube;
        private static Mesh _sphere;
        private static Mesh _capsule;

        public static int RegisteredCount => _registeredCount;

        /// <summary>The polar atlas (columns = world angle -PI..PI, rows = cone slots); null until first rendered.</summary>
        public static RenderTexture Atlas => _atlas;

        /// <summary>The top-down obstacle cross-section of the last frame; null until first rendered.</summary>
        public static RenderTexture SliceMask => _sliceMask;

        /// <summary>World XZ of the slice mask's min corner (xy), its size (z) and 1 / size (w).</summary>
        public static Vector4 Region { get; private set; }

        public static float SliceHeight { get; private set; }

        /// <summary>Reserves an atlas row for the cone; returns -1 when all rows are taken.</summary>
        public static int Register(VisionFieldMesh cone)
        {
            for (int i = 0; i < MaxCones; i++)
            {
                if (Slots[i] == cone)
                    return i;
            }

            for (int i = 0; i < MaxCones; i++)
            {
                if (Slots[i] != null)
                    continue;

                Slots[i] = cone;
                _registeredCount++;
                Hook();
                return i;
            }

            if (!_hasWarnedFull)
            {
                Debug.LogWarning($"VisionOcclusion: more than {MaxCones} GPU-occluded vision fields; extra ones are drawn without occlusion.");
                _hasWarnedFull = true;
            }

            return -1;
        }

        public static void Unregister(VisionFieldMesh cone)
        {
            for (int i = 0; i < MaxCones; i++)
            {
                if (Slots[i] != cone)
                    continue;

                Slots[i] = null;
                Origins[i] = Vector4.zero;
                _registeredCount--;
            }

            if (_registeredCount == 0)
                Unhook();
        }

        /// <summary>Builds the mask and atlas right now (outside rendering), e.g. for tests or tools.</summary>
        public static void RenderImmediately()
        {
            if (!BuildCommands())
                return;

            Graphics.ExecuteCommandBuffer(_commands);
            _lastRenderedFrame = Time.renderedFrameCount;
        }

        private static void Hook()
        {
            if (_isHooked)
                return;

            RenderPipelineManager.beginContextRendering += OnBeginContextRendering;
            _isHooked = true;
        }

        private static void Unhook()
        {
            if (!_isHooked)
                return;

            RenderPipelineManager.beginContextRendering -= OnBeginContextRendering;
            _isHooked = false;
        }

        private static void OnBeginContextRendering(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (Time.renderedFrameCount == _lastRenderedFrame || !BuildCommands())
                return;

            _lastRenderedFrame = Time.renderedFrameCount;
            context.ExecuteCommandBuffer(_commands);
            context.Submit();
        }

        private static bool BuildCommands()
        {
            if (!EnsureResources() || !GatherCones(out Vector2 min, out Vector2 max, out int occluderMask, out float maxReach))
                return false;

            Vector2 center = (min + max) * 0.5f;
            float size = Mathf.Clamp(Mathf.Max(max.x - min.x, max.y - min.y) + RegionMargin * 2f, MinRegionSize, MaxRegionSize);
            Vector2 corner = center - Vector2.one * (size * 0.5f);
            Region = new Vector4(corner.x, corner.y, size, 1f / size);

            _commands.Clear();
            _commands.BeginSample(Sampler);
            _commands.SetGlobalVector(RegionId, Region);
            _commands.SetGlobalFloat(SliceHeightId, SliceHeight);
            // Lines must be wider than one march step, or the polar march could step over a thin wall.
            float texel = size / SliceResolution;
            _commands.SetGlobalFloat(LineHalfWidthId, Mathf.Max(texel, maxReach / MarchSteps * LineWidthPerStep));

            _commands.SetRenderTarget(_sliceMask);
            _commands.ClearRenderTarget(false, true, Color.clear);
            DrawOccluders(new Vector3(center.x, SliceHeight, center.y), size * 0.5f, occluderMask);

            _commands.SetGlobalVectorArray(OriginsId, Origins);
            _commands.SetGlobalVectorArray(DataId, Data);
            _commands.SetGlobalVector(ParamsId, new Vector4(MaxCones, AngleBins, 0f, 0f));
            _commands.SetGlobalTexture(MaskId, _sliceMask);

            _commands.SetRenderTarget(_atlas);
            _commands.DrawProcedural(Matrix4x4.identity, _polarMaterial, 0, MeshTopology.Triangles, 3);
            _commands.SetGlobalTexture(AtlasId, _atlas);
            _commands.EndSample(Sampler);
            return true;
        }

        private static bool GatherCones(out Vector2 min, out Vector2 max, out int occluderMask, out float maxReach)
        {
            maxReach = 0f;
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            occluderMask = 0;
            float heightSum = 0f;
            int active = 0;

            for (int i = 0; i < MaxCones; i++)
            {
                VisionFieldMesh cone = Slots[i];
                if (cone == null || !cone.isActiveAndEnabled)
                {
                    Origins[i] = Vector4.zero;
                    continue;
                }

                VisionField field = cone.Field;
                Vector3 origin = field.FanCenterWorld;
                float reach = field.WorldReach;
                Origins[i] = new Vector4(origin.x, origin.y, origin.z, reach);
                Data[i] = new Vector4(cone.RaycastOffset, 0f, 0f, 0f);

                min = Vector2.Min(min, new Vector2(origin.x - reach, origin.z - reach));
                max = Vector2.Max(max, new Vector2(origin.x + reach, origin.z + reach));
                occluderMask |= cone.ObstacleMask;
                maxReach = Mathf.Max(maxReach, reach);
                heightSum += origin.y;
                active++;
            }

            // One slice for all cones: their average eye height.
            SliceHeight = active > 0 ? heightSum / active : 0f;
            return active > 0;
        }

        private static void DrawOccluders(Vector3 center, float halfSize, int mask)
        {
            Vector3 halfExtents = new(halfSize, OccluderQueryHalfHeight, halfSize);
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, Occluders, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                switch (Occluders[i])
                {
                    case MeshCollider meshCollider when meshCollider.sharedMesh != null:
                        DrawSlice(meshCollider.sharedMesh, meshCollider.transform.localToWorldMatrix);
                        break;

                    case BoxCollider box:
                        DrawSlice(_cube, box.transform.localToWorldMatrix * Matrix4x4.TRS(box.center, Quaternion.identity, box.size));
                        break;

                    case SphereCollider sphere:
                    {
                        Transform t = sphere.transform;
                        float scale = MaxAbs(t.lossyScale) * sphere.radius * 2f;
                        DrawSlice(_sphere, Matrix4x4.TRS(t.TransformPoint(sphere.center), t.rotation, Vector3.one * scale));
                        break;
                    }

                    case CapsuleCollider capsule:
                    {
                        Transform t = capsule.transform;
                        Quaternion axis = capsule.direction switch
                        {
                            0 => Quaternion.Euler(0f, 0f, 90f),
                            2 => Quaternion.Euler(90f, 0f, 0f),
                            _ => Quaternion.identity,
                        };
                        float radius = capsule.radius * MaxAbs(t.lossyScale);
                        Vector3 scale = new(radius * 2f, capsule.height * 0.5f * MaxAbs(t.lossyScale), radius * 2f);
                        DrawSlice(_capsule, Matrix4x4.TRS(t.TransformPoint(capsule.center), t.rotation * axis, scale));
                        break;
                    }
                }
            }
        }

        // One procedural draw per submesh: 6 vertices (a quad) per source triangle, built in the vertex shader.
        private static void DrawSlice(Mesh mesh, Matrix4x4 localToWorld)
        {
            if (!TryGetBuffers(mesh, out MeshBuffers buffers))
                return;

            _properties.SetBuffer(VerticesId, buffers.Vertices);
            _properties.SetBuffer(IndicesId, buffers.Indices);
            _properties.SetInt(Index32Id, buffers.Index32 ? 1 : 0);
            _properties.SetInt(VertexStrideId, buffers.Stride);
            _properties.SetInt(PositionOffsetId, buffers.PositionOffset);

            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                SubMeshDescriptor descriptor = mesh.GetSubMesh(sub);
                if (descriptor.topology != MeshTopology.Triangles || descriptor.indexCount < 3)
                    continue;

                _properties.SetInt(IndexStartId, descriptor.indexStart);
                _properties.SetInt(BaseVertexId, descriptor.baseVertex);
                _commands.DrawProcedural(localToWorld, _sliceMaterial, 0, MeshTopology.Triangles, descriptor.indexCount / 3 * 6, 1, _properties);
            }
        }

        private static bool TryGetBuffers(Mesh mesh, out MeshBuffers buffers)
        {
            if (MeshBufferCache.TryGetValue(mesh, out buffers))
                return buffers != null;

            bool supported = mesh.HasVertexAttribute(VertexAttribute.Position) &&
                             mesh.GetVertexAttributeFormat(VertexAttribute.Position) == VertexAttributeFormat.Float32 &&
                             mesh.GetVertexAttributeDimension(VertexAttribute.Position) >= 3;
            if (!supported)
            {
                Debug.LogWarning($"VisionOcclusion: mesh '{mesh.name}' has no 32-bit float positions and is ignored as an occluder.");
                MeshBufferCache[mesh] = null;
                return false;
            }

            // Raw access lets the slice shader read positions and indices straight from the mesh's GPU buffers.
            mesh.vertexBufferTarget |= GraphicsBuffer.Target.Raw;
            mesh.indexBufferTarget |= GraphicsBuffer.Target.Raw;

            int stream = mesh.GetVertexAttributeStream(VertexAttribute.Position);
            buffers = new MeshBuffers
            {
                Vertices = mesh.GetVertexBuffer(stream),
                Indices = mesh.GetIndexBuffer(),
                Stride = mesh.GetVertexBufferStride(stream),
                PositionOffset = mesh.GetVertexAttributeOffset(VertexAttribute.Position),
                Index32 = mesh.indexFormat == IndexFormat.UInt32,
            };
            MeshBufferCache[mesh] = buffers;
            return true;
        }

        private static bool EnsureResources()
        {
            if (_polarMaterial != null && _sliceMask != null && _sliceMask.IsCreated() && _atlas != null && _atlas.IsCreated())
                return true;

            Shader sliceShader = Resources.Load<Shader>("VisionField/Shaders/VisionOccluderSlice");
            Shader polarShader = Resources.Load<Shader>("VisionField/Shaders/VisionPolarOcclusion");
            if (sliceShader == null || polarShader == null || !sliceShader.isSupported || !polarShader.isSupported)
                return false;

            _sliceMaterial ??= new Material(sliceShader) { hideFlags = HideFlags.HideAndDontSave };
            _polarMaterial ??= new Material(polarShader) { hideFlags = HideFlags.HideAndDontSave };
            _commands ??= new CommandBuffer { name = "Vision Occlusion" };
            _properties ??= new MaterialPropertyBlock();

            RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf)
                ? RenderTextureFormat.RHalf
                : RenderTextureFormat.RFloat;

            _sliceMask = CreateTarget(_sliceMask, SliceResolution, SliceResolution, 0, RenderTextureFormat.R8, FilterMode.Point, "VisionOccluderMask");
            _atlas = CreateTarget(_atlas, AngleBins, MaxCones, 0, format, FilterMode.Bilinear, "VisionOcclusionAtlas");

            _cube ??= PrimitiveMesh(PrimitiveType.Cube);
            _sphere ??= PrimitiveMesh(PrimitiveType.Sphere);
            _capsule ??= PrimitiveMesh(PrimitiveType.Capsule);
            return true;
        }

        private static RenderTexture CreateTarget(RenderTexture current, int width, int height, int depth, RenderTextureFormat format, FilterMode filter, string name)
        {
            if (current != null && current.IsCreated())
                return current;

            if (current != null)
                current.Release();

            RenderTexture texture = new(width, height, depth, format)
            {
                name = name,
                filterMode = filter,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.Create();
            return texture;
        }

        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            // A private copy: built-in meshes can't have their buffer targets changed for raw access.
            GameObject primitive = GameObject.CreatePrimitive(type);
            Mesh mesh = Object.Instantiate(primitive.GetComponent<MeshFilter>().sharedMesh);
            mesh.hideFlags = HideFlags.HideAndDontSave;
            Object.DestroyImmediate(primitive);
            return mesh;
        }

        private sealed class MeshBuffers
        {
            public GraphicsBuffer Vertices;
            public GraphicsBuffer Indices;
            public int Stride;
            public int PositionOffset;
            public bool Index32;
        }

        private static float MaxAbs(Vector3 v) => Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));
    }
}
