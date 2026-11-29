using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Code;
using Code.Infrastructure;
using Code.Levels;
using Code.Players;
using Code.UI.Hud;
using Code.UI.Levels;
using Code.VisionCone;
using Code.VisionCone.Detectors;
using Code.VisionCone.Factory;
using Code.VisionCone.Visions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Zenject;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    public class DemoPlayModeTests
    {
        private const float LoadTimeout = 20f;
        private const float DemoSpeed = 6f;
        private const float DemoTimeScale = 4f;

        private static IEnumerable<VisionType> AllVisionTypes => (VisionType[])Enum.GetValues(typeof(VisionType));

        [UnitySetUp]
        public IEnumerator LoadGameScene()
        {
            // Async work left over from the previous test's scene can still log errors while it unloads.
            // That is covered by ReloadingGame_WhileWeaponIsAiming_LogsNoErrors; keep it out of unrelated tests.
            LogAssert.ignoreFailingMessages = true;
            yield return LoadGame();
            yield return new WaitForSecondsRealtime(1f);
            LogAssert.ignoreFailingMessages = false;
        }

        [TearDown]
        public void RestoreTimeScale() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator ReloadingGame_WhileWeaponIsAiming_LogsNoErrors()
        {
            WeaponAIStartFiring();

            yield return LoadGame();
            yield return new WaitForSecondsRealtime(1.5f);

            // Any MissingReferenceException from WeaponAI's async loops touching destroyed objects fails this test.
        }

        private static void WeaponAIStartFiring()
        {
            Code.Weapon.WeaponAI weapon = Object.FindAnyObjectByType<Code.Weapon.WeaponAI>();
            Enemy enemy = Object.FindAnyObjectByType<Enemy>();
            weapon.StartFiring(enemy);
        }

        private static IEnumerator LoadGame()
        {
            // The first load boots through Boot; ProjectContext then lives on, so later loads go to Game directly.
            SceneManager.LoadScene(ProjectContext.HasInstance ? "Game" : "Boot");
            yield return null;

            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (!IsGameReady())
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "Game scene did not finish loading.");
                yield return null;
            }
        }

        [Test]
        public void Game_SpawnsPlayerEnemiesHudAndCamera()
        {
            GameInstaller installer = Object.FindAnyObjectByType<GameInstaller>();
            List<Transform> spawnPoints = GetField<List<Transform>>(installer, "_enemSpawnPoints");

            Assert.AreEqual(1, Object.FindObjectsByType<Player>().Length, "Players");
            Assert.AreEqual(spawnPoints.Count, Object.FindObjectsByType<Enemy>().Length, "Enemies");
            Assert.IsNotNull(Object.FindAnyObjectByType<GameHud>(), "GameHud");
            Assert.IsNotNull(Camera.main, "Main camera");
        }

        [Test]
        public void Hud_DropdownListsEveryVisionType()
        {
            TMP_Dropdown dropdown = GetField<TMP_Dropdown>(Object.FindAnyObjectByType<LevelView>(), "_levelDropdown");

            CollectionAssert.AreEqual(Enum.GetNames(typeof(VisionType)), dropdown.options.Select(o => o.text));
        }

        [UnityTest]
        public IEnumerator PlayLevel_AttachesOneWorkingVisionToThePlayer([ValueSource(nameof(AllVisionTypes))] VisionType visionType)
        {
            Player player = Object.FindAnyObjectByType<Player>();

            StartLevelFromHud(visionType, 1f);
            yield return null;
            yield return null;

            BaseVisionMesh[] visions = player.ParentVisionMesh.GetComponentsInChildren<BaseVisionMesh>();
            Assert.AreEqual(1, visions.Length, "Exactly one vision should be attached.");
            Assert.AreEqual(visionType.ToString(), visions[0].name.Replace("(Clone)", string.Empty), "Prefab name");

            BaseTargetDetector detector = visions[0].GetComponent<BaseTargetDetector>();
            VisionAI visionAI = GetField<VisionAI>(player, "_visionAI");
            Assert.AreEqual(detector, GetField<BaseTargetDetector>(visionAI, "_detector"), "VisionAI listens to the new detector.");

            Mesh mesh = visions[0].GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(mesh.vertexCount, 3, "Mesh was generated");
            Vector3[] vertices = mesh.vertices;
            float reach = vertices.Skip(1).Max(v => Vector3.Distance(v, vertices[0]));
            Assert.Greater(reach, 2f, "The field is clipped right at the player (self-occlusion or a wall at the start).");
        }

        [UnityTest]
        public IEnumerator PlayLevel_Again_ReplacesVisionAndRevivesEnemies()
        {
            Player player = Object.FindAnyObjectByType<Player>();
            Enemy enemy = Object.FindAnyObjectByType<Enemy>();

            StartLevelFromHud(VisionType.VisionCircle, 1f);
            yield return null;
            enemy.SetDead();

            StartLevelFromHud(VisionType.VisionSquare, 1f);
            yield return null;
            yield return null;

            BaseVisionMesh[] visions = player.ParentVisionMesh.GetComponentsInChildren<BaseVisionMesh>();
            Assert.AreEqual(1, visions.Length, "The previous vision should be destroyed.");
            Assert.IsInstanceOf<VisionSquareMesh>(visions[0]);
            Assert.IsTrue(enemy.GetComponent<Collider>().enabled, "Restarting the level should revive enemies.");
        }

        [UnityTest]
        public IEnumerator Demo_FullPath_KillsEnemies([ValueSource(nameof(AllVisionTypes))] VisionType visionType)
        {
            Player player = Object.FindAnyObjectByType<Player>();
            LevelPathMover path = Object.FindAnyObjectByType<LevelPathMover>();
            Vector3[] points = path.GetWorldPoints();
            float length = 0f;
            for (int i = 1; i < points.Length; i++)
                length += Vector3.Distance(points[i - 1], points[i]);

            Time.timeScale = DemoTimeScale;
            StartLevelFromHud(visionType, DemoSpeed);

            Vector3 end = points[0];
            float deadline = Time.realtimeSinceStartup + length / DemoSpeed / DemoTimeScale * 1.5f + 10f;
            while (Vector3.Distance(player.transform.position, end) > 0.1f)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "The player did not reach the end of the path in time.");
                yield return null;
            }

            yield return new WaitForSeconds(1f);

            Enemy[] enemies = Object.FindObjectsByType<Enemy>();
            int killed = enemies.Count(e => !e.GetComponent<Collider>().enabled);
            Debug.Log($"[Demo] {visionType}: killed {killed}/{enemies.Length} enemies over a {length:F0} m path.");

            Assert.Greater(killed, 0, $"{visionType} did not kill a single enemy along the whole demo path.");
        }

        private static bool IsGameReady() =>
            SceneManager.GetActiveScene().name == "Game" &&
            Object.FindAnyObjectByType<Player>() != null &&
            Object.FindAnyObjectByType<LevelView>() != null;

        private static void StartLevelFromHud(VisionType visionType, float speed)
        {
            LevelView view = Object.FindAnyObjectByType<LevelView>();
            GetField<TMP_Dropdown>(view, "_levelDropdown").value = (int)visionType;
            GetField<TMP_InputField>(view, "_moveSpeedInput").text = speed.ToString(System.Globalization.CultureInfo.InvariantCulture);
            GetField<Button>(view, "_startLevelButton").onClick.Invoke();
        }

        private static T GetField<T>(object target, string name)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (field != null)
                    return (T)field.GetValue(target);
            }

            throw new MissingFieldException(target.GetType().Name, name);
        }
    }
}
