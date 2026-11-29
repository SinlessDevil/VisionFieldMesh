using System;
using System.Collections.Generic;
using Code.VisionCone.Shapes;
using UnityEngine;
using Sirenix.OdinInspector;

namespace Code.VisionCone.Detectors
{
    public class TargetHalfEllipseDetector : ShapeTargetDetector
    {
        [BoxGroup("Half Ellipse Detector Settings")] [SerializeField] private float _width = 4f;
        [BoxGroup("Half Ellipse Detector Settings")] [SerializeField] private float _height = 4f;
        [BoxGroup("Half Ellipse Detector Settings")] [SerializeField] private Vector3 _centerOffset = new(0f, 0f, -2f);
        [BoxGroup("Half Ellipse Detector Settings")] [SerializeField] private float _preLength = 1.5f;
        [BoxGroup("Half Ellipse Detector Settings")] [SerializeField] private float _length = 2f;
        [BoxGroup("Half Ellipse Detector Settings")] [SerializeField, Min(0f)] private float _raycastOffset = 0.5f;

        private readonly List<Vector2> _outline = new();
        private int _outlineHash;
        private float _reachRadius;

        private int Segments => Mathf.Max(8, _precision);

        protected override Vector3 RayOrigin => _body.position + _body.rotation * _centerOffset;

        protected override float ReachRadius
        {
            get
            {
                RebuildOutlineIfChanged();
                return _reachRadius;
            }
        }

        protected override bool ContainsLocal(Vector2 localPoint)
        {
            RebuildOutlineIfChanged();
            return VisionShapeMath.InPolygon(localPoint, _outline);
        }

        // The fan from the centre offset to the curved edge, cached as a polygon until a parameter changes.
        private void RebuildOutlineIfChanged()
        {
            int hash = HashCode.Combine(_width, _height, _preLength, _length, _centerOffset, Segments);
            if (hash == _outlineHash && _outline.Count > 0)
                return;

            _outlineHash = hash;
            _outline.Clear();

            Vector2 center = new(_centerOffset.x, _centerOffset.z);
            _outline.Add(center);
            _reachRadius = center.magnitude;

            for (int i = 0; i <= Segments; i++)
            {
                Vector2 edge = VisionShapeMath.HalfEllipseEdge(i / (float)Segments, _width, _height, _preLength, _length);
                _outline.Add(edge);
                _reachRadius = Mathf.Max(_reachRadius, edge.magnitude);
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!_isShowDebug || !_body)
                return;

            Vector3 origin = _body.position + _body.rotation * _centerOffset;
            int segments = Mathf.Max(8, _precision);
            Vector3 prevPoint = origin;

            Gizmos.color = Color.yellow;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 local = GetPointOnEllipseEdge(t);
                Vector3 world = _body.TransformPoint(local);

                if (i > 0)
                    Gizmos.DrawLine(prevPoint, world);

                prevPoint = world;
            }

            for (int i = 0; i <= segments; i += 4)
            {
                float t = i / (float)segments;
                Vector3 local = GetPointOnEllipseEdge(t);
                Vector3 world = _body.TransformPoint(local);

                Vector3 dir = (world - origin).normalized;
                float distance = Vector3.Distance(origin, world);

                Color color = Color.green;

                if (Physics.Raycast(origin, dir, out RaycastHit hit, distance, _obstacleMask | _targetMask))
                {
                    float adjustedDistance = Mathf.Max(0f, hit.distance - _raycastOffset);
                    Vector3 adjustedPoint = origin + dir * adjustedDistance;

                    if (hit.collider.TryGetComponent(out Enemy _))
                        color = Color.yellow;
                    else
                        color = Color.red;

                    Gizmos.color = color;
                    Gizmos.DrawLine(origin, adjustedPoint);
                    Gizmos.DrawSphere(adjustedPoint, 0.025f);
                }
                else
                {
                    Gizmos.color = color;
                    Gizmos.DrawLine(origin, world);
                }
            }
        }
#endif

        private Vector3 GetPointOnEllipseEdge(float t)
        {
            float x = Mathf.Lerp(-_width / 2f, _width / 2f, t);
            float centerOffset = Mathf.Abs(t - 0.5f) * _length;
            centerOffset = Mathf.Clamp01(centerOffset);
            float curve = Mathf.Sin((1f - centerOffset) * Mathf.PI * 0.5f);
            float z = _preLength + _height * curve;

            return new Vector3(x, 0f, z);
        }
    }
}
