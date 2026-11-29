using Code.VisionCone.Shapes;
using UnityEngine;
using Sirenix.OdinInspector;

namespace Code.VisionCone.Detectors
{
    public class TargetOffsetTriangleDetector : ShapeTargetDetector
    {
        [BoxGroup("Offset Triangle Detector Settings")] [SerializeField] private float _width = 4f;
        [BoxGroup("Offset Triangle Detector Settings")] [SerializeField] private float _height = 4f;
        [BoxGroup("Offset Triangle Detector Settings")] [SerializeField] private int _segments = 64;
        [BoxGroup("Offset Triangle Detector Settings")] [SerializeField] private Vector3 _centerOffset = new(0f, 0f, -2f);
        [BoxGroup("Offset Triangle Detector Settings")] [SerializeField] private float _raycastOffset = 0.5f;

        protected override Vector3 RayOrigin => _body.position + _body.rotation * _centerOffset;

        private Vector2 Apex => new(_centerOffset.x, _centerOffset.z);

        protected override float ReachRadius =>
            Mathf.Max(Apex.magnitude, new Vector2(_width * 0.5f, _height).magnitude);

        // The fan from the centre offset to the far edge at z = height is a triangle.
        protected override bool ContainsLocal(Vector2 localPoint) =>
            VisionShapeMath.InTriangle(
                localPoint,
                Apex,
                new Vector2(-_width * 0.5f, _height),
                new Vector2(_width * 0.5f, _height));

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!_isShowDebug || !_body)
                return;

            Vector3 origin = _body.position + _body.rotation * _centerOffset;

            for (int i = 0; i <= _segments; i++)
            {
                float t = i / (float)_segments;
                float localX = Mathf.Lerp(-_width / 2f, _width / 2f, t);
                Vector3 localPoint = new Vector3(localX, 0f, _height);
                Vector3 pointWorld = _body.TransformPoint(localPoint);

                Vector3 dir = (pointWorld - origin).normalized;
                float distance = Vector3.Distance(origin, pointWorld);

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
                    Gizmos.DrawLine(origin, pointWorld);
                }
            }
        }
#endif

    }
}
