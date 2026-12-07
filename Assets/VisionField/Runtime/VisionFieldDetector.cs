using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SinlessDevil.Vision
{
    /// <summary>
    /// Detects enemies inside a <see cref="VisionField"/> analytically: one overlap query over the shape's reach,
    /// the shape's formula for each candidate, and line-of-sight rays (centre and both sides) only for candidates
    /// inside it. Raises <see cref="OnTargetDetected"/> / <see cref="OnTargetLost"/> when the nearest visible <see cref="VisionTarget"/> changes.
    /// </summary>
    [RequireComponent(typeof(VisionField))]
    public class VisionFieldDetector : MonoBehaviour
    {
        private const int MaxCandidates = 64;
        private const float SideSampleFactor = 0.8f;

        [Header("Detection")]
        [SerializeField] private LayerMask _targetMask;
        [SerializeField] private LayerMask _obstacleMask;
        [Tooltip("Seconds between detection checks; 0 checks every frame.")]
        [SerializeField, Min(0f)] private float _detectionInterval = 0.1f;

        [Header("Height Window")]
        [Tooltip("Only detect targets whose root is within this height range of the field.")]
        [SerializeField] private bool _useHeightWindow;
        [SerializeField, Min(0f)] private float _heightBelow = 1f;
        [SerializeField, Min(0f)] private float _heightAbove = 1f;

        [Header("Debug")]
        [SerializeField] private bool _isShowDebug = true;

        private readonly Collider[] _candidates = new Collider[MaxCandidates];

        private VisionField _field;
        private VisionTarget _lastTarget;
        private float _nextCheckTimer;

        public Action<VisionTarget> OnTargetDetected;
        public Action<VisionTarget> OnTargetLost;

        public VisionTarget CurrentTarget => _lastTarget;

        private VisionField Field => _field ??= GetComponent<VisionField>();

        private void Awake()
        {
            // Spread detectors over the interval so many observers don't all check on the same frame.
            _nextCheckTimer = Random.Range(0f, _detectionInterval);
        }

        private void Update()
        {
            if (_detectionInterval > 0f)
            {
                _nextCheckTimer -= Time.deltaTime;
                if (_nextCheckTimer > 0f)
                    return;

                _nextCheckTimer += _detectionInterval;
            }

            VisionTarget target = FindVisibleTarget();
            if (target == _lastTarget)
                return;

            if (_lastTarget != null)
                OnTargetLost?.Invoke(_lastTarget);

            if (target != null)
                OnTargetDetected?.Invoke(target);

            _lastTarget = target;
        }

        private VisionTarget FindVisibleTarget()
        {
            Vector3 origin = Field.FanCenterWorld;
            int count = Physics.OverlapSphereNonAlloc(transform.position, Field.WorldReach, _candidates, _targetMask);

            VisionTarget closestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider candidate = _candidates[i];
                VisionTarget target = candidate.GetComponentInParent<VisionTarget>();
                if (target == null || !IsInHeightWindow(target))
                    continue;

                float distance = FlatDistance(origin, candidate.bounds.center);
                if (distance >= closestDistance || !IsVisible(origin, candidate, target))
                    continue;

                closestTarget = target;
                closestDistance = distance;
            }

            return closestTarget;
        }

        private bool IsInHeightWindow(VisionTarget target)
        {
            if (!_useHeightWindow)
                return true;

            float height = target.transform.position.y - transform.position.y;
            return height <= _heightAbove && height >= -_heightBelow;
        }

        private bool IsVisible(Vector3 origin, Collider candidate, VisionTarget target)
        {
            Bounds bounds = candidate.bounds;
            Vector3 center = new(bounds.center.x, origin.y, bounds.center.z);
            Vector3 toCenter = center - origin;
            Vector3 side = toCenter.sqrMagnitude > Mathf.Epsilon
                ? Vector3.Cross(Vector3.up, toCenter.normalized) * (Mathf.Min(bounds.extents.x, bounds.extents.z) * SideSampleFactor)
                : Vector3.zero;

            return IsSampleVisible(origin, center, target) ||
                   IsSampleVisible(origin, center + side, target) ||
                   IsSampleVisible(origin, center - side, target);
        }

        private bool IsSampleVisible(Vector3 origin, Vector3 sample, VisionTarget target)
        {
            if (!Field.Shape.Contains(Field.ToLocal(sample)))
                return false;

            Vector3 toSample = sample - origin;
            float distance = toSample.magnitude;
            if (distance <= Mathf.Epsilon)
                return true;

            return !Physics.Raycast(origin, toSample / distance, out RaycastHit hit, distance, _obstacleMask) ||
                   hit.transform == target.transform ||
                   hit.transform.IsChildOf(target.transform);
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!_isShowDebug || _lastTarget == null)
                return;

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(Field.FanCenterWorld, _lastTarget.transform.position);
            Gizmos.DrawWireSphere(_lastTarget.transform.position, 0.3f);
        }
#endif
    }
}
