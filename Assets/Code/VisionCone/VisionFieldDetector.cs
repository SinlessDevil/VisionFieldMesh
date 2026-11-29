using System;
using Sirenix.OdinInspector;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Code.VisionCone
{
    /// <summary>
    /// Detects enemies inside a <see cref="VisionField"/> analytically: one overlap query over the shape's reach,
    /// the shape's formula for each candidate, and line-of-sight rays (centre and both sides) only for candidates
    /// inside it. Raises <see cref="OnTargetDetected"/> / <see cref="OnTargetLost"/> when the nearest visible enemy changes.
    /// </summary>
    [RequireComponent(typeof(VisionField))]
    public class VisionFieldDetector : MonoBehaviour
    {
        private const int MaxCandidates = 64;
        private const float SideSampleFactor = 0.8f;

        [BoxGroup("Detection")] [SerializeField] private LayerMask _targetMask;
        [BoxGroup("Detection")] [SerializeField] private LayerMask _obstacleMask;
        [BoxGroup("Detection")] [Tooltip("Seconds between detection checks; 0 checks every frame.")]
        [BoxGroup("Detection")] [SerializeField, Min(0f)] private float _detectionInterval = 0.1f;

        [BoxGroup("Height Window")] [Tooltip("Only detect targets whose root is within this height range of the field.")]
        [BoxGroup("Height Window")] [SerializeField] private bool _useHeightWindow;
        [BoxGroup("Height Window")] [SerializeField, Min(0f)] private float _heightBelow = 1f;
        [BoxGroup("Height Window")] [SerializeField, Min(0f)] private float _heightAbove = 1f;

        [BoxGroup("Debug")] [SerializeField] private bool _isShowDebug = true;

        private readonly Collider[] _candidates = new Collider[MaxCandidates];

        private VisionField _field;
        private Enemy _lastTarget;
        private float _nextCheckTimer;

        public Action<Enemy> OnTargetDetected;
        public Action<Enemy> OnTargetLost;

        public Enemy CurrentTarget => _lastTarget;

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

            Enemy target = FindVisibleTarget();
            if (target == _lastTarget)
                return;

            if (_lastTarget != null)
                OnTargetLost?.Invoke(_lastTarget);

            if (target != null)
                OnTargetDetected?.Invoke(target);

            _lastTarget = target;
        }

        private Enemy FindVisibleTarget()
        {
            Vector3 origin = Field.FanCenterWorld;
            int count = Physics.OverlapSphereNonAlloc(transform.position, Field.WorldReach, _candidates, _targetMask);

            Enemy closestEnemy = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider candidate = _candidates[i];
                if (!candidate.TryGetComponent(out Enemy enemy) || !IsInHeightWindow(enemy))
                    continue;

                float distance = FlatDistance(origin, candidate.bounds.center);
                if (distance >= closestDistance || !IsVisible(origin, candidate, enemy))
                    continue;

                closestEnemy = enemy;
                closestDistance = distance;
            }

            return closestEnemy;
        }

        private bool IsInHeightWindow(Enemy enemy)
        {
            if (!_useHeightWindow)
                return true;

            float height = enemy.transform.position.y - transform.position.y;
            return height <= _heightAbove && height >= -_heightBelow;
        }

        private bool IsVisible(Vector3 origin, Collider candidate, Enemy enemy)
        {
            Bounds bounds = candidate.bounds;
            Vector3 center = new(bounds.center.x, origin.y, bounds.center.z);
            Vector3 toCenter = center - origin;
            Vector3 side = toCenter.sqrMagnitude > Mathf.Epsilon
                ? Vector3.Cross(Vector3.up, toCenter.normalized) * (Mathf.Min(bounds.extents.x, bounds.extents.z) * SideSampleFactor)
                : Vector3.zero;

            return IsSampleVisible(origin, center, enemy) ||
                   IsSampleVisible(origin, center + side, enemy) ||
                   IsSampleVisible(origin, center - side, enemy);
        }

        private bool IsSampleVisible(Vector3 origin, Vector3 sample, Enemy enemy)
        {
            if (!Field.Shape.Contains(Field.ToLocal(sample)))
                return false;

            Vector3 toSample = sample - origin;
            float distance = toSample.magnitude;
            if (distance <= Mathf.Epsilon)
                return true;

            return !Physics.Raycast(origin, toSample / distance, out RaycastHit hit, distance, _obstacleMask) ||
                   hit.transform == enemy.transform ||
                   hit.transform.IsChildOf(enemy.transform);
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
