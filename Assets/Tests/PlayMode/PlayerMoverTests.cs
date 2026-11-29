using System;
using System.Collections;
using System.Threading;
using Code.Players;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    public class PlayerMoverTests
    {
        private static readonly Vector3[] Path = { Vector3.zero, new(0f, 0f, 2f), new(2f, 0f, 2f) };

        private PlayerMover _mover;

        [SetUp]
        public void CreateMover() => _mover = new GameObject("PlayerMover").AddComponent<PlayerMover>();

        [TearDown]
        public void DestroyMover() => Object.Destroy(_mover.gameObject);

        [UnityTest]
        public IEnumerator MoveAlongPath_EndsAtTheLastPoint() => UniTask.ToCoroutine(async () =>
        {
            await _mover.MoveAlongPath(20f, Path, CancellationToken.None);

            Assert.That(Vector3.Distance(Path[^1], _mover.transform.position), Is.LessThan(1e-3f));
        });

        [UnityTest]
        public IEnumerator MoveAlongPath_FacesTheMovementDirection() => UniTask.ToCoroutine(async () =>
        {
            await _mover.MoveAlongPath(2f, new[] { Vector3.zero, new Vector3(4f, 0f, 0f) }, CancellationToken.None);

            Assert.That(Vector3.Angle(Vector3.right, _mover.transform.forward), Is.LessThan(5f));
        });

        [UnityTest]
        public IEnumerator MoveAlongPath_NonPositiveSpeed_Throws() => UniTask.ToCoroutine(async () =>
        {
            bool threw = false;
            try
            {
                await _mover.MoveAlongPath(0f, Path, CancellationToken.None);
            }
            catch (ArgumentOutOfRangeException)
            {
                threw = true;
            }

            Assert.IsTrue(threw, "Zero speed must throw instead of hanging.");
        });

        [UnityTest]
        public IEnumerator MoveAlongPath_Cancelled_StopsMoving() => UniTask.ToCoroutine(async () =>
        {
            CancellationTokenSource cancellation = new();
            UniTask move = _mover.MoveAlongPath(1f, Path, cancellation.Token);
            await UniTask.Delay(200);
            cancellation.Cancel();

            bool cancelled = false;
            try
            {
                await move;
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }

            Vector3 stoppedAt = _mover.transform.position;
            await UniTask.Delay(200);

            Assert.IsTrue(cancelled, "Cancellation should surface as OperationCanceledException.");
            Assert.AreEqual(stoppedAt, _mover.transform.position, "The mover kept moving after cancellation.");
            Assert.Greater(Vector3.Distance(Path[^1], stoppedAt), 0.5f, "The mover finished before it was cancelled.");
        });
    }
}
