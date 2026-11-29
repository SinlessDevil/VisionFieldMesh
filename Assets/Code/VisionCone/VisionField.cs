using System.Collections.Generic;
using Code.VisionCone.Shapes;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Code.VisionCone
{
    /// <summary>
    /// Owns the vision field's shape. <see cref="VisionFieldMesh"/> draws it and <see cref="VisionFieldDetector"/>
    /// detects targets inside it; both read the same <see cref="Shape"/>, so they can't drift apart.
    /// </summary>
    [DisallowMultipleComponent]
    public class VisionField : MonoBehaviour
    {
        [BoxGroup("Shape")] [HideLabel] [SerializeReference] private VisionShape _shape = new CircleShape();

        private readonly List<Vector2> _gizmoOutline = new();

        public VisionShape Shape
        {
            get => _shape;
            set => _shape = value;
        }

        public VisionFieldMesh Mesh => GetComponent<VisionFieldMesh>();

        public VisionFieldDetector Detector => GetComponent<VisionFieldDetector>();

        /// <summary>The fan centre in world space, where the mesh fan and line-of-sight rays start.</summary>
        public Vector3 FanCenterWorld => ToWorld(_shape.FanCenter);

        public Vector3 ToWorld(Vector2 localPoint) => transform.TransformPoint(new Vector3(localPoint.x, 0f, localPoint.y));

        public Vector2 ToLocal(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            return new Vector2(local.x, local.z);
        }

        /// <summary>The shape's reach in world units.</summary>
        public float WorldReach => _shape.ReachRadius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (_shape == null)
                return;

            _shape.GetOutline(_gizmoOutline);
            Gizmos.color = Color.yellow;
            for (int i = 0; i < _gizmoOutline.Count - 1; i++)
                Gizmos.DrawLine(ToWorld(_gizmoOutline[i]), ToWorld(_gizmoOutline[i + 1]));

            Vector3 center = FanCenterWorld;
            Vector3 last = ToWorld(_gizmoOutline[^1]);
            if (_shape.IsClosedLoop)
            {
                Gizmos.DrawLine(last, ToWorld(_gizmoOutline[0]));
            }
            else
            {
                Gizmos.DrawLine(center, ToWorld(_gizmoOutline[0]));
                Gizmos.DrawLine(center, last);
            }

            Gizmos.DrawSphere(center, 0.1f);
        }
#endif
    }
}
