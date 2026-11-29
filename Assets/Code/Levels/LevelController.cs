using System;
using System.Threading;
using Code.Enemies.Provider;
using UnityEngine;
using Code.Players;
using Code.Players.Provider;
using Code.VisionCone.Detectors;
using Code.VisionCone.Factory;
using Code.VisionCone.Visions;
using Cysharp.Threading.Tasks;
using Object = UnityEngine.Object;

namespace Code.Levels
{
    public class LevelController : ILevelController
    {
        private readonly IPlayerProvider _playerProvider;
        private readonly IEnemyProvider _enemiesProvider;
        private readonly IVisionConeFactory _visionConeFactory;

        private LevelPathMover _levelPathMover;
        private BaseVisionMesh _currentVisionMesh;
        private CancellationTokenSource _moveCancellation;

        public LevelController(
            IPlayerProvider playerProvider,
            IEnemyProvider enemiesProvider,
            IVisionConeFactory visionConeFactory)
        {
            _playerProvider = playerProvider;
            _enemiesProvider = enemiesProvider;
            _visionConeFactory = visionConeFactory;
        }

        private Player Player => _playerProvider.Player;

        public void SetLevelPathMover(LevelPathMover levelPathMover)
        {
            _levelPathMover = levelPathMover;
        }

        public void PlayLevel(VisionType visionType, float moveSpeed)
        {
            StopLevel();
            ReviveEnemies();
            SetVisionConeToPlayer(visionType);

            _moveCancellation = new CancellationTokenSource();
            MovePlayerAlongPath(moveSpeed, _moveCancellation.Token).Forget();
        }

        public void Dispose()
        {
            CancelMovement();

            _currentVisionMesh = null;
            _levelPathMover = null;
        }

        private void StopLevel()
        {
            CancelMovement();

            if (_currentVisionMesh == null)
                return;

            Player.ClearTargetDetector();
            Object.Destroy(_currentVisionMesh.gameObject);
            _currentVisionMesh = null;
        }

        private void CancelMovement()
        {
            _moveCancellation?.Cancel();
            _moveCancellation?.Dispose();
            _moveCancellation = null;
        }

        private void ReviveEnemies()
        {
            foreach (Enemy enemy in _enemiesProvider.Enemies)
                enemy.SetRevive();
        }

        private void SetVisionConeToPlayer(VisionType visionType)
        {
            GameObject playerPosition = Player.ParentVisionMesh;
            _currentVisionMesh = _visionConeFactory.CreateVisionMesh(playerPosition, visionType);
            BaseTargetDetector baseTargetDetector = _currentVisionMesh.GetComponent<BaseTargetDetector>();
            Player.SetBaseTargetDetector(baseTargetDetector);
        }

        private async UniTaskVoid MovePlayerAlongPath(float moveSpeed, CancellationToken token)
        {
            try
            {
                await Player.PlayerMover.MoveAlongPath(moveSpeed, GetPath(), token);
                Debug.Log("Player Completed Path");
            }
            catch (OperationCanceledException)
            {
                Debug.Log("Player path cancelled.");
            }
        }

        private Vector3[] GetPath()
        {
            Vector3[] path = _levelPathMover.GetWorldPoints();
            Array.Reverse(path);
            return path;
        }
    }
}
