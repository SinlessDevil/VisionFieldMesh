using System;
using Code.VisionCone;
using SinlessDevil.Vision;
using UnityEngine;

namespace Code.Players
{
    public class Player : MonoBehaviour
    {
        [SerializeField] private GameObject _parentVisionMesh;
        [SerializeField] private PlayerMover _playerMover;
        [SerializeField] private VisionAI _visionAI;

        private void OnValidate()
        {
            if(_playerMover == null)
                _playerMover = GetComponent<PlayerMover>();
            
            if(_visionAI == null)
                _visionAI = GetComponent<VisionAI>();
        }

        public GameObject ParentVisionMesh => _parentVisionMesh;
        
        public PlayerMover PlayerMover => _playerMover;
        
        public void SetTargetDetector(VisionFieldDetector detector)
        {
            _visionAI.Initialize(detector);
        }

        public void ClearTargetDetector()
        {
            _visionAI.ReleaseDetector();
        }

        public void Dispose()
        {
            _visionAI.Dispose();
        }
    }    
}