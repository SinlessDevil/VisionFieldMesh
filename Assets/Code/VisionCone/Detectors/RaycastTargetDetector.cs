using UnityEngine;

namespace Code.VisionCone.Detectors
{
    /// <summary>
    /// Detects targets by casting a ray from <see cref="RayOrigin"/> to every point of the shape's outline,
    /// the same fan the matching vision mesh is built from. The nearest visible enemy wins.
    /// </summary>
    public abstract class RaycastTargetDetector : BaseTargetDetector
    {
        protected virtual Vector3 RayOrigin => _body.position;

        protected abstract int EdgePointCount { get; }

        protected abstract Vector3 GetEdgePointWorld(int index);

        protected override Enemy FindVisibleTarget()
        {
            Vector3 origin = RayOrigin;
            Enemy closestEnemy = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < EdgePointCount; i++)
            {
                if (TryFindEnemyAlongRay(origin, GetEdgePointWorld(i), out Enemy enemy, out float distance) &&
                    distance < closestDistance)
                {
                    closestEnemy = enemy;
                    closestDistance = distance;
                }
            }

            return closestEnemy;
        }

        private bool TryFindEnemyAlongRay(Vector3 origin, Vector3 edgePoint, out Enemy enemy, out float enemyDistance)
        {
            enemy = null;
            enemyDistance = 0f;

            Vector3 toEdge = edgePoint - origin;
            float edgeDistance = toEdge.magnitude;
            if (edgeDistance <= Mathf.Epsilon)
                return false;

            Vector3 direction = toEdge / edgeDistance;
            if (!Physics.Raycast(origin, direction, out RaycastHit hit, edgeDistance, _targetMask) ||
                !hit.collider.TryGetComponent(out enemy))
                return false;

            if (IsBlocked(origin, direction, hit.distance, enemy))
            {
                enemy = null;
                return false;
            }

            enemyDistance = hit.distance;
            return true;
        }

        private bool IsBlocked(Vector3 origin, Vector3 direction, float distance, Enemy enemy) =>
            Physics.Raycast(origin, direction, out RaycastHit blockHit, distance, _obstacleMask) &&
            blockHit.transform != enemy.transform &&
            !blockHit.transform.IsChildOf(enemy.transform);
    }
}
