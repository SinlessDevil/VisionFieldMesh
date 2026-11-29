using System;
using System.Collections.Generic;
using System.Linq;
using Code.Infrastructure.Services.PersistenceProgress.Player;
using Code.Infrastructure.Services.SaveLoad;
using Code.Levels;
using Code.UI.Levels;
using Code.VisionCone.Factory;
using NUnit.Framework;
using Services.PersistenceProgress;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools.Utils;
using Object = UnityEngine.Object;

namespace Tests.EditMode
{
    public class LevelLogicTests
    {
        private const string PlayerDataKey = "PlayerData";

        private readonly List<GameObject> _spawned = new();

        [TearDown]
        public void Cleanup()
        {
            foreach (GameObject go in _spawned)
                Object.DestroyImmediate(go);

            _spawned.Clear();
        }

        [Test]
        public void LevelPathMover_GetWorldPoints_AppliesTheMoverTransform()
        {
            LevelPathMover mover = Create<LevelPathMover>();
            mover.transform.SetPositionAndRotation(new Vector3(10f, 0f, 5f), Quaternion.Euler(0f, 90f, 0f));
            TestReflection.SetField(mover, "_points", new List<Vector3> { Vector3.zero, new(0f, 0f, 2f) });

            Vector3[] world = mover.GetWorldPoints();

            Assert.That(world[0], Is.EqualTo(new Vector3(10f, 0f, 5f)).Using(Vector3EqualityComparer.Instance));
            Assert.That(world[1], Is.EqualTo(new Vector3(12f, 0f, 5f)).Using(Vector3EqualityComparer.Instance));
        }

        [Test]
        public void LevelPathMover_GetWorldPoints_DoesNotChangeAuthoredPoints()
        {
            LevelPathMover mover = Create<LevelPathMover>();
            List<Vector3> authored = new() { Vector3.zero, Vector3.one, new(2f, 0f, 2f) };
            TestReflection.SetField(mover, "_points", new List<Vector3>(authored));

            mover.GetWorldPoints();
            mover.GetWorldPoints();

            CollectionAssert.AreEqual(authored, mover.Points);
        }

        [TestCase("2.5", 2.5f)]
        [TestCase("2,5", 2.5f)]
        [TestCase("10", 10f)]
        [TestCase("0", 0.1f)]
        [TestCase("-3", 0.1f)]
        public void LevelPresenter_ParsesMoveSpeed(string input, float expected)
        {
            LevelPresenter presenter = new(null);
            TMP_InputField field = CreateInputField(input);

            Assert.AreEqual(expected, presenter.GetMoveSpeedFromInput(field), 1e-4f);
        }

        [TestCase("")]
        [TestCase("abc")]
        public void LevelPresenter_InvalidMoveSpeed_FallsBackToDefault(string input)
        {
            LevelPresenter presenter = new(null);
            TMP_InputField field = CreateInputField(input);

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Invalid move speed"));
            Assert.AreEqual(1f, presenter.GetMoveSpeedFromInput(field), 1e-4f);
        }

        [Test]
        public void LevelPresenter_DropdownIndex_MapsToVisionType()
        {
            LevelPresenter presenter = new(null);
            TMP_Dropdown dropdown = Create<TMP_Dropdown>();
            dropdown.AddOptions(Enum.GetNames(typeof(VisionType)).ToList());

            foreach (VisionType type in Enum.GetValues(typeof(VisionType)))
            {
                dropdown.SetValueWithoutNotify((int)type);
                Assert.AreEqual(type, presenter.GetVisionTypeFromInput(dropdown));
                Assert.AreEqual(type.ToString(), dropdown.options[dropdown.value].text);
            }
        }

        [Test]
        public void PrefsSaveLoad_RoundTripsPlayerData()
        {
            bool hadSave = PlayerPrefs.HasKey(PlayerDataKey);
            string previous = PlayerPrefs.GetString(PlayerDataKey, string.Empty);
            try
            {
                PersistenceProgressService progress = new();
                PrefsSaveLoadService service = new(progress);
                PlayerData data = new() { PlayerName = "TestRoundTrip", Level = 42, Position = new Vector3(1f, 2f, 3f) };

                service.Save(data);
                PlayerData loaded = service.Load();

                Assert.AreEqual("TestRoundTrip", loaded.PlayerName);
                Assert.AreEqual(42, loaded.Level);
                Assert.AreEqual(new Vector3(1f, 2f, 3f), loaded.Position);
                Assert.AreEqual(data.Inventory.Items.Length, loaded.Inventory.Items.Length);
            }
            finally
            {
                if (hadSave)
                    PlayerPrefs.SetString(PlayerDataKey, previous);
                else
                    PlayerPrefs.DeleteKey(PlayerDataKey);

                PlayerPrefs.Save();
            }
        }

        [Test]
        public void PrefsSaveLoad_NoSave_ReturnsNull()
        {
            bool hadSave = PlayerPrefs.HasKey(PlayerDataKey);
            string previous = PlayerPrefs.GetString(PlayerDataKey, string.Empty);
            try
            {
                PlayerPrefs.DeleteKey(PlayerDataKey);

                Assert.IsNull(new PrefsSaveLoadService(new PersistenceProgressService()).Load());
            }
            finally
            {
                if (hadSave)
                {
                    PlayerPrefs.SetString(PlayerDataKey, previous);
                    PlayerPrefs.Save();
                }
            }
        }

        private TMP_InputField CreateInputField(string text)
        {
            TMP_InputField field = Create<TMP_InputField>();
            field.text = text;
            return field;
        }

        private T Create<T>() where T : Component
        {
            GameObject go = new(typeof(T).Name);
            _spawned.Add(go);
            return go.AddComponent<T>();
        }
    }
}
