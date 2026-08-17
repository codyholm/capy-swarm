namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class ObstacleContactTests
    {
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
            DemoReport.Enable(null);
        }

        [Test]
        public void SustainedObstacleContact_ReDamagesAfterCooldown()
        {
            var ctx = BuildPhysicsContext(out HerdView herd, followerCount: 7);
            var collisions = new CollisionsOrchestrator();
            var obstacle = CreateObstacleColliderAt(Vector3.zero);

            int size0 = herd.TotalSize; // 8 (hero + 7)

            // Tick 1 (t=1.0): first sustained-contact "Stay" frame — past the (0-0)>=cooldown false edge
            // at round start, so damage applies and stamps LastObstacleHitTime.
            ctx.State.ElapsedTime = 1.0f;
            collisions.OnPlayerObstacleBumped(ctx, obstacle);
            Assert.AreEqual(size0 - GameConstants.ObstacleCollisionPenalty, herd.TotalSize,
                "first sustained-contact tick damages (shrinks by ObstacleCollisionPenalty)");

            // Tick 2 (t=1.5): within the 1s cooldown — a held-against-obstacle Stay frame must NOT re-damage.
            ctx.State.ElapsedTime = 1.5f;
            collisions.OnPlayerObstacleBumped(ctx, obstacle);
            Assert.AreEqual(size0 - GameConstants.ObstacleCollisionPenalty, herd.TotalSize,
                "Stay tick within ObstacleHitCooldown deals NO damage (cooldown rate-limits sustained contact)");

            ctx.State.ElapsedTime = 2.5f;
            collisions.OnPlayerObstacleBumped(ctx, obstacle);
            Assert.AreEqual(size0 - 2 * GameConstants.ObstacleCollisionPenalty, herd.TotalSize,
                "Sustained contact must damage again after ObstacleHitCooldown.");
        }

        [Test]
        public void ObstacleContact_WhenLastLifeIsLost_EmitsLifeLostBalanceEvent()
        {
            var ctx = BuildPhysicsContext(out HerdView herd, followerCount: 0);
            var collisions = new CollisionsOrchestrator();
            var obstacle = CreateObstacleColliderAt(Vector3.zero);
            ctx.State.ElapsedTime = 1f;
            DemoReport.Enable("memory://obstacle-balance.json");
            DemoReport.Begin("mall", "endless", seed: 1, runSeconds: 12);

            collisions.OnPlayerObstacleBumped(ctx, obstacle);

            var events = GetBalanceEvents();
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual("life_lost", events[0]["event"]);
            Assert.AreEqual("obstacle", events[0]["cause"]);
            Assert.AreEqual(2, events[0]["remaining_lives"]);
        }

        [Test]
        public void FatalPhysicsObstacle_DefersRoundFinalizationToFrameLoop()
        {
            var ctx = BuildPhysicsContext(out _, followerCount: 0);
            var collisions = new CollisionsOrchestrator();
            var obstacle = CreateObstacleColliderAt(Vector3.zero);
            bool collisionCallbackEndedRound = false;
            collisions.EndRound = _ => collisionCallbackEndedRound = true;
            ctx.State.LivesRemaining = 1;
            ctx.State.ElapsedTime = 1f;

            collisions.OnPlayerObstacleBumped(ctx, obstacle);

            Assert.AreEqual(0, ctx.State.LivesRemaining);
            Assert.IsFalse(collisionCallbackEndedRound,
                "a Rigidbody2D callback must not execute round-finalization side effects");
            Assert.IsFalse(ctx.State.IsGameOver);

            new RoundFlowOrchestrator().CheckGameConditions(ctx);

            Assert.IsTrue(ctx.State.IsGameOver,
                "frame step 6 must finalize the zero-life state on the next fixed update");
        }

        // ==================== helpers ====================

        private GameContext BuildPhysicsContext(out HerdView herd, int followerCount)
        {
            herd = BuildHerd(followerCount);
            var ctx = new GameContext
            {
                PlayerHerd = herd,
                UsePhysicsObstacles = true,
                BoundsUnits = ArenaDefinition.DefaultWorldBoundsUnits,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ElapsedTime = 0f,
                    LivesRemaining = 3,
                    MaxHerdSize = 1 + followerCount,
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

        private HerdView BuildHerd(int followerCount)
        {
            var go = new GameObject("PlayerHerd");
            _spawned.Add(go);
            var view = go.AddComponent<HerdView>();
            view.SetDirection(new Vector2(1f, 0f)); // forces EnsureInitialized
            view.State.SetFootprints(64f, 64f);    // player capybara raw footprint
            view.SetLeaderPosition(new Vector2(4860f, 4860f)); // arena center (matches the obstacle)
            view.Grow(followerCount);
            return view;
        }

        private Collider2D CreateObstacleColliderAt(Vector3 worldPos)
        {
            var go = new GameObject("Obstacle");
            _spawned.Add(go);
            go.transform.position = worldPos; // world (0,0,0) -> UnitsToPx -> arena center (4860,4860)
            return go.AddComponent<CircleCollider2D>();
        }

        private static List<Dictionary<string, object>> GetBalanceEvents()
        {
            FieldInfo field = typeof(DemoReport).GetField(
                "_balanceEvents", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }
    }
}
