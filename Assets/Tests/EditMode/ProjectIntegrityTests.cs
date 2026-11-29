using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Code;
using Code.Cameras.Provider;
using Code.Enemies.Factory;
using Code.Enemies.Provider;
using Code.Infrastructure;
using Code.Infrastructure.Factory;
using Code.Infrastructure.Services.GameStater;
using Code.Infrastructure.Services.GameUpdapter;
using Code.Infrastructure.Services.PersistenceProgress;
using Code.Infrastructure.Services.SaveLoad;
using Code.Infrastructure.Services.StaticData;
using Code.Levels;
using Code.Players;
using Code.Players.Factory;
using Code.Players.Provider;
using Code.UI.Hud;
using Code.VisionCone.Factory;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zenject;
using Object = UnityEngine.Object;

namespace Tests.EditMode
{
    public class ProjectIntegrityTests
    {
        private const string BootScenePath = "Assets/Scenes/Boot.unity";
        private const string GameScenePath = "Assets/Scenes/Game.unity";

        // Every Resources path the factories and services load at runtime.
        private static readonly string[] RuntimeResourcePaths =
        {
            "Player/Player", "Enemies/Enemy", "UI/UiRoot", "UI/GameHud", "ProjectContext",
        };

        [Test]
        public void BuildSettings_StartWithBootAndContainGame()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();

            Assert.AreEqual(BootScenePath, scenes.FirstOrDefault()?.path, "Boot must be the first enabled scene.");
            Assert.IsTrue(scenes.Any(s => s.path == GameScenePath), "Game must be in Build Settings (loaded by name).");
        }

        [TestCaseSource(nameof(RuntimeResourcePaths))]
        public void RuntimeResource_Loads(string path) =>
            Assert.IsNotNull(Resources.Load<GameObject>(path), $"Resources/{path} could not be loaded.");

        [Test]
        public void BalanceStaticData_Loads()
        {
            StaticDataService service = new();
            service.LoadData();

            Assert.IsNotNull(service.Balance, "Resources/StaticData/Balance/Balance is missing.");
        }

