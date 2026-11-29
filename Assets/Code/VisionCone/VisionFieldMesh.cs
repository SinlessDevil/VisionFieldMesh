using System.Collections.Generic;
using Code.VisionCone.Shapes;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;

namespace Code.VisionCone
{
    /// <summary>
    /// Draws a <see cref="VisionField"/> as a triangle fan from the shape's centre to its outline.
    /// Triangles, normals and UVs are built once per shape; while moving, only vertices change, and only
    /// when obstacles are actually within reach (otherwise the static, unclipped field is kept).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(VisionField), typeof(MeshFilter), typeof(MeshRenderer))]
    public class VisionFieldMesh : MonoBehaviour
    {
        private const float SlabHalfThickness = 0.05f;

        [BoxGroup("Rendering")] [SerializeField] private MeshFilter _meshFilter;
        [BoxGroup("Rendering")] [SerializeField] private MeshRenderer _meshRenderer;
        [BoxGroup("Rendering")] [SerializeField] private Material _coneMaterial;
        [BoxGroup("Rendering")] [SerializeField] private int _sortOrder = 1;

        [BoxGroup("Obstacles")] [Tooltip("Clip the field against obstacles on the CPU.")]
        [BoxGroup("Obstacles")] [SerializeField] private bool _clipAgainstObstacles = true;
        [BoxGroup("Obstacles")] [SerializeField] private LayerMask _obstacleMask = ~0;
        [BoxGroup("Obstacles")] [SerializeField, Min(0f)] private float _raycastOffset = 0.5f;
        [BoxGroup("Obstacles")] [SerializeField] private bool _isShowDebug = true;

        private readonly List<Vector2> _outline = new();
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector3> _staticVertices = new();
        private readonly List<int> _triangles = new();
        private readonly List<Vector3> _normals = new();
        private readonly List<Vector2> _uv = new();

        private VisionField _field;
        private Mesh _mesh;
        private int _topologyHash;
        private bool _isClipped;
        private Vector3 _lastPosition;
        private Quaternion _lastRotation;

        public Mesh Mesh => _mesh;

        public bool IsClipped => _isClipped;

        private void OnEnable()
        {
            _field = GetComponent<VisionField>();
            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
            SetUpRenderer();
            Rebuild();
        }

        private void OnDestroy()
        {
            if (_mesh == null)
                return;

            if (Application.isPlaying)
                Destroy(_mesh);
            else
                DestroyImmediate(_mesh);
        }

        private void Update()
        {
            if (_field.Shape.GetGeometryHash() != _topologyHash)
            {
                Rebuild();
                return;
            }

            if (transform.position != _lastPosition || transform.rotation != _lastRotation)
                UpdateVertices();
        }

        /// <summary>Rebuilds the whole mesh for the current shape and clips it against obstacles.</summary>
        [Button(ButtonSizes.Large)]
        [GUIColor(0.2f, 0.85f, 0.2f)]
        public void Rebuild()
        {
            EnsureMesh();
            BuildTopology();
            UpdateVertices();
        }

        private void SetUpRenderer()
        {
            if (_coneMaterial != null)
                _meshRenderer.sharedMaterial = _coneMaterial;

            _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
            _meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            _meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _meshRenderer.allowOcclusionWhenDynamic = false;
            _meshRenderer.sortingOrder = _sortOrder;
        }

        private void EnsureMesh()
        {
            if (_mesh != null)
                return;

            _mesh = new Mesh { name = nameof(VisionFieldMesh), hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            _meshFilter.sharedMesh = _mesh;
        }

        private void BuildTopology()
        {
            VisionShape shape = _field.Shape;
            shape.GetOutline(_outline);
            Vector2 center = shape.FanCenter;

            _staticVertices.Clear();
            _normals.Clear();
            _uv.Clear();
            _triangles.Clear();

            _staticVertices.Add(new Vector3(center.x, 0f, center.y));
            _normals.Add(Vector3.up);
            _uv.Add(new Vector2(0.5f, 0f));

            for (int i = 0; i < _outline.Count; i++)
            {
                _staticVertices.Add(new Vector3(_outline[i].x, 0f, _outline[i].y));
                _normals.Add(Vector3.up);
                _uv.Add(new Vector2(i / (float)Mathf.Max(1, _outline.Count - 1), 1f));
            }

            // Wind every triangle so it faces up, whichever direction the outline runs.
            bool counterClockwise = SignedArea(center, _outline) > 0f;
            int edgeCount = shape.IsClosedLoop ? _outline.Count : _outline.Count - 1;
            for (int i = 0; i < edgeCount; i++)
            {
                int a = i + 1;
                int b = (i + 1) % _outline.Count + 1;
                _triangles.Add(0);
                _triangles.Add(counterClockwise ? b : a);
                _triangles.Add(counterClockwise ? a : b);
            }

            _mesh.Clear();
            _mesh.SetVertices(_staticVertices);
            _mesh.SetNormals(_normals);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.RecalculateBounds();

            _topologyHash = shape.GetGeometryHash();
            _isClipped = false;
        }

        private void UpdateVertices()
        {
            _lastPosition = transform.position;
            _lastRotation = transform.rotation;

            if (!_clipAgainstObstacles || !ObstaclesInReach())
            {
                if (_isClipped)
                {
                    _mesh.SetVertices(_staticVertices);
                    _mesh.RecalculateBounds();
                    _isClipped = false;
                }

                return;
            }

            Vector3 origin = _field.FanCenterWorld;
            _vertices.Clear();
            _vertices.Add(_staticVertices[0]);

            for (int i = 0; i < _outline.Count; i++)
            {
                Vector3 edge = _field.ToWorld(_outline[i]);
                Vector3 toEdge = edge - origin;
                float distance = toEdge.magnitude;

                if (distance > Mathf.Epsilon &&
                    Physics.Raycast(origin, toEdge / distance, out RaycastHit hit, distance, _obstacleMask))
                {
                    edge = origin + toEdge / distance * Mathf.Max(0f, hit.distance - _raycastOffset);
                }

                _vertices.Add(transform.InverseTransformPoint(edge));
            }

            _mesh.SetVertices(_vertices);
            _mesh.RecalculateBounds();
            _isClipped = true;
        }

        // The rays are horizontal, so only obstacles crossing a thin slab at the field's height can clip it.
        private bool ObstaclesInReach()
        {
            float reach = _field.WorldReach;
            Vector3 halfExtents = new(reach, SlabHalfThickness, reach);
            return Physics.CheckBox(transform.position, halfExtents, transform.rotation, _obstacleMask);
        }

        private static float SignedArea(Vector2 center, List<Vector2> outline)
        {
            float area = 0f;
            for (int i = 0; i < outline.Count - 1; i++)
            {
                Vector2 a = outline[i] - center;
                Vector2 b = outline[i + 1] - center;
                area += a.x * b.y - a.y * b.x;
            }

            return area;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!_isShowDebug || _mesh == null || _staticVertices.Count == 0)
                return;

            Vector3 origin = _field.FanCenterWorld;
            List<Vector3> current = _isClipped ? _vertices : _staticVertices;
            for (int i = 1; i < current.Count; i++)
            {
                bool clipped = (current[i] - _staticVertices[i]).sqrMagnitude > 1e-6f;
                Gizmos.color = clipped ? Color.red : Color.green;
                Gizmos.DrawLine(origin, transform.TransformPoint(current[i]));
            }
        }
#endif
    }
}
