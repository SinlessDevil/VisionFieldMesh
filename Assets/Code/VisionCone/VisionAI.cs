using Code.Weapon;
using SinlessDevil.Vision;
using UnityEngine;

namespace Code.VisionCone
{
    public class VisionAI : MonoBehaviour
    {
        [SerializeField] private WeaponAI _weaponAI;
        
        private VisionFieldDetector _detector;

        public void Initialize(VisionFieldDetector detector)
        {
            Dispose();

            _detector = detector;

            _detector.OnTargetDetected += HandleTargetDetected;
            _detector.OnTargetLost += HandleTargetLost;
        }

        public void ReleaseDetector()
        {
            Dispose();
            _weaponAI.StopFiring();
        }

        public void Dispose()
        {
            if (_detector == null)
                return;

            _detector.OnTargetDetected -= HandleTargetDetected;
            _detector.OnTargetLost -= HandleTargetLost;
            
            _detector = null;
        }

        // The demo's targets are all enemies; other VisionTargets are ignored.
        private void HandleTargetDetected(VisionTarget target)
        {
            if (target is not Enemy enemy)
                return;

            Debug.Log($"Enemy detected {enemy.name}");
            _weaponAI.StartFiring(enemy);
        }

        private void HandleTargetLost(VisionTarget target)
        {
            if (target is not Enemy enemy)
                return;

            Debug.Log($"Enemy missing {enemy.name}");
            _weaponAI.StopFiring(enemy);
        }
    }   
}