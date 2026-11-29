using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Code.VisionCone.Visions
{
    public class VisionCircleMesh : BaseVisionMesh
    {
        [BoxGroup("Vision Circle Mesh Settings")] [SerializeField] private float _visionAngle = 360f;
        [BoxGroup("Vision Circle Mesh Settings")] [SerializeField] private float _visionRange = 1f;
        [BoxGroup("Vision Circle Mesh Settings")] [SerializeField, Min(0f)] private float _raycastOffset = 0.5f;
        [BoxGroup("Vision Circle Mesh Settings")] [Space(5)] [SerializeField] private bool _isShowDebug = true; 
        
        private Vector3[] _precomputedDirs;
        private float _precomputedAngle;
        private int _precomputedPrecision;

        public override string MeshName => "VisionCircleMesh";

        private bool IsFullCircle => _visionAngle >= 360f;

        protected override void GenerateMesh()
        {
            if (_precomputedDirs == null ||
                !Mathf.Approximately(_precomputedAngle, _visionAngle) ||
                _precomputedPrecision != _precision)
                RecalculateDirections();

            _vertices.Clear();
            _triangles.Clear();
            _normals.Clear();
            _uv.Clear();

            _vertices.Add(Vector3.zero);
            _normals.Add(Vector3.up);
            _uv.Add(new Vector2(0.5f, 0.5f));

            Vector3 origin = transform.position;
            Quaternion rotation = transform.rotation;
            Quaternion inverse = Quaternion.Inverse(rotation);

            for (int i = 0; i < _precomputedDirs.Length; i++)
            {
                Vector3 localDir = _precomputedDirs[i].normalized;
                Vector3 worldDir = rotation * localDir;
                float distance = _visionRange;

                if (Physics.Raycast(origin, worldDir, out RaycastHit hit, _visionRange, _obstacleMask))
                {
                    distance = Mathf.Max(0f, hit.distance - _raycastOffset);
                }

                Vector3 worldPoint = origin + worldDir * distance;
                Vector3 localPoint = inverse * (worldPoint - origin);

                _vertices.Add(localPoint);
                _normals.Add(Vector3.up);

                Vector2 uv = new Vector2(localPoint.x / (_visionRange * 2f) + 0.5f,
                    localPoint.z / (_visionRange * 2f) + 0.5f);
                _uv.Add(uv);
            }
            
            for (int i = 1; i < _vertices.Count - 1; i++)
            {
                _triangles.Add(0);
                _triangles.Add(i + 1);
                _triangles.Add(i);
            }
            
            if (IsFullCircle)
            {
                _triangles.Add(0);
                _triangles.Add(1);
                _triangles.Add(_vertices.Count - 1);
            }

            Mesh mesh = _meshFilter.sharedMesh;
            if (mesh == null || mesh.name != MeshName)
            {
                mesh = new Mesh { name = MeshName };
                mesh.MarkDynamic();
                _meshFilter.sharedMesh = mesh;
            }
            
            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetTriangles(_triangles, 0);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uv);
        }
        
        protected override bool ParamsChanged() => 
            !Mathf.Approximately(_lastAngle, _visionAngle) ||
            !Mathf.Approximately(_lastRange, _visionRange) ||
            _lastPrecision != _precision ||
            base.ParamsChanged();

        protected override void CacheParams()
        {
            _lastAngle = _visionAngle;
            _lastRange = _visionRange;
            _lastPrecision = _precision;
            base.CacheParams();
        }
        
        private void RecalculateDirections()
        {
            float angle = Mathf.Min(_visionAngle, 360f);
            int steps = Mathf.Max(1, _precision);
            float step = angle / steps;
            // A full circle's last direction repeats the first one; the closing triangle joins them instead.
            int count = IsFullCircle ? steps : steps + 1;

            List<Vector3> dirs = new(count);
            for (int i = 0; i < count; i++)
            {
                float radians = (-angle / 2f + i * step + 90f) * Mathf.Deg2Rad;
                dirs.Add(new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians)));
            }

            _precomputedDirs = dirs.ToArray();
            _precomputedAngle = _visionAngle;
            _precomputedPrecision = _precision;
        }
        
#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if(!_isShowDebug)
                return;
            
            if (!enabled || HasInitMesh()) 
                return;
            
            Vector3 origin = transform.position;
            Quaternion rotation = transform.rotation;

            int minmax = Mathf.RoundToInt(_visionAngle / 2f);
            float step = Mathf.Clamp(_visionAngle / _precision, 0.01f, minmax);

            for (float i = -minmax; i <= minmax; i += step)
            {
                float angleRad = (i + 90f) * Mathf.Deg2Rad;
                float cos = Mathf.Cos(angleRad);
                float sin = Mathf.Sin(angleRad);

                Vector3 dirLocal = new Vector3(cos, 0f, sin);
                Vector3 dirWorld = rotation * dirLocal;
                
                if (Physics.Raycast(origin, dirWorld, out RaycastHit hit, _visionRange, _obstacleMask.value))
                {
                    float adjustedDistance = Mathf.Max(0f, hit.distance - _raycastOffset);
                    Gizmos.color = Color.red;
                    Gizmos.DrawLine(origin, origin + dirWorld * adjustedDistance);
                }
                else
                {
                    Gizmos.color = Color.green;
                    Gizmos.DrawLine(origin, origin + dirWorld * _visionRange);
                }
            }
        }
#endif
    }
}
