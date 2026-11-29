using Code.Weapon;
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

        private void HandleTargetDetected(Enemy enemy)
        {
            Debug.Log($"Enemy detected {enemy.name}");
            
            _weaponAI.StartFiring(enemy);
        }

        private void HandleTargetLost(Enemy enemy)
        {
            Debug.Log($"Enemy missing {enemy.name}");
            
            _weaponAI.StopFiring(enemy);
        }
    }   
}