namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class SpawnControllerPickupTests
    {
        private const string PrefabDir = "Assets/CapySwarm/Content/Prefabs/Pickups";

        private GameObject _poolGo;
        private PickupPool _pool;

        [SetUp]
        public void SetUp()
        {
            _poolGo = new GameObject("SpawnControllerTestPool");
            _pool = _poolGo.AddComponent<PickupPool>();
            _pool.Configure(
                LoadPrefab(PickupType.Food),
                LoadPrefab(PickupType.Coin),
                LoadPrefab(PickupType.Shield),
                LoadPrefab(PickupType.Energy));
        }

        [TearDown]
        public void TearDown()
        {
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);
            if (_poolGo != null)
                Object.DestroyImmediate(_poolGo);
        }

        [TestCase(PickupType.Food, PickupSource.Ambient)]
        [TestCase(PickupType.Coin, PickupSource.Ambient)]
        [TestCase(PickupType.Coin, PickupSource.BattleReward)]
        [TestCase(PickupType.Shield, PickupSource.Ambient)]
        [TestCase(PickupType.Energy, PickupSource.Ambient)]
        public void SpawnPickup_AcquiresExactTypeAndSourceWithIconScale(
            PickupType type,
            PickupSource source)
        {
            Vector2 position = new Vector2(100f, 200f);

            Pickup pickup = SpawnController.SpawnPickup(_pool, type, source, position);

            Assert.IsNotNull(pickup);
            Assert.AreEqual(type, pickup.Type);
            Assert.AreEqual(source, pickup.Source);
            Assert.AreEqual(position, pickup.PositionPx);
            Assert.AreEqual(Vector3.one * GameConstants.PickupIconScale, pickup.transform.localScale);
        }

        [Test]
        public void SpawnPickup_FoodPreservesExistingTelemetry()
        {
            CapyTestLog.PrintAction = _ => { };
            CapyTestLog.Enable();
            DemoReport.Enable("memory://spawn_controller_pickup_tests.json");
            DemoReport.Begin("test", "endless", seed: null, runSeconds: 1);

            SpawnController.SpawnPickup(
                _pool, PickupType.Food, PickupSource.Ambient, Vector2.zero);

            Assert.AreEqual(
                "CAPYTEST v=1 event=spawn type=food count=1 total=1",
                CapyTestLog.LastFormattedLine);
            Assert.AreEqual(1, DemoReport.GetCounter("total_spawns"));
        }

        [Test]
        public void SpawnPickup_ReusedInstanceResetsAgeAndSource()
        {
            Pickup first = SpawnController.SpawnPickup(
                _pool, PickupType.Coin, PickupSource.BattleReward, Vector2.zero);
            first.AgeSeconds = 12f;
            _pool.Release(first);

            Pickup second = SpawnController.SpawnPickup(
                _pool, PickupType.Coin, PickupSource.Ambient, Vector2.one);

            Assert.AreSame(first, second);
            Assert.AreEqual(PickupSource.Ambient, second.Source);
            Assert.AreEqual(0f, second.AgeSeconds);
        }

        [Test]
        public void SpawnPickup_NullPoolReturnsNull()
        {
            Assert.IsNull(SpawnController.SpawnPickup(
                null, PickupType.Food, PickupSource.Ambient, Vector2.zero));
        }

        [Test]
        public void FoodSpawnInterval_UsesArenaRateAndMultiplier()
        {
            Assert.AreEqual(0.25f, SpawnController.GetFoodSpawnIntervalSeconds(4f, 1f));
            Assert.AreEqual(0.5f, SpawnController.GetFoodSpawnIntervalSeconds(4f, 0.5f));
            Assert.AreEqual(0f, SpawnController.GetFoodSpawnIntervalSeconds(0f, 1f));
            Assert.IsTrue(float.IsNaN(
                SpawnController.GetFoodSpawnIntervalSeconds(float.PositiveInfinity, 1f)));
        }

        private static Pickup LoadPrefab(PickupType type)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{type}.prefab");
            Assert.IsNotNull(prefab, $"{type}.prefab not found — run PickupAssetBuilder.BuildAll.");
            return prefab.GetComponent<Pickup>();
        }
    }
}
