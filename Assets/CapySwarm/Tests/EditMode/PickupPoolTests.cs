namespace CapySwarm.Tests
{
    using System.Linq;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// The pooled Pickup prefab family (Food/Coin/Shield/Energy, baked by
    /// <c>CapySwarm.Editor.Build.PickupAssetBuilder</c>) and <see cref="PickupPool"/>'s
    /// acquire/release/prewarm bookkeeping. No collision/collection logic is exercised here (that's
    /// <c>CollisionsOrchestrator</c>'s scope) — these tests only cover the pool's own lifecycle and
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
            Assert.IsNotNull(sharedShadow, "the shared shadow bake must exist.");

            foreach (PickupType type in new[] { PickupType.Food, PickupType.Coin, PickupType.Shield, PickupType.Energy })
            {
                var pickup = LoadPrefab(type);
                Assert.AreEqual(sharedShadow, pickup.Shadow.sprite,
                    $"{type}'s shadow must reuse the shared bake, not a new one.");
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

        // ============================== round-start guidance visibility ==============================

        private Pickup[] AcquireMixedActiveSet()
        {
            return new[]
            {
                _pool.Acquire(PickupType.Food, PickupSource.Ambient, new Vector2(100f, 100f)),
                _pool.Acquire(PickupType.Coin, PickupSource.Ambient, new Vector2(200f, 200f)),
                _pool.Acquire(PickupType.Coin, PickupSource.BattleReward, new Vector2(300f, 300f)),
                _pool.Acquire(PickupType.Shield, PickupSource.Ambient, new Vector2(400f, 400f)),
                _pool.Acquire(PickupType.Energy, PickupSource.Ambient, new Vector2(500f, 500f)),
            };
        }

        [Test]
        public void HideAllPickups_DisablesRenderersWithoutTouchingPoolState()
        {
            Pickup[] active = AcquireMixedActiveSet();
            int[] expectedIds = active.Select(p => p.AcquisitionId).ToArray();
            PickupType[] expectedTypes = active.Select(p => p.Type).ToArray();
            PickupSource[] expectedSources = active.Select(p => p.Source).ToArray();
            Vector2[] expectedPositionsPx = active.Select(p => p.PositionPx).ToArray();
            Vector3[] expectedWorldPositions = active.Select(p => p.transform.position).ToArray();
            Pickup[] expectedActiveOrder = _pool.Active.ToArray();
            int expectedFood = _pool.ActiveCount(PickupType.Food);
            int expectedCoin = _pool.ActiveCount(PickupType.Coin);
            int expectedShield = _pool.ActiveCount(PickupType.Shield);
            int expectedEnergy = _pool.ActiveCount(PickupType.Energy);

            _pool.HideAllPickups();

            for (int i = 0; i < active.Length; i++)
            {
                Pickup pickup = active[i];
                Assert.IsFalse(pickup.Visible, "hiding must set Visible false on every active pickup.");
                Assert.IsFalse(pickup.Icon.enabled, "hiding must disable the Icon renderer.");
                Assert.IsFalse(pickup.Shadow.enabled, "hiding must disable the Shadow renderer.");
                Assert.IsFalse(pickup.Glow.enabled, "hiding must disable the Glow renderer.");
                Assert.AreEqual(expectedIds[i], pickup.AcquisitionId, "hiding must not change acquisition identity.");
                Assert.AreEqual(expectedTypes[i], pickup.Type, "hiding must not change pickup type.");
                Assert.AreEqual(expectedSources[i], pickup.Source, "hiding must not change pickup source.");
                Assert.AreEqual(expectedPositionsPx[i], pickup.PositionPx, "hiding must not change PositionPx.");
                Assert.AreEqual(expectedWorldPositions[i], pickup.transform.position, "hiding must not move the pickup.");
                Assert.IsTrue(_pool.IsActive(pickup), "hiding must not remove any pickup from the active set.");
            }

            CollectionAssert.AreEqual(expectedActiveOrder, _pool.Active.ToArray(),
                "hiding must not reorder or mutate the pool's active list.");
            Assert.AreEqual(expectedFood, _pool.ActiveCount(PickupType.Food), "hiding must not change per-type active counts.");
            Assert.AreEqual(expectedCoin, _pool.ActiveCount(PickupType.Coin), "hiding must not change per-type active counts.");
            Assert.AreEqual(expectedShield, _pool.ActiveCount(PickupType.Shield), "hiding must not change per-type active counts.");
            Assert.AreEqual(expectedEnergy, _pool.ActiveCount(PickupType.Energy), "hiding must not change per-type active counts.");
        }

        [Test]
        public void RevealAllPickups_RestoresSameInstancesUnchanged()
        {
            Pickup[] active = AcquireMixedActiveSet();
            Pickup[] expectedOrder = _pool.Active.ToArray();
            int capacityBefore = _pool.ActiveCapacity;
            int foodAvailableBefore = _pool.AvailableCount(PickupType.Food);
            int coinAvailableBefore = _pool.AvailableCount(PickupType.Coin);
            int shieldAvailableBefore = _pool.AvailableCount(PickupType.Shield);
            int energyAvailableBefore = _pool.AvailableCount(PickupType.Energy);

            _pool.HideAllPickups();
            _pool.RevealAllPickups();

            CollectionAssert.AreEqual(expectedOrder, _pool.Active.ToArray(),
                "revealing must restore the exact same instances in the exact same order.");
            foreach (Pickup pickup in active)
            {
                Assert.IsTrue(pickup.Visible, "revealing must set Visible true on every previously-hidden pickup.");
                Assert.IsTrue(pickup.Icon.enabled, "revealing must re-enable the Icon renderer.");
                Assert.IsTrue(pickup.Shadow.enabled, "revealing must re-enable the Shadow renderer.");
                Assert.IsTrue(pickup.Glow.enabled, "revealing must re-enable the Glow renderer.");
            }
            Assert.AreEqual(capacityBefore, _pool.ActiveCapacity, "a hide/reveal cycle must not grow pool capacity.");
            Assert.AreEqual(foodAvailableBefore, _pool.AvailableCount(PickupType.Food),
                "a hide/reveal cycle must not create or drop instances.");
            Assert.AreEqual(coinAvailableBefore, _pool.AvailableCount(PickupType.Coin),
                "a hide/reveal cycle must not create or drop instances.");
            Assert.AreEqual(shieldAvailableBefore, _pool.AvailableCount(PickupType.Shield),
                "a hide/reveal cycle must not create or drop instances.");
            Assert.AreEqual(energyAvailableBefore, _pool.AvailableCount(PickupType.Energy),
                "a hide/reveal cycle must not create or drop instances.");
        }

        // Forward-looking guard rather than a regression guard: today's reveal is a stateless loop, so
        // this cannot fail. It pins the asymmetry against the enemy precedent, where RevealAllBots
        // routes through ActivateBot and a repeat WOULD re-fade and re-protect. Pickups must never
        // grow an arrival path that makes a second reveal observable.
        [Test]
        public void RevealAllPickups_CalledTwice_IsIdempotent()
        {
            AcquireMixedActiveSet();
            _pool.HideAllPickups();
            _pool.RevealAllPickups();

            Pickup[] afterFirstReveal = _pool.Active.ToArray();
            int[] idsAfterFirstReveal = afterFirstReveal.Select(p => p.AcquisitionId).ToArray();
            int foodAvailableAfterFirst = _pool.AvailableCount(PickupType.Food);
            int coinAvailableAfterFirst = _pool.AvailableCount(PickupType.Coin);
            int shieldAvailableAfterFirst = _pool.AvailableCount(PickupType.Shield);
            int energyAvailableAfterFirst = _pool.AvailableCount(PickupType.Energy);

            _pool.RevealAllPickups();

            CollectionAssert.AreEqual(afterFirstReveal, _pool.Active.ToArray(),
                "a repeated reveal must not duplicate, drop, or reorder active pickups.");
            CollectionAssert.AreEqual(idsAfterFirstReveal, _pool.Active.Select(p => p.AcquisitionId).ToArray(),
                "a repeated reveal must not re-acquire (change the identity of) any pickup.");
            Assert.AreEqual(foodAvailableAfterFirst, _pool.AvailableCount(PickupType.Food),
                "a repeated reveal must not consume pool capacity.");
            Assert.AreEqual(coinAvailableAfterFirst, _pool.AvailableCount(PickupType.Coin),
                "a repeated reveal must not consume pool capacity.");
            Assert.AreEqual(shieldAvailableAfterFirst, _pool.AvailableCount(PickupType.Shield),
                "a repeated reveal must not consume pool capacity.");
            Assert.AreEqual(energyAvailableAfterFirst, _pool.AvailableCount(PickupType.Energy),
                "a repeated reveal must not consume pool capacity.");
        }

        [Test]
        public void HideAndRevealAllPickups_OnEmptyPool_NeverInstantiatesOrPrewarms()
        {
            // Configure() alone does not initialize/prewarm the pool (EnsureInitialized runs lazily on
            // first Acquire/Release/ReleaseAll/AvailableCount), so childCount is genuinely zero here.
            // That uninitialized state is the whole point: it is what makes this able to catch someone
            // adding EnsureInitialized() to the presentation path, where prewarm would instantiate.
            // Reading AvailableCount here instead would initialize the pool and destroy the signal.
            Assert.AreEqual(0, _poolGo.transform.childCount, "precondition: nothing has been prewarmed yet.");

            _pool.HideAllPickups();
            _pool.RevealAllPickups();

            Assert.AreEqual(0, _poolGo.transform.childCount,
                "hide/reveal on an empty, uninitialized pool must not trigger prewarm instantiation.");
        }

        [Test]
        public void Release_WhileHidden_ReacquiredInstance_IsVisibleAgain_GuardsRestartDuringGuidance()
        {
            var pickup = _pool.Acquire(PickupType.Coin, PickupSource.Ambient, Vector2.zero);
            int firstAcquisitionId = pickup.AcquisitionId;
            _pool.HideAllPickups();
            Assert.IsFalse(pickup.Visible, "precondition: the pickup must be hidden before release.");

            _pool.Release(pickup);
            var reacquired = _pool.Acquire(PickupType.Coin, PickupSource.Ambient, Vector2.zero);

            Assert.AreSame(pickup, reacquired, "the same pooled instance must be reused.");
            Assert.AreNotEqual(firstAcquisitionId, reacquired.AcquisitionId,
                "a restart during guidance must not smuggle the previous lifecycle's identity across the release.");
            Assert.IsTrue(reacquired.Visible,
                "a pickup released while hidden (e.g. a restart during round-start guidance) must be rented back visible.");
            Assert.IsTrue(reacquired.Icon.enabled, "a re-acquired pickup's Icon renderer must be re-enabled.");
            Assert.IsTrue(reacquired.Shadow.enabled, "a re-acquired pickup's Shadow renderer must be re-enabled.");
            Assert.IsTrue(reacquired.Glow.enabled, "a re-acquired pickup's Glow renderer must be re-enabled.");
        }

        [Test]
        public void RoundResetWhileHidden_ReacquiredPickups_AreVisible()
        {
            Pickup[] active = AcquireMixedActiveSet();
            _pool.HideAllPickups();
            foreach (Pickup pickup in active)
                Assert.IsFalse(pickup.Visible, "precondition: every active pickup must be hidden.");

            _pool.ReleaseAll();
            _pool.PrepareForRound(20, 10, 1, 3, 20);

            var nextRoundFood = _pool.Acquire(PickupType.Food, PickupSource.Ambient, Vector2.zero);
            Assert.IsTrue(nextRoundFood.Visible,
                "a full round reset while hidden must not carry hidden presentation state into the next round.");
            Assert.IsTrue(nextRoundFood.Icon.enabled, "the next round's re-acquired pickup Icon renderer must be enabled.");
            Assert.IsTrue(nextRoundFood.Shadow.enabled, "the next round's re-acquired pickup Shadow renderer must be enabled.");
            Assert.IsTrue(nextRoundFood.Glow.enabled, "the next round's re-acquired pickup Glow renderer must be enabled.");
        }
    }
}
