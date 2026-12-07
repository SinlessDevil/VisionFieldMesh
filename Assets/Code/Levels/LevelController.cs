using System;
using System.Threading;
using Code.Enemies.Provider;
using UnityEngine;
using Code.Players;
using Code.Players.Provider;
using Code.VisionCone;
using SinlessDevil.Vision;
using Code.VisionCone.Factory;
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
        private VisionField _currentVisionField;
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

            _currentVisionField = null;
            _levelPathMover = null;
        }

        private void StopLevel()
        {
            CancelMovement();

            if (_currentVisionField == null)
                return;

            Player.ClearTargetDetector();
            Object.Destroy(_currentVisionField.gameObject);
            _currentVisionField = null;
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
            _currentVisionField = _visionConeFactory.CreateVisionField(playerPosition, visionType);
            Player.SetTargetDetector(_currentVisionField.Detector);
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
