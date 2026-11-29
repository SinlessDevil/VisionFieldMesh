using Code.VisionCone.Shapes;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Code.VisionCone.Detectors
{
    public class TargetArrowDetector : ShapeTargetDetector
    {
        [BoxGroup("Arrow Detector Settings")] [SerializeField] private float _width = 2f;
        [BoxGroup("Arrow Detector Settings")] [SerializeField] private float _height = 2f;
        [BoxGroup("Arrow Detector Settings")] [SerializeField, Range(-45, 45)] private float _tiltAngle = 0f;

        protected override float ReachRadius => Mathf.Max(_width, _height) * 0.5f;

        // The arrow is a triangle: base from -width/2 to +width/2 through the body, apex at height/2, rotated by the tilt.
        protected override bool ContainsLocal(Vector2 localPoint) =>
            VisionShapeMath.InTriangle(
                VisionShapeMath.RotateY(localPoint, -_tiltAngle),
                new Vector2(-_width * 0.5f, 0f),
                new Vector2(_width * 0.5f, 0f),
                new Vector2(0f, _height * 0.5f));

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!_isShowDebug || !_body)
                return;

            Vector3 origin = _body.position;
            Quaternion tilt = Quaternion.Euler(0, _tiltAngle, 0);

            Gizmos.color = Color.yellow;
            int segments = Mathf.Max(8, _precision);
            Vector3 prevPoint = origin;

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 pointLocal = GetPointOnRhombusEdge(t);
                Vector3 pointWorld = _body.TransformPoint(tilt * pointLocal);

                if (i > 0)
                    Gizmos.DrawLine(prevPoint, pointWorld);

                prevPoint = pointWorld;
            }

            for (int i = 0; i <= segments; i += 4)
            {
                float t = i / (float)segments;
                Vector3 pointLocal = GetPointOnRhombusEdge(t);
                Vector3 pointWorld = _body.TransformPoint(tilt * pointLocal);

                Vector3 direction = (pointWorld - origin).normalized;
                float distance = Vector3.Distance(origin, pointWorld);

                Color color = Color.green;

                if (Physics.Raycast(origin, direction, out RaycastHit hit, distance, _obstacleMask | _targetMask))
                {
                    if (hit.collider.TryGetComponent(out Enemy _))
                        color = Color.yellow;
                    else
                        color = Color.red;

                    Gizmos.color = color;
                    Gizmos.DrawLine(origin, hit.point);
                }
                else
                {
                    Gizmos.color = color;
                    Gizmos.DrawLine(origin, pointWorld);
                }
            }
        }
#endif

        private Vector3 GetPointOnRhombusEdge(float t)
        {
            float halfWidth = _width / 2f;
            float halfHeight = _height / 2f;
            float total = t * 4f;

            return total switch
            {
                < 1f => Vector3.Lerp(new Vector3(-halfWidth, 0, 0f), new Vector3(halfWidth, 0, 0f), total),
                < 2f => Vector3.Lerp(new Vector3(halfWidth, 0, 0f), new Vector3(0f, 0, halfHeight), total - 1f),
                < 3f => Vector3.Lerp(new Vector3(0f, 0, halfHeight), new Vector3(-halfWidth, 0, 0f), total - 2f),
                _    => Vector3.Lerp(new Vector3(-halfWidth, 0, 0f), new Vector3(-halfWidth, 0, 0f), total - 3f)
            };
        }
    }
}
