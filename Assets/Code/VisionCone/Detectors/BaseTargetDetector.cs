using System;
using Sirenix.OdinInspector;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Code.VisionCone.Detectors
{
    public abstract class BaseTargetDetector : MonoBehaviour
    {
        [BoxGroup("Base Target Detector Settings")] [SerializeField] protected LayerMask _targetMask;
        [BoxGroup("Base Target Detector Settings")] [SerializeField] protected LayerMask _obstacleMask;
        [BoxGroup("Base Target Detector Settings")] [SerializeField] protected Transform _body;
        [BoxGroup("Base Target Detector Settings")] [Tooltip("Seconds between detection checks; 0 checks every frame.")]
        [BoxGroup("Base Target Detector Settings")] [SerializeField, Min(0f)] protected float _detectionInterval = 0.1f;
        [BoxGroup("Base Target Detector Settings")] [Space(10)]
        [BoxGroup("Base Target Detector Settings")] [SerializeField] protected bool _isShowDebug = true;
        [BoxGroup("Base Target Detector Settings")] [SerializeField] protected int _precision = 64;

        private Enemy _lastTarget;
        private float _nextCheckTimer;

        public Action<Enemy> OnTargetDetected;
        public Action<Enemy> OnTargetLost;

        protected virtual void Awake()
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

            if (target != _lastTarget)
            {
                if (_lastTarget != null)
                    OnTargetLost?.Invoke(_lastTarget);

                if (target != null)
                    OnTargetDetected?.Invoke(target);

                _lastTarget = target;
            }
        }

        protected abstract Enemy FindVisibleTarget();
    }
}
