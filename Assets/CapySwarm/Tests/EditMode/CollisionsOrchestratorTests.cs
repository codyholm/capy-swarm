namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    /// <summary>
    /// The load-bearing frame-order invariant: when eating food GROWS the herd, the player
    /// segment-position cache is
    /// refreshed the SAME tick, so a coin sitting exactly at the newly-added follower's formation
    /// slot is collected in that same frame's coin pass.
    ///
    /// The pair of tests is the discriminator: with NO food the coin at the unborn follower's slot is
    /// unreachable (control), but with food-driven growth in the same tick it IS collected — which can
    /// only happen if <see cref="CollisionsOrchestrator"/> re-caches segments between the food and
    /// coin passes. Runs headless (no MonoBehaviour lifecycle) by driving a GameContext directly.
    /// </summary>
    [TestFixture]
    public sealed class CollisionsOrchestratorTests
    {
        private const string FoodPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Food.prefab";
        private const string CoinPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Coin.prefab";
        private const string EnergyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Energy.prefab";
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";

        private const float LeaderX = 200f;
        private const float YLine = 500f;

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);
        }

        [Test]
        public void FoodGrowth_RefreshesSegmentCache_CoinAtNewFollowerCollectedSameTick()
        {
            var ctx = BuildContext(out HerdView herd, out PickupPool pool);

            // The slot the NEXT follower (index 3) will occupy once the herd grows from 3 → 4.
            Vector2 newFollowerPos = herd.State.ComputeFollowerSpawnPosition(3);

            // Pre-condition guard: with only 3 followers, NO current segment reaches that slot — so a
            // coin there is only collectable AFTER the follower is born (else the test is inconclusive).
            herd.GetSegmentPositions(ctx.PlayerSegments);
            float coinRadius = herd.GetEffectiveCoinRadius();
            Assert.IsFalse(AnyWithin(ctx.PlayerSegments, newFollowerPos, coinRadius),
                "test setup invalid: the coin slot is already within reach of an existing segment");

            var food = pool.Acquire(PickupType.Food, PickupSource.Ambient, herd.LeaderPosition); // at the leader → eaten
            var coin = pool.Acquire(PickupType.Coin, PickupSource.Ambient, newFollowerPos);      // at the unborn follower
            var collisions = new CollisionsOrchestrator();

            collisions.CheckPlayerCollisions(ctx);

            Assert.AreEqual(5, herd.TotalSize, "eating the food should have grown the herd hero+3 → hero+4");
            Assert.AreEqual(4, herd.FollowerCount, "follower count should have grown 3 → 4");
            Assert.IsFalse(IsActive(pool, food), "the food at the leader should have been collected");
            Assert.IsFalse(IsActive(pool, coin),
                "the coin at the NEW follower's slot must be collected the same tick — the segment cache " +
                "was refreshed after food growth");
            Assert.AreEqual(1, ctx.State.CoinPickupsCollected,
                "the real coin collision must advance pickup-only mission progress.");
            Assert.AreEqual(1, ctx.State.CoinsCollected,
                "the same real coin collision must also advance the bankable round total.");
        }

        [Test]
        public void CoinAtUnbornFollowerSlot_NotCollected_WithoutGrowth()
        {
            var ctx = BuildContext(out HerdView herd, out PickupPool pool);

            Vector2 newFollowerPos = herd.State.ComputeFollowerSpawnPosition(3);
            var coin = pool.Acquire(PickupType.Coin, PickupSource.Ambient, newFollowerPos); // no food → no growth this tick
            var collisions = new CollisionsOrchestrator();

            collisions.CheckPlayerCollisions(ctx);

            Assert.AreEqual(4, herd.TotalSize, "no food present → herd stays at size 4 (hero + 3)");
            Assert.IsTrue(IsActive(pool, coin),
                "without food-driven growth, the coin at the unborn follower's slot is unreachable");
        }

        [TestCase(PickupSource.Ambient)]
        [TestCase(PickupSource.BattleReward)]
        public void CoinCollision_BothSourcesUseCollectedCurrencyPath(PickupSource source)
        {
            var ctx = BuildContext(out HerdView herd, out PickupPool pool);
            Pickup coin = pool.Acquire(PickupType.Coin, source, herd.LeaderPosition);

            new CollisionsOrchestrator().CheckPlayerCollisions(ctx);

            Assert.IsFalse(IsActive(pool, coin));
            Assert.AreEqual(1, ctx.State.CoinPickupsCollected);
            Assert.AreEqual(1, ctx.State.CoinsCollected);
            Assert.AreEqual(source, coin.Source,
                "collection must snapshot and preserve the active lifetime's provenance before reuse");
        }

        [Test]
        public void EnergyCollision_AtMaximumLivesIsSilentAndLeavesPickupActive()
        {
            var ctx = BuildContext(out HerdView herd, out PickupPool pool);
            ctx.State.LivesRemaining = GameConstants.EndlessMaxLives;
            Pickup energy = pool.Acquire(
                PickupType.Energy, PickupSource.Ambient, herd.LeaderPosition);
            int pulseRequestsBefore = herd.PulseLeaderRequests;

            CapyTestLog.PrintAction = _ => { };
            CapyTestLog.Enable();
            CapyTestLog.Pickup("sentinel", "test", herd.TotalSize);
            string logBefore = CapyTestLog.LastFormattedLine;
            DemoReport.Enable("memory://max-lives-energy.json");
            DemoReport.Begin("mall", "endless", seed: 1, runSeconds: 1);
            int reportBefore = DemoReport.GetCounter("total_pickups");

            new CollisionsOrchestrator().CheckPlayerCollisions(ctx);

            Assert.AreEqual(GameConstants.EndlessMaxLives, ctx.State.LivesRemaining);
            Assert.IsTrue(IsActive(pool, energy));
            Assert.AreEqual(logBefore, CapyTestLog.LastFormattedLine);
            Assert.AreEqual(reportBefore, DemoReport.GetCounter("total_pickups"));
            Assert.AreEqual(pulseRequestsBefore, herd.PulseLeaderRequests);
        }

        [Test]
        public void EnergyCollision_WithMissingLifeRestoresAndCollects()
        {
            var ctx = BuildContext(out HerdView herd, out PickupPool pool);
            ctx.State.LivesRemaining = GameConstants.EndlessMaxLives - 1;
            Pickup energy = pool.Acquire(
                PickupType.Energy, PickupSource.Ambient, herd.LeaderPosition);

            CapyTestLog.PrintAction = _ => { };
            CapyTestLog.Enable();
            DemoReport.Enable("memory://missing-life-energy.json");
            DemoReport.Begin("mall", "endless", seed: 1, runSeconds: 1);

            new CollisionsOrchestrator().CheckPlayerCollisions(ctx);

            Assert.AreEqual(GameConstants.EndlessMaxLives, ctx.State.LivesRemaining);
            Assert.IsFalse(IsActive(pool, energy));
            StringAssert.Contains("event=pickup", CapyTestLog.LastFormattedLine);
            StringAssert.Contains("type=energy", CapyTestLog.LastFormattedLine);
            Assert.AreEqual(1, DemoReport.GetCounter("total_pickups"));
        }

        [Test]
        public void AbilityFoodTick_EmitsSourceAndResultingHerdSize()
        {
            var ctx = BuildContext(out HerdView herd, out _);
            DemoReport.Enable("memory://ability-food-balance.json");
            DemoReport.Begin("mall", "endless", seed: 1, runSeconds: 1);

            new CollisionsOrchestrator().ApplyPlayerFoodTick(
                ctx, herd.LeaderPosition, source: "picnic_patch");

            var events = GetBalanceEvents();
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual("ability_food_tick", events[0]["event"]);
            Assert.AreEqual("picnic_patch", events[0]["source"]);
            Assert.AreEqual(herd.TotalSize, events[0]["resulting_herd_size"]);
        }

        [Test]
        public void ProtectedBot_FoodOverlapStillConsumesAndGrowsBot()
        {
            var ctx = BuildContext(out _, out PickupPool pool);
            var botManager = BuildBotManager();
            botManager.SpawnBotAt(new Vector2(600f, 600f), 1f, 1f, EnemyType.Hedgehog);
            HerdView bot = botManager.Bots[0];
            ctx.BotManager = botManager;
            int sizeBefore = bot.TotalSize;
            Pickup food = pool.Acquire(PickupType.Food, PickupSource.Ambient, bot.LeaderPosition);

            Assert.IsTrue(bot.IsSpawnProtected, "the fixture must exercise food during activation protection");

            new CollisionsOrchestrator().CheckBotFoodCollisions(ctx);

            Assert.IsFalse(IsActive(pool, food), "spawn protection must not suppress ordinary bot food pickup");
            Assert.AreEqual(sizeBefore + GameConstants.FoodGrowthAmount, bot.TotalSize,
                "the protected bot must keep its normal food-growth behavior");
        }

        // ==================== setup helpers ====================

        private GameContext BuildContext(out HerdView herd, out PickupPool pool)
        {
            herd = BuildStraightTrailHerd(3);
            pool = BuildPool();

            var ctx = new GameContext
            {
                PlayerHerd = herd,
                Pickups = pool,
                UsePhysicsObstacles = false,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ElapsedTime = 0f,
                    MaxHerdSize = 4,
                    ArenaConfig = new ArenaConfig
                    {
                        Id = ArenaId.Mall,
                        Width = 9720f,
                        Height = 9720f,
                        ObstacleConfigs = new List<ObstacleConfig>(),
                    },
                },
            };
            return ctx;
        }

        private HerdView BuildStraightTrailHerd(int followerCount)
        {
            var go = new GameObject("PlayerHerd");
            _spawned.Add(go);
            var view = go.AddComponent<HerdView>();

            view.SetDirection(new Vector2(1f, 0f)); // forces EnsureInitialized; gameplay forward = +X
            view.State.SetFootprints(64f, 64f);     // player capybara raw footprint (rendered 96)
            view.State.SetLeaderPosition(new Vector2(0f, YLine));
            for (int x = 1; x <= (int)LeaderX; x++)
                view.State.Tick(new Vector2(x, YLine));

            view.Grow(followerCount); // places the followers on the straight trail
            return view;
        }

        private PickupPool BuildPool()
        {
            var go = new GameObject("Pickups");
            _spawned.Add(go);
            var pool = go.AddComponent<PickupPool>();

            var food = AssetDatabase.LoadAssetAtPath<Pickup>(FoodPrefabPath);
            var coin = AssetDatabase.LoadAssetAtPath<Pickup>(CoinPrefabPath);
            var energy = AssetDatabase.LoadAssetAtPath<Pickup>(EnergyPrefabPath);
            Assert.IsNotNull(food, $"missing {FoodPrefabPath}");
            Assert.IsNotNull(coin, $"missing {CoinPrefabPath}");
            Assert.IsNotNull(energy, $"missing {EnergyPrefabPath}");
            pool.Configure(food, coin, null, energy);
            return pool;
        }

        private BotManager BuildBotManager()
        {
            var botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            Assert.IsNotNull(botPrefab, $"missing {BotPrefabPath}");
            var container = new GameObject("Bots");
            _spawned.Add(container);
            var manager = new BotManager(botPrefab, container.transform, (_, _, _, _) => null);
            manager.SetBoundsUnits(ArenaDefinition.DefaultWorldBoundsUnits);
            return manager;
        }

        private static bool IsActive(PickupPool pool, Pickup pickup)
        {
            var active = pool.Active;
            for (int i = 0; i < active.Count; i++)
                if (active[i] == pickup) return true;
            return false;
        }

        private static bool AnyWithin(List<Vector2> segments, Vector2 point, float radius)
        {
            for (int i = 0; i < segments.Count; i++)
                if (CollisionHelper.IsWithinRadius(segments[i], point, radius))
                    return true;
            return false;
        }

        private static List<Dictionary<string, object>> GetBalanceEvents()
        {
            FieldInfo field = typeof(DemoReport).GetField(
                "_balanceEvents", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }
    }
}
