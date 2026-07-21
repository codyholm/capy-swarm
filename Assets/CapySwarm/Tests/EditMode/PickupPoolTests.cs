namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// <c>CapySwarm.Editor.Build.PickupAssetBuilder</c>) and <see cref="PickupPool"/>'s
    /// acquire/release/prewarm bookkeeping. No collision/collection logic is exercised here (that's
    /// the visual prefab structure, matching the level of coverage <c>MallArenaAuthoringTests</c> gives the
    /// Mall prefab family.
    ///
    /// Coordinate seam sanity: <see cref="PickupPool"/> uses the SAME bounds-relative px-&gt;units
    /// affine map as ArenaLoader/HerdView. With the default centered bounds
    /// (<see cref="ArenaDefinition.DefaultWorldBoundsUnits"/>, 101.25² units = 9720px), the arena
    /// CENTER in gameplay px (4860, 4860) must land at Unity world-unit ORIGIN (0, 0) — the same
    /// invariant ArenaPrefabBuilder centers the Mall prefab on.
    /// </summary>
    [TestFixture]
    public sealed class PickupPoolTests
    {
        private const string PrefabDir = "Assets/CapySwarm/Content/Prefabs/Pickups";
        private const float BoundsHalfExtentUnits = 50.625f; // 9720px / 2 / 96 PPU

        private GameObject _poolGo;
        private PickupPool _pool;

        private static Pickup LoadPrefab(PickupType type)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{type}.prefab");
            Assert.IsNotNull(prefab, $"{type}.prefab not found at {PrefabDir}/{type}.prefab — run " +
                                      "PickupAssetBuilder.BuildAll.");
            var pickup = prefab.GetComponent<Pickup>();
            Assert.IsNotNull(pickup, $"{type}.prefab root must carry a Pickup component.");
            return pickup;
        }

        [SetUp]
        public void SetUp()
        {
            _poolGo = new GameObject("PickupPoolUnderTest");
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

        // ============================== prefab structure ==============================

        [TestCase(PickupType.Food)]
        [TestCase(PickupType.Coin)]
        [TestCase(PickupType.Shield)]
        [TestCase(PickupType.Energy)]
        public void Prefab_HasExpectedChildrenAndType(PickupType type)
        {
            var pickup = LoadPrefab(type);

            Assert.AreEqual(type, pickup.Type, "Pickup._type must match the prefab's own file name/type.");
            Assert.IsNotNull(pickup.Icon, "Icon child must exist.");
            Assert.IsNotNull(pickup.Shadow, "Shadow child must exist.");
            Assert.IsNotNull(pickup.Glow, "Glow child must exist.");
            Assert.IsNotNull(pickup.Icon.sprite, "Icon must have a sprite assigned.");
            Assert.IsNotNull(pickup.Shadow.sprite, "Shadow must have a sprite assigned.");
            Assert.IsNotNull(pickup.Glow.sprite, "Glow must have a sprite assigned.");

            Assert.AreEqual(Pickup.IconChildName, pickup.Icon.name);
            Assert.AreEqual(Pickup.ShadowChildName, pickup.Shadow.name);
            Assert.AreEqual(Pickup.GlowChildName, pickup.Glow.name);
            Assert.AreEqual(pickup.transform, pickup.Icon.transform.parent, "Icon must be a direct child of the pickup root.");
            Assert.AreEqual(pickup.transform, pickup.Shadow.transform.parent, "Shadow must be a direct child of the pickup root.");
            Assert.AreEqual(pickup.transform, pickup.Glow.transform.parent, "Glow must be a direct child of the pickup root.");
        }

        [TestCase(PickupType.Food, 4)]
        [TestCase(PickupType.Coin, 0)]
        [TestCase(PickupType.Shield, 0)]
        [TestCase(PickupType.Energy, 0)]
        public void Prefab_FoodVariantArraySize_OnlyPopulatedOnFood(PickupType type, int expectedCount)
        {
            var pickup = LoadPrefab(type);
            var so = new SerializedObject(pickup);
            var variants = so.FindProperty("_foodVariantIcons");

            Assert.AreEqual(expectedCount, variants.arraySize,
                $"{type}'s _foodVariantIcons array size must be {expectedCount}.");
        }

        [Test]
        public void NonFoodPrefabs_ResolveToTheirRealPerTypeArt()
        {
            Assert.AreEqual("coin", LoadPrefab(PickupType.Coin).Icon.sprite.texture.name);
            Assert.AreEqual("shield", LoadPrefab(PickupType.Shield).Icon.sprite.texture.name);
            Assert.AreEqual("energy", LoadPrefab(PickupType.Energy).Icon.sprite.texture.name);
        }

        [Test]
        public void AllFourPrefabs_ShareQ3sBakedPropShadowSprite()
        {
            var sharedShadow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/Arenas/Shared/prop_shadow.png");
            Assert.IsNotNull(sharedShadow, "requirement's shared shadow bake must exist.");

            foreach (PickupType type in new[] { PickupType.Food, PickupType.Coin, PickupType.Shield, PickupType.Energy })
            {
                var pickup = LoadPrefab(type);
                Assert.AreEqual(sharedShadow, pickup.Shadow.sprite,
                    $"{type}'s shadow must reuse the shared bake (earlier requirement decision), not a new one.");
            }
        }

        // ================================= pool lifecycle =================================

        [Test]
        public void Acquire_ActivatesAndTracksInstance()
        {
            var pickup = _pool.Acquire(PickupType.Coin, PickupSource.Ambient, new Vector2(4860f, 4860f));

            Assert.IsNotNull(pickup);
            Assert.IsTrue(pickup.gameObject.activeSelf, "Acquired pickup must be active.");
            Assert.AreEqual(PickupType.Coin, pickup.Type);
            Assert.AreEqual(PickupSource.Ambient, pickup.Source);
            Assert.AreEqual(1, _pool.ActiveCount(PickupType.Coin));
            Assert.AreEqual(1, _pool.Active.Count);
        }

        [Test]
        public void ReleaseAndReacquire_ResetsSourceAndAgeInBothDirections()
        {
            Pickup pickup = _pool.Acquire(
                PickupType.Coin, PickupSource.BattleReward, Vector2.zero);
            int rewardAcquisitionId = pickup.AcquisitionId;
            pickup.AgeSeconds = 37f;
            _pool.Release(pickup);

            Pickup ambient = _pool.Acquire(
                PickupType.Coin, PickupSource.Ambient, Vector2.one);
            int ambientAcquisitionId = ambient.AcquisitionId;
            Assert.AreSame(pickup, ambient);
            Assert.Greater(ambient.AcquisitionId, rewardAcquisitionId);
            Assert.AreEqual(PickupSource.Ambient, ambient.Source);
            Assert.AreEqual(0f, ambient.AgeSeconds);

            ambient.AgeSeconds = 12f;
            _pool.Release(ambient);
            Pickup reward = _pool.Acquire(
                PickupType.Coin, PickupSource.BattleReward, Vector2.zero);
            Assert.AreSame(ambient, reward);
            Assert.Greater(reward.AcquisitionId, ambientAcquisitionId);
            Assert.AreEqual(PickupSource.BattleReward, reward.Source);
            Assert.AreEqual(0f, reward.AgeSeconds);
        }

        [Test]
        public void ActiveCount_WithSourceSeparatesAmbientAndRewardCoins()
        {
            _pool.Acquire(PickupType.Coin, PickupSource.Ambient, Vector2.zero);
            _pool.Acquire(PickupType.Coin, PickupSource.BattleReward, Vector2.zero);

            Assert.AreEqual(2, _pool.ActiveCount(PickupType.Coin));
            Assert.AreEqual(1, _pool.ActiveCount(PickupType.Coin, PickupSource.Ambient));
            Assert.AreEqual(1, _pool.ActiveCount(PickupType.Coin, PickupSource.BattleReward));
        }

        [Test]
        public void PrepareForRound_ReservesAndPrewarmsFullBoundIdempotently()
        {
            _pool.PrepareForRound(60, 100, 3, 8, 200);

            Assert.GreaterOrEqual(_pool.ActiveCapacity, 371);
            Assert.GreaterOrEqual(_pool.AvailableCount(PickupType.Food), 60);
            Assert.GreaterOrEqual(_pool.AvailableCount(PickupType.Coin), 300);
            Assert.GreaterOrEqual(_pool.AvailableCount(PickupType.Shield), 3);
            Assert.GreaterOrEqual(_pool.AvailableCount(PickupType.Energy), 8);

            int childCount = _poolGo.transform.childCount;
            _pool.PrepareForRound(20, 10, 1, 3, 20);
            Assert.AreEqual(childCount, _poolGo.transform.childCount,
                "Equal-or-smaller preparation must not instantiate again.");
        }

        [Test]
        public void Acquire_ArenaCenterPx_PlacesAtWorldOrigin()
        {
            // Default bounds (ArenaDefinition.DefaultWorldBoundsUnits) are centered on the origin;
            // (4860, 4860) is the exact gameplay-px arena center (9720/2) per ArenaLoader's own
            // hand-verified conversions.
            var pickup = _pool.Acquire(PickupType.Food, PickupSource.Ambient, new Vector2(4860f, 4860f));
            Assert.AreEqual(Vector3.zero, pickup.transform.position);
        }

        [Test]
        public void Acquire_ArenaTopLeftCornerPx_PlacesAtBoundsTopLeftUnits()
        {
            // Gameplay px origin (0,0) is the corner-origin, +Y-down top-left of the arena; in view
            // units (centered, +Y up) that's (boundsMin.x, boundsMax.y) — top-left of the bounds Rect.
            var pickup = _pool.Acquire(PickupType.Shield, PickupSource.Ambient, new Vector2(0f, 0f));
            var pos = pickup.transform.position;
            Assert.AreEqual(-BoundsHalfExtentUnits, pos.x, 1e-3f);
            Assert.AreEqual(BoundsHalfExtentUnits, pos.y, 1e-3f);
        }

        [Test]
        public void Acquire_RecordsPositionPx_Verbatim()
        {
            var px = new Vector2(1234f, 5678f);
            var pickup = _pool.Acquire(PickupType.Energy, PickupSource.Ambient, px);
            Assert.AreEqual(px, pickup.PositionPx);
        }

        [Test]
        public void Release_DeactivatesAndUntracks()
        {
            var pickup = _pool.Acquire(PickupType.Shield, PickupSource.Ambient, Vector2.zero);
            _pool.Release(pickup);

            Assert.IsFalse(pickup.gameObject.activeSelf, "Released pickup must be deactivated.");
            Assert.AreEqual(0, _pool.ActiveCount(PickupType.Shield));
            Assert.AreEqual(0, _pool.Active.Count);
        }

        [Test]
        public void Release_ThenAcquireSameType_ReusesTheSameInstance()
        {
            var first = _pool.Acquire(PickupType.Energy, PickupSource.Ambient, Vector2.zero);
            _pool.Release(first);
            var second = _pool.Acquire(PickupType.Energy, PickupSource.Ambient, new Vector2(100f, 100f));

            Assert.AreSame(first, second, "PickupPool must reuse a released instance, not instantiate a new one.");
        }

        [Test]
        public void Acquire_BeyondPrewarm_GrowsPoolWithNewInstances()
        {
            // ShieldMaxCount=3 -> the default shield prewarm is exactly 3; acquiring four shields
            // concurrently (all active, none released) must lazily grow the pool with a distinct
            // fourth instance rather than throwing or returning an active instance twice.
            var first = _pool.Acquire(PickupType.Shield, PickupSource.Ambient, Vector2.zero);
            var second = _pool.Acquire(PickupType.Shield, PickupSource.Ambient, Vector2.zero);
            var third = _pool.Acquire(PickupType.Shield, PickupSource.Ambient, Vector2.zero);
            var fourth = _pool.Acquire(PickupType.Shield, PickupSource.Ambient, Vector2.zero);

            Assert.AreNotSame(first, second);
            Assert.AreNotSame(second, third);
            Assert.AreNotSame(third, fourth);
            Assert.AreEqual(4, _pool.ActiveCount(PickupType.Shield));
        }

        [Test]
        public void ReleaseAll_ClearsEveryActivePickup()
        {
            _pool.Acquire(PickupType.Food, PickupSource.Ambient, Vector2.zero);
            _pool.Acquire(PickupType.Coin, PickupSource.Ambient, Vector2.zero);
            _pool.Acquire(PickupType.Shield, PickupSource.Ambient, Vector2.zero);
            _pool.Acquire(PickupType.Energy, PickupSource.Ambient, Vector2.zero);
            Assert.AreEqual(4, _pool.Active.Count);

            _pool.ReleaseAll();

            Assert.AreEqual(0, _pool.Active.Count);

            Pickup firstNextRound = _pool.Acquire(
                PickupType.Food, PickupSource.Ambient, Vector2.zero);
            Assert.AreEqual(1, firstNextRound.AcquisitionId,
                "round reset must restart deterministic acquisition identity");
        }

        [Test]
        public void Acquire_Food_RollsIconFromTheFourRealVariants()
        {
            var validNames = new[] { "tomato", "cabbage", "corn", "turnip" };
            var pickup = _pool.Acquire(PickupType.Food, PickupSource.Ambient, Vector2.zero);

            CollectionAssert.Contains(validNames, pickup.Icon.sprite.texture.name,
                "Food's rolled icon must be one of the four real authored-sourced variant textures.");
        }

        [Test]
        public void Acquire_NonFoodTypes_NeverChangeTheirBakedIcon()
        {
            var coin = _pool.Acquire(PickupType.Coin, PickupSource.Ambient, Vector2.zero);
            Assert.AreEqual("coin", coin.Icon.sprite.texture.name);

            var shield = _pool.Acquire(PickupType.Shield, PickupSource.Ambient, Vector2.zero);
            Assert.AreEqual("shield", shield.Icon.sprite.texture.name);

            var energy = _pool.Acquire(PickupType.Energy, PickupSource.Ambient, Vector2.zero);
            Assert.AreEqual("energy", energy.Icon.sprite.texture.name);
        }
    }
}
