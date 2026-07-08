namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// (SpawnFood/SpawnShield/SpawnEnergy/SpawnCoinAt), now filled against <see cref="PickupPool"/>.
    /// GetFoodSpawnIntervalSeconds) are untouched and already covered elsewhere; not re-tested here.
    /// </summary>
    [TestFixture]
    public sealed class SpawnControllerPickupTests
    {
        private const string PrefabDir = "Assets/CapySwarm/Content/Prefabs/Pickups";

        private GameObject _poolGo;
        private PickupPool _pool;

        private static Pickup LoadPrefab(PickupType type)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{type}.prefab");
            Assert.IsNotNull(prefab, $"{type}.prefab not found — run PickupAssetBuilder.BuildAll.");
            return prefab.GetComponent<Pickup>();
        }

        [SetUp]
        public void SetUp()
        {
            _poolGo = new GameObject("SpawnControllerTestPool");
            _pool = _poolGo.AddComponent<PickupPool>();
            _pool.Configure(
                LoadPrefab(PickupType.Food), LoadPrefab(PickupType.Coin),
                LoadPrefab(PickupType.Shield), LoadPrefab(PickupType.Energy));
        }

        [TearDown]
        public void TearDown()
        {
            if (_poolGo != null)
            {
                Object.DestroyImmediate(_poolGo);
                _poolGo = null;
            }
        }

        [Test]
        public void SpawnFood_ReturnsActiveFoodPickup_WithIconScaleApplied()
        {
            var food = SpawnController.SpawnFood(_pool, new Vector2(100f, 200f));

            Assert.IsNotNull(food);
            Assert.AreEqual(PickupType.Food, food.Type);
            Assert.IsTrue(food.gameObject.activeSelf);
            Assert.AreEqual(new Vector2(100f, 200f), food.PositionPx);
            AssertIconScaleApplied(food);
        }

        [Test]
        public void SpawnShield_ReturnsActiveShieldPickup_WithIconScaleApplied()
        {
            var shield = SpawnController.SpawnShield(_pool, new Vector2(50f, 60f));

            Assert.IsNotNull(shield);
            Assert.AreEqual(PickupType.Shield, shield.Type);
            AssertIconScaleApplied(shield);
        }

        [Test]
        public void SpawnEnergy_ReturnsActiveEnergyPickup_WithIconScaleApplied()
        {
            var energy = SpawnController.SpawnEnergy(_pool, new Vector2(10f, 20f));

            Assert.IsNotNull(energy);
            Assert.AreEqual(PickupType.Energy, energy.Type);
            AssertIconScaleApplied(energy);
        }

        [Test]
        public void SpawnCoinAt_UnderMaxCount_ReturnsActiveCoinPickup()
        {
            var coin = SpawnController.SpawnCoinAt(_pool, new Vector2(1f, 2f), maxCount: 5, getCount: () => 0);

            Assert.IsNotNull(coin);
            Assert.AreEqual(PickupType.Coin, coin.Type);
            AssertIconScaleApplied(coin);
        }

        [Test]
        public void SpawnCoinAt_AtMaxCount_ReturnsNull_AndDoesNotAcquire()
        {
            var coin = SpawnController.SpawnCoinAt(_pool, new Vector2(1f, 2f), maxCount: 3, getCount: () => 3);

            Assert.IsNull(coin, "Must not spawn past the cap (mirrors the authored original's early-return guard).");
            Assert.AreEqual(0, _pool.ActiveCount(PickupType.Coin));
        }

        [Test]
        public void SpawnCoinAt_PastMaxCount_ReturnsNull()
        {
            var coin = SpawnController.SpawnCoinAt(_pool, Vector2.zero, maxCount: 3, getCount: () => 4);
            Assert.IsNull(coin);
        }

        [Test]
        public void RepeatedSpawnFood_EventuallyRollsMoreThanOneVariant()
        {
            // Deterministic-enough smoke: acquiring many food pickups should not always land on the
            // exact same variant texture (proves the GameRng roll actually runs each Acquire, not just
            // once at prefab-build time). Not seeded — a flake here would mean the roll silently
            // stopped happening, not "bad luck" (1 in 4^32 chance of a false failure).
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 32; i++)
            {
                var food = SpawnController.SpawnFood(_pool, Vector2.zero);
                seen.Add(food.Icon.sprite.texture.name);
                _pool.Release(food);
            }

            Assert.Greater(seen.Count, 1, "Expected more than one food variant across 32 spawns.");
        }

        [Test]
        public void SpawnMethods_NullPool_ReturnNullSafely()
        {
            Assert.IsNull(SpawnController.SpawnFood(null, Vector2.zero));
            Assert.IsNull(SpawnController.SpawnShield(null, Vector2.zero));
            Assert.IsNull(SpawnController.SpawnEnergy(null, Vector2.zero));
            Assert.IsNull(SpawnController.SpawnCoinAt(null, Vector2.zero, 10, () => 0));
        }

        private static void AssertIconScaleApplied(Pickup pickup)
        {
            var expected = Vector3.one * GameConstants.PickupIconScale;
            Assert.AreEqual(expected, pickup.transform.localScale);
        }
    }
}