        [Test]
        public void ResourcesPrefabs_HaveNoMissingScripts()
        {
            List<string> problems = new();
            foreach (GameObject prefab in LoadResourcesPrefabs())
            {
                foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true))
                {
                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject);
                    if (missing > 0)
                        problems.Add($"{AssetDatabase.GetAssetPath(prefab)} → {GetPath(child)}: {missing} missing script(s)");
                }
            }

            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void ResourcesPrefabs_ProjectComponentsHaveNoUnassignedReferences()
        {
            List<string> problems = new();
            // GameInstaller's references point into the Game scene and are filled there (checked by the scene tests).
            foreach (GameObject prefab in LoadResourcesPrefabs())
            {
                problems.AddRange(FindUnassignedReferences(prefab, AssetDatabase.GetAssetPath(prefab))
                    .Where(problem => !problem.Contains(nameof(GameInstaller) + ".")));
            }

            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void PlayerPrefab_IsWiredForVisionAndMovement()
        {
            Player player = Resources.Load<GameObject>("Player/Player").GetComponent<Player>();

            Assert.IsNotNull(player, "Player component");
            Assert.IsTrue(player.ParentVisionMesh != null, "Player.ParentVisionMesh");
            Assert.IsTrue(player.PlayerMover != null, "Player.PlayerMover");
            Assert.IsTrue(TestReflection.GetField<Object>(player, "_visionAI") != null, "Player._visionAI");
        }

        [Test]
        public void PlayerPrefab_OwnCollidersAreNotOnVisionObstacleLayers()
        {
            Player player = Resources.Load<GameObject>("Player/Player").GetComponent<Player>();
            GameObject visionPrefab = Resources.Load<GameObject>("VisionCone/" + VisionType.VisionCircle);
            int obstacleMask = TestReflection.GetField<LayerMask>(visionPrefab.GetComponent<Code.VisionCone.Visions.BaseVisionMesh>(), "_obstacleMask").value;

            string[] blocking = player.GetComponentsInChildren<Collider>(true)
                .Where(c => (obstacleMask & (1 << c.gameObject.layer)) != 0)
                .Select(c => $"{GetPath(c.transform)} ({c.GetType().Name}, layer {LayerMask.LayerToName(c.gameObject.layer)})")
                .ToArray();

            Assert.IsEmpty(blocking,
                "The player's own colliders sit on layers the vision treats as obstacles, so the field can clip against the player:\n"
                + string.Join("\n", blocking));
        }

        [Test]
        public void EnemyPrefab_IsDetectable()
        {
            GameObject prefab = Resources.Load<GameObject>("Enemies/Enemy");
            Enemy enemy = prefab.GetComponent<Enemy>();

            Assert.IsNotNull(enemy, "Enemy component on the root");
            Assert.AreEqual(6, prefab.layer, "Enemy root must be on the Enemy layer");
            Collider rootCollider = TestReflection.GetField<Collider>(enemy, "_collider");
            Assert.IsTrue(rootCollider != null, "Enemy._collider");
            Assert.AreEqual(prefab, rootCollider.gameObject, "Detectors call TryGetComponent<Enemy> on the hit collider, so it must be on the Enemy object.");
        }

        [Test]
        public void GameHudPrefab_HasLevelView()
        {
            GameHud hud = Resources.Load<GameObject>("UI/GameHud").GetComponent<GameHud>();

            Assert.IsNotNull(hud, "GameHud component");
            Assert.IsTrue(TestReflection.GetField<Object>(hud, "_levelView") != null, "GameHud._levelView");
        }

        [Test]
        public void ProjectContext_UsesBootstrapInstaller()
        {
            ProjectContext context = Resources.Load<GameObject>("ProjectContext").GetComponent<ProjectContext>();

            Assert.IsTrue(context.Installers.OfType<BootstrapInstaller>().Any(), "ProjectContext must list BootstrapInstaller.");
        }

        [Test]
        public void Bindings_ResolveEveryService()
        {
            GameObject host = new("BootstrapInstallerHost");
            try
            {
                DiContainer container = new();
                BootstrapInstaller installer = host.AddComponent<BootstrapInstaller>();
                container.Inject(installer);
                installer.InstallBindings();
                container.Bind<IGameStarter>().To<GameStarter>().AsSingle();
                container.Bind<IGameUpdater>().To<GameUpdater>().AsSingle();

                Type[] services =
                {
                    typeof(IPlayerFactory), typeof(IEnemyFactory), typeof(IVisionConeFactory), typeof(IUIFactory),
                    typeof(ISaveLoadService), typeof(IPersistenceProgressService), typeof(ICameraProvider),
                    typeof(IPlayerProvider), typeof(IEnemyProvider), typeof(ILevelController), typeof(IStaticDataService),
                    typeof(IGameStarter), typeof(IGameUpdater),
                };

                foreach (Type service in services)
                    Assert.IsNotNull(container.Resolve(service), service.Name);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void GameScene_InstallerIsWiredAndPathIsUsable()
        {
            WithScene(GameScenePath, scene =>
            {
                GameInstaller installer = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<GameInstaller>(true))
                    .SingleOrDefault();
                Assert.IsNotNull(installer, "Game scene must contain exactly one GameInstaller.");

                Assert.IsTrue(TestReflection.GetField<Transform>(installer, "_playerSpawnPoint") != null, "_playerSpawnPoint");
                LevelPathMover path = TestReflection.GetField<LevelPathMover>(installer, "_levelPathMover");
                Assert.IsTrue(path != null, "_levelPathMover");
                Assert.GreaterOrEqual(path.Points.Count, 2, "The level path needs at least two points.");

                List<Transform> spawns = TestReflection.GetField<List<Transform>>(installer, "_enemSpawnPoints");
                Assert.IsNotEmpty(spawns, "_enemSpawnPoints");
                Assert.IsTrue(spawns.All(s => s != null), "Some enemy spawn points are unassigned.");
            });
        }

        [TestCase(BootScenePath)]
        [TestCase(GameScenePath)]
        public void Scene_HasNoMissingScriptsOrUnassignedProjectReferences(string scenePath)
        {
            WithScene(scenePath, scene =>
            {
                List<string> problems = new();
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    {
                        int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject);
                        if (missing > 0)
                            problems.Add($"{GetPath(child)}: {missing} missing script(s)");
                    }

                    problems.AddRange(FindUnassignedReferences(root, scenePath));
                }

                Assert.IsEmpty(problems, string.Join("\n", problems));
            });
        }

        private static IEnumerable<GameObject> LoadResourcesPrefabs() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>);

        private static IEnumerable<string> FindUnassignedReferences(GameObject root, string owner)
        {
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || behaviour.GetType().Namespace?.StartsWith("Code") != true)
                    continue;

                foreach (FieldInfo field in TestReflection.GetAllInstanceFields(behaviour.GetType()))
                {
                    bool serialized = field.IsPublic || field.GetCustomAttribute<SerializeField>() != null;
                    if (!serialized || field.IsNotSerialized)
                        continue;

                    object value = field.GetValue(behaviour);
                    string location = $"{owner} → {GetPath(behaviour.transform)} → {behaviour.GetType().Name}.{field.Name}";

                    if (typeof(Object).IsAssignableFrom(field.FieldType))
                    {
                        if ((Object)value == null)
                            yield return location + " is not assigned";
                    }
                    else if (value is IList list && IsObjectList(field.FieldType))
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            if ((Object)list[i] == null)
                                yield return $"{location}[{i}] is not assigned";
                        }
                    }
                }
            }
        }

        private static bool IsObjectList(Type type)
        {
            Type element = type.IsArray ? type.GetElementType() : type.IsGenericType ? type.GetGenericArguments()[0] : null;
            return element != null && typeof(Object).IsAssignableFrom(element);
        }

        private static void WithScene(string path, Action<Scene> check)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            try
            {
                check(scene);
            }
            finally
            {
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static string GetPath(Transform transform) =>
            transform.parent == null ? transform.name : GetPath(transform.parent) + "/" + transform.name;
    }
}
