using UnityEngine;

namespace Code.VisionCone.Detectors
{
    /// <summary>
    /// Detects targets analytically: candidates come from one overlap query, each is tested against the
    /// shape's formula in the body's local XZ plane, and only candidates inside the shape get line-of-sight
    /// raycasts (centre and both sides of the target). The nearest visible enemy wins.
    /// </summary>
    public abstract class ShapeTargetDetector : BaseTargetDetector
    {
        private const int MaxCandidates = 64;
        private const float SideSampleFactor = 0.8f;

        private readonly Collider[] _candidates = new Collider[MaxCandidates];

        /// <summary>Where line-of-sight rays start (the shape's fan centre), in world space.</summary>
        protected virtual Vector3 RayOrigin => _body.position;

        /// <summary>Distance from the body to the farthest point of the shape, in local units.</summary>
        protected abstract float ReachRadius { get; }

        /// <summary>Whether a point in the body's local XZ plane (x = right, y = forward) lies inside the shape.</summary>
        protected abstract bool ContainsLocal(Vector2 localPoint);

        /// <summary>Extra per-target filters, such as a height window.</summary>
        protected virtual bool PassesFilters(Enemy enemy) => true;

        protected override Enemy FindVisibleTarget()
        {
            Vector3 origin = RayOrigin;
            float scale = Mathf.Max(_body.lossyScale.x, _body.lossyScale.z);
            int count = Physics.OverlapSphereNonAlloc(_body.position, ReachRadius * scale, _candidates, _targetMask);

            Enemy closestEnemy = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider candidate = _candidates[i];
                if (!candidate.TryGetComponent(out Enemy enemy) || !PassesFilters(enemy))
                    continue;

                Vector3 center = candidate.bounds.center;
                float distance = FlatDistance(origin, center);
                if (distance >= closestDistance || !IsVisible(origin, candidate, enemy))
                    continue;

                closestEnemy = enemy;
                closestDistance = distance;
            }

            return closestEnemy;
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
            Vector3 local = _body.InverseTransformPoint(sample);
            if (!ContainsLocal(new Vector2(local.x, local.z)))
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
    }
}
