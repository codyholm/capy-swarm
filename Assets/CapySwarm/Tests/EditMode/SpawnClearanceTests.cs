namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class SpawnClearanceTests
    {
        [TearDown]
        public void TearDown()
        {
            DemoRng.Reset();
            DemoRng.ResetDelegates();
        }

        [Test]
        public void ClearancePath_RejectsAll_WhenBoundsInsideObstacleClearance()
        {
            // Obstacle (1000,1000) R=100; clearance 200 -> every point within 300 of center is rejected.
            var arenaConfig = MakeArenaConfig(new ObstacleConfig { X = 1000f, Y = 1000f, Radius = 100f });
            // Bounds centered on the obstacle, fully inside the 300 clearance circle (farthest corner ~212px).
            var bounds = new Rect(800f, 800f, 400f, 400f);
            SeedRng(42);

            var result = SpawnHelper.TryGetValidPointWithObstacleClearance(
                bounds, arenaConfig, clearanceRadius: 200f, avoidPoints: null, avoidRadius: 0f, margin: 50f, maxAttempts: 30);

            Assert.IsNull(result,
                "every candidate inside the obstacle clearance circle must be rejected (clearance applies)");
        }

        [Test]
        public void ClearancePath_DiffersFromRectPath_OnSameBounds()
        {
            // Obstacle (1000,1000) R=100. Rect (padding 10) covers (890..1110)^2. Clearance 200 -> circle r300.
            var obstacle = new ObstacleConfig { X = 1000f, Y = 1000f, Radius = 100f };
            var arenaConfig = MakeArenaConfig(obstacle);
            var obstacleRects = SpawnHelper.GetObstacleRects(arenaConfig, padding: 10f);

            // Discriminating bounds: centered at (1250,1000), distance ~250 from the obstacle — OUTSIDE the
            // rect (x>1110) but INSIDE the clearance circle (250<300). Every candidate here is allowed by
            // the rect path but rejected by the clearance path.
            var bounds = new Rect(1245f, 995f, 10f, 10f);

            SeedRng(42);
            var clearanceResult = SpawnHelper.TryGetValidPointWithObstacleClearance(
                bounds, arenaConfig, clearanceRadius: 200f, avoidPoints: null, avoidRadius: 0f, margin: 1f, maxAttempts: 30);
            Assert.IsNull(clearanceResult,
                "clearance path must reject candidates within the obstacle clearance circle (distance 250 < R+clearance 300)");

            SeedRng(42);
            var rectResult = SpawnHelper.TryGetValidPointInBounds(
                bounds, obstacleRects, avoidPoints: null, avoidRadius: 0f, margin: 1f, maxAttempts: 30);
            Assert.IsNotNull(rectResult,
                "rect path must ALLOW the same candidates (distance 250 is outside the rect 890..1110) — proving the two paths differ (clearance applies where rect does not)");
        }

        [Test]
        public void Orchestrator_AppliesClearanceOnPhysicsArena_UsesRectOnNonPhysics()
        {
            // One obstacle at the arena center; player null so the preferred box centers on the arena
            // (which contains the obstacle). clearanceRadius 200 -> clearance circle radius 300.
            var obstacle = new ObstacleConfig { X = 4860f, Y = 4860f, Radius = 100f };
            var arenaConfig = MakeArenaConfig(obstacle);
            var obstacleRects = SpawnHelper.GetObstacleRects(arenaConfig, padding: 10f);
            var orchestrator = new SpawningOrchestrator();

            // Physics arena (Mall): the orchestrator must apply clearance — the returned point is >= 300
            // from the obstacle (or null, but a 9720 arena has ample clear area so a point is expected).
            SeedRng(42);
            var ctxPhysics = MakeContext(arenaConfig, obstacleRects, usePhysicsObstacles: true);
            var physicsPoint = orchestrator.TryGetValidSpawnPoint(
                ctxPhysics, spreadFactor: GameConstants.PickupSpawnSpreadFactor, clearanceRadius: 200f,
                avoidPoints: new List<Vector2>(), avoidRadius: 0f, margin: 50f);
            Assert.IsNotNull(physicsPoint, "physics arena with ample clear area must find a spawn point");
            Assert.IsTrue(Vector2.Distance(physicsPoint.Value, obstacle.GetPosition()) >= 300f,
                $"physics-arena spawn must respect clearance: point {physicsPoint.Value} is within R+clearance ({obstacle.Radius + 200f}) of the obstacle");

            // Non-physics arena: the orchestrator uses the rect path (no clearance) — the returned point
            // is outside the obstacle rect (point-in-rect is the only rejection).
            SeedRng(42);
            var ctxRect = MakeContext(arenaConfig, obstacleRects, usePhysicsObstacles: false);
            var rectPoint = orchestrator.TryGetValidSpawnPoint(
                ctxRect, spreadFactor: GameConstants.PickupSpawnSpreadFactor, clearanceRadius: 200f,
                avoidPoints: new List<Vector2>(), avoidRadius: 0f, margin: 50f);
            Assert.IsNotNull(rectPoint, "non-physics arena with ample clear area must find a spawn point");
            bool insideAnyRect = false;
            foreach (var r in obstacleRects)
                if (r.Contains(rectPoint.Value)) { insideAnyRect = true; break; }
            Assert.IsFalse(insideAnyRect,
                $"non-physics-arena spawn must be outside every obstacle rect (rect path); point {rectPoint.Value}");
        }

        [Test]
        public void IsSpawnCandidateValid_ClearCandidatePasses()
        {
            var arenaConfig = MakeArenaConfig();
            var ctx = MakeContext(arenaConfig, new List<Rect>(), usePhysicsObstacles: true);
            float foodClearance = GameConstants.FoodRadius + 6f;

            bool result = SpawningOrchestrator.IsSpawnCandidateValid(
                ctx,
                new Vector2(arenaConfig.Width * 0.5f, arenaConfig.Height * 0.5f),
                clearanceRadius: foodClearance,
                arenaInset: foodClearance);

            Assert.IsTrue(result);
        }

        [Test]
        public void IsSpawnCandidateValid_PhysicsCircleUsesFoodClearance()
        {
            var obstacle = new ObstacleConfig { X = 4860f, Y = 4860f, Radius = 100f };
            var arenaConfig = MakeArenaConfig(obstacle);
            var ctx = MakeContext(arenaConfig, SpawnHelper.GetObstacleRects(arenaConfig), usePhysicsObstacles: true);
            float foodClearance = GameConstants.FoodRadius + 6f;

            bool overlapping = SpawningOrchestrator.IsSpawnCandidateValid(
                ctx,
                new Vector2(obstacle.X + obstacle.Radius + foodClearance - 1f, obstacle.Y),
                clearanceRadius: foodClearance,
                arenaInset: foodClearance);
            bool clear = SpawningOrchestrator.IsSpawnCandidateValid(
                ctx,
                new Vector2(obstacle.X + obstacle.Radius + foodClearance + 1f, obstacle.Y),
                clearanceRadius: foodClearance,
                arenaInset: foodClearance);

            Assert.IsFalse(overlapping, "A food candidate intersecting the configured obstacle circle must be rejected.");
            Assert.IsTrue(clear, "A food candidate beyond the obstacle plus food clearance must pass.");
        }

        [Test]
        public void IsSpawnCandidateValid_NonPhysicsRectUsesPaddedRect()
        {
            var obstacle = new ObstacleConfig { X = 4860f, Y = 4860f, Radius = 100f };
            var arenaConfig = MakeArenaConfig(obstacle);
            var obstacleRects = SpawnHelper.GetObstacleRects(arenaConfig, padding: 10f);
            var ctx = MakeContext(arenaConfig, obstacleRects, usePhysicsObstacles: false);
            float foodClearance = GameConstants.FoodRadius + 6f;

            bool insidePaddedRect = SpawningOrchestrator.IsSpawnCandidateValid(
                ctx,
                new Vector2(obstacle.X + obstacle.Radius + 9f, obstacle.Y),
                clearanceRadius: foodClearance,
                arenaInset: foodClearance);
            bool outsidePaddedRect = SpawningOrchestrator.IsSpawnCandidateValid(
                ctx,
                new Vector2(obstacle.X + obstacle.Radius + 11f, obstacle.Y),
                clearanceRadius: foodClearance,
                arenaInset: foodClearance);

            Assert.IsFalse(insidePaddedRect, "Non-physics arenas must reject points inside the existing padded rectangle.");
            Assert.IsTrue(outsidePaddedRect,
                "Non-physics arenas must keep the existing rectangle policy rather than applying circle clearance.");
        }

        [Test]
        public void IsSpawnCandidateValid_ArenaInsetRejectsEdge()
        {
            var arenaConfig = MakeArenaConfig();
            var ctx = MakeContext(arenaConfig, new List<Rect>(), usePhysicsObstacles: true);
            float foodClearance = GameConstants.FoodRadius + 6f;

            bool insideInset = SpawningOrchestrator.IsSpawnCandidateValid(
                ctx,
                new Vector2(foodClearance - 0.5f, arenaConfig.Height * 0.5f),
                clearanceRadius: foodClearance,
                arenaInset: foodClearance);
            bool onInset = SpawningOrchestrator.IsSpawnCandidateValid(
                ctx,
                new Vector2(foodClearance, arenaConfig.Height * 0.5f),
                clearanceRadius: foodClearance,
                arenaInset: foodClearance);

            Assert.IsFalse(insideInset);
            Assert.IsTrue(onInset, "A candidate exactly on the inset boundary remains inside the valid arena.");
        }

        [Test]
        public void IsSpawnCandidateValid_SameInputsDoNotConsumeRng()
        {
            var arenaConfig = MakeArenaConfig();
            var ctx = MakeContext(arenaConfig, new List<Rect>(), usePhysicsObstacles: true);
            var candidate = new Vector2(4860f, 4860f);
            float foodClearance = GameConstants.FoodRadius + 6f;

            SeedRng(90210);
            double expectedNextDraw = DemoRng.Shared.NextDouble();

            SeedRng(90210);
            bool first = SpawningOrchestrator.IsSpawnCandidateValid(
                ctx, candidate, clearanceRadius: foodClearance, arenaInset: foodClearance);
            bool second = SpawningOrchestrator.IsSpawnCandidateValid(
                ctx, candidate, clearanceRadius: foodClearance, arenaInset: foodClearance);
            double actualNextDraw = DemoRng.Shared.NextDouble();

            Assert.AreEqual(first, second);
            Assert.IsTrue(first);
            Assert.AreEqual(expectedNextDraw, actualNextDraw,
                "Candidate validation is a pure geometry query and must not advance gameplay RNG.");
        }

        // ==================== helpers ====================

        private static ArenaConfig MakeArenaConfig(params ObstacleConfig[] obstacles)
        {
            var list = new List<ObstacleConfig>(obstacles);
            return new ArenaConfig
            {
                Id = ArenaId.Mall,
                Width = 9720f,
                Height = 9720f,
                ObstacleConfigs = list,
            };
        }

        private static GameContext MakeContext(ArenaConfig arenaConfig, List<Rect> obstacleRects, bool usePhysicsObstacles)
        {
            return new GameContext
            {
                PlayerHerd = null, // preferred box centers on the arena (which contains the obstacle)
                UsePhysicsObstacles = usePhysicsObstacles,
                ObstacleRects = obstacleRects,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ArenaConfig = arenaConfig,
                },
            };
        }

        private static void SeedRng(int seed)
        {
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.Reset();
            DemoRng.Initialize(seed);
        }
    }
}
