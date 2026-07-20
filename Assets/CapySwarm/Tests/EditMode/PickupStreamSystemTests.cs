namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Text;
    using System.Text.Json;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;
    using Object = UnityEngine.Object;

    [TestFixture]
    public sealed class PickupStreamSystemTests
    {
        private const string PrefabDir = "Assets/CapySwarm/Content/Prefabs/Pickups";

        private GameObject _poolGo;
        private GameObject _herdGo;
        private PickupPool _pool;
        private SpawningOrchestrator _orchestrator;

        [SetUp]
        public void SetUp()
        {
            _poolGo = new GameObject("PickupStreamSystemPool");
            _pool = _poolGo.AddComponent<PickupPool>();
            _pool.Configure(
                LoadPrefab(PickupType.Food),
                LoadPrefab(PickupType.Coin),
                LoadPrefab(PickupType.Shield),
                LoadPrefab(PickupType.Energy));
            _orchestrator = new SpawningOrchestrator();
            CapyTestLog.Disable();
            DemoReport.Enable(null);
        }

        [TearDown]
        public void TearDown()
        {
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            DemoReport.Enable(null);
            if (_herdGo != null)
                Object.DestroyImmediate(_herdGo);
            if (_poolGo != null)
                Object.DestroyImmediate(_poolGo);
        }

        [TestCase(PickupStreamId.Food, GameMode.Arcade, true, 3, 1f, 1)]
        [TestCase(PickupStreamId.Food, GameMode.Endless, true, 3, 1f, 1)]
        [TestCase(PickupStreamId.AmbientCoin, GameMode.Arcade, true, 100, 4f, 2)]
        [TestCase(PickupStreamId.AmbientCoin, GameMode.Endless, true, 100, 4f, 2)]
        [TestCase(PickupStreamId.Shield, GameMode.Arcade, true, 3, 20f, 1)]
        [TestCase(PickupStreamId.Shield, GameMode.Endless, true, 3, 20f, 1)]
        [TestCase(PickupStreamId.Energy, GameMode.Arcade, false, 8, 8f, 1)]
        [TestCase(PickupStreamId.Energy, GameMode.Endless, true, 8, 8f, 1)]
        public void Definitions_MatchModeCapCadenceAndRequest(
            PickupStreamId stream,
            GameMode mode,
            bool enabled,
            int cap,
            float cadence,
            int requestCount)
        {
            GameContext ctx = CreateContext(mode, foodCap: 3, withPlayer: false);

            PickupStreamDefinition definition = SpawningOrchestrator.CreateDefinition(ctx, stream);

            Assert.AreEqual(enabled, definition.Enabled);
            Assert.AreEqual(cap, definition.Cap);
            Assert.AreEqual(cadence, definition.CadenceSeconds);
            Assert.AreEqual(requestCount, definition.RequestCount);
            Assert.AreEqual(PickupSource.Ambient, definition.MemberSource);
            Assert.AreEqual(GameConstants.AmbientReplacementMinimumAgeSeconds, definition.MinimumAgeSeconds);
            Assert.AreEqual(GameConstants.AmbientReplacementProtectedRangePx, definition.ProtectedRangePx);
        }

        [Test]
        public void EnergyDefinition_TracksExistingEightToThreeSecondRamp()
        {
            GameContext ctx = CreateContext(GameMode.Endless, withPlayer: false);

            ctx.State.EnergySpawnRateLevel = 3;
            Assert.AreEqual(6.5f, SpawningOrchestrator.CreateDefinition(
                ctx, PickupStreamId.Energy).CadenceSeconds);

            ctx.State.EnergySpawnRateLevel = 99;
            Assert.AreEqual(3f, SpawningOrchestrator.CreateDefinition(
                ctx, PickupStreamId.Energy).CadenceSeconds);
        }

        [Test]
        public void EnergyStream_DisabledInArcadeProducesNoOpportunity()
        {
            GameContext ctx = CreateContext(GameMode.Arcade, withPlayer: false);

            _orchestrator.UpdateSpawning(ctx, 100f);

            Assert.AreEqual(0, _pool.ActiveCount(PickupType.Energy, PickupSource.Ambient));
            Assert.AreEqual(0, ctx.PickupStreams.GetPending(PickupStreamId.Energy));
        }

        [TestCase(PickupStreamId.Food, GameMode.Arcade, 1)]
        [TestCase(PickupStreamId.AmbientCoin, GameMode.Arcade, 2)]
        [TestCase(PickupStreamId.Shield, GameMode.Arcade, 1)]
        [TestCase(PickupStreamId.Energy, GameMode.Endless, 1)]
        public void DueUnderCap_SpawnsConfiguredQuantity(
            PickupStreamId stream,
            GameMode mode,
            int expected)
        {
            GameContext ctx = CreateContext(mode, withPlayer: false);
            PickupStreamDefinition definition = ctx.GetPickupStreamDefinition(stream);

            _orchestrator.UpdateSpawning(ctx, definition.CadenceSeconds);

            Assert.AreEqual(expected, _pool.ActiveCount(
                definition.MemberType, PickupSource.Ambient));
            Assert.AreEqual(0, ctx.PickupStreams.GetPending(stream));
        }

        [Test]
        public void InitialFood_IsOrdinaryAmbientStreamMembership()
        {
            GameContext ctx = CreateContext(GameMode.Arcade, foodCap: 3, withPlayer: false);

            _orchestrator.SpawnInitialFood(ctx);

            Assert.AreEqual(3, _pool.ActiveCount(PickupType.Food, PickupSource.Ambient));
            Assert.AreEqual(3, _pool.ActiveCount(PickupType.Food));
        }

        [TestCase(PickupStreamId.Food, GameMode.Arcade)]
        [TestCase(PickupStreamId.AmbientCoin, GameMode.Arcade)]
        [TestCase(PickupStreamId.Shield, GameMode.Arcade)]
        [TestCase(PickupStreamId.Energy, GameMode.Endless)]
        public void BeforeDue_DoesNotSpawnTargetStream(PickupStreamId stream, GameMode mode)
        {
            GameContext ctx = CreateContext(mode, withPlayer: false);
            PickupStreamDefinition definition = ctx.GetPickupStreamDefinition(stream);

            _orchestrator.UpdateSpawning(ctx, definition.CadenceSeconds - 0.01f);

            Assert.AreEqual(0, _pool.ActiveCount(
                definition.MemberType, PickupSource.Ambient));
        }

        [TestCase(PickupStreamId.Food, GameMode.Arcade)]
        [TestCase(PickupStreamId.AmbientCoin, GameMode.Arcade)]
        [TestCase(PickupStreamId.Shield, GameMode.Arcade)]
        [TestCase(PickupStreamId.Energy, GameMode.Endless)]
        public void DueAtCap_ReplacesOldDistantMember(PickupStreamId stream, GameMode mode)
        {
            GameContext ctx = CreateContext(mode);
            PickupStreamDefinition definition = ctx.GetPickupStreamDefinition(stream);
            Pickup farthest = FillStreamToCap(ctx, definition, includeEligible: true);

            _orchestrator.UpdateSpawning(ctx, definition.CadenceSeconds);

            Assert.AreEqual(definition.Cap, _pool.ActiveCount(
                definition.MemberType, PickupSource.Ambient));
            Assert.AreEqual(0f, farthest.AgeSeconds, 0.0001f);
            int expectedPending = definition.RequestCount - 1;
            Assert.AreEqual(expectedPending, ctx.PickupStreams.GetPending(stream));
        }

        [Test]
        public void ShieldAtThreeCap_ReplacesDistinctEligibleMemberAndPreservesProtectedMember()
        {
            GameContext ctx = CreateContext(GameMode.Endless);
            PickupStreamDefinition shield = ctx.GetPickupStreamDefinition(PickupStreamId.Shield);
            Pickup protectedRecent = AcquireAmbient(
                PickupType.Shield, new Vector2(300f, 0f), 0f);
            Pickup eligible = AcquireAmbient(
                PickupType.Shield, new Vector2(2400f, 0f),
                GameConstants.AmbientReplacementMinimumAgeSeconds);
            Pickup filler = AcquireAmbient(
                PickupType.Shield, new Vector2(500f, 0f),
                GameConstants.AmbientReplacementMinimumAgeSeconds);

            _orchestrator.UpdateSpawning(ctx, shield.CadenceSeconds);

            Assert.AreEqual(3, _pool.ActiveCount(PickupType.Shield, PickupSource.Ambient));
            Assert.IsTrue(_pool.IsActive(protectedRecent));
            Assert.AreEqual(shield.CadenceSeconds, protectedRecent.AgeSeconds);
            Assert.IsTrue(_pool.IsActive(filler));
            Assert.AreEqual(
                GameConstants.AmbientReplacementMinimumAgeSeconds + shield.CadenceSeconds,
                filler.AgeSeconds);
            Assert.IsTrue(_pool.IsActive(eligible));
            Assert.AreEqual(0f, eligible.AgeSeconds,
                "the far eligible Shield should be the pooled instance replaced by the shared policy");
        }

        [Test]
        public void Replacement_UsesStableActiveOrderAtEqualDistanceAndProtectsExactBoundary()
        {
            GameContext ctx = CreateContext(GameMode.Arcade, foodCap: 3);
            Pickup boundary = AcquireAmbient(
                PickupType.Food,
                new Vector2(GameConstants.AmbientReplacementProtectedRangePx, 0f),
                GameConstants.AmbientReplacementMinimumAgeSeconds - 1f);
            Pickup firstTie = AcquireAmbient(
                PickupType.Food, new Vector2(2000f, 0f),
                GameConstants.AmbientReplacementMinimumAgeSeconds - 1f);
            Pickup secondTie = AcquireAmbient(
                PickupType.Food, new Vector2(-2000f, 0f),
                GameConstants.AmbientReplacementMinimumAgeSeconds - 1f);

            _orchestrator.UpdateSpawning(ctx, 1f);

            Assert.AreEqual(15f, boundary.AgeSeconds);
            Assert.AreEqual(0f, firstTie.AgeSeconds);
            Assert.AreEqual(15f, secondTie.AgeSeconds);
        }

        [Test]
        public void AmbientCoinReplacement_ExcludesMoreDistantBattleReward()
        {
            GameContext ctx = CreateContext(GameMode.Arcade);
            PickupStreamDefinition coin = ctx.GetPickupStreamDefinition(PickupStreamId.AmbientCoin);
            Pickup ambient = FillStreamToCap(ctx, coin, includeEligible: true);
            Pickup reward = _pool.Acquire(
                PickupType.Coin, PickupSource.BattleReward, new Vector2(4000f, 0f));
            reward.AgeSeconds = 30f;

            _orchestrator.UpdateSpawning(ctx, coin.CadenceSeconds);

            Assert.IsTrue(_pool.IsActive(reward));
            Assert.Greater(reward.AgeSeconds, 30f);
            Assert.AreEqual(0f, ambient.AgeSeconds);
            Assert.AreEqual(coin.Cap, _pool.ActiveCount(PickupType.Coin, PickupSource.Ambient));
            Assert.AreEqual(1, _pool.ActiveCount(PickupType.Coin, PickupSource.BattleReward));
        }

        [Test]
        public void FoodReplacement_DoesNotMutateOtherAmbientStreams()
        {
            GameContext ctx = CreateContext(GameMode.Arcade, foodCap: 1);
            Pickup food = AcquireAmbient(PickupType.Food, new Vector2(2000f, 0f), 15f);
            Pickup coin = AcquireAmbient(PickupType.Coin, new Vector2(100f, 100f), 7f);
            Pickup shield = AcquireAmbient(PickupType.Shield, new Vector2(100f, 100f), 7f);
            Pickup energy = AcquireAmbient(PickupType.Energy, new Vector2(100f, 100f), 7f);

            _orchestrator.UpdateSpawning(ctx, 1f);

            Assert.AreEqual(0f, food.AgeSeconds);
            Assert.IsTrue(_pool.IsActive(coin));
            Assert.IsTrue(_pool.IsActive(shield));
            Assert.IsTrue(_pool.IsActive(energy));
            Assert.AreEqual(8f, coin.AgeSeconds);
            Assert.AreEqual(8f, shield.AgeSeconds);
            Assert.AreEqual(8f, energy.AgeSeconds);
        }

        [Test]
        public void CappedStreamWithoutPlayer_LeavesPendingAndDoesNotScan()
        {
            GameContext ctx = CreateContext(GameMode.Arcade, foodCap: 1, withPlayer: false);
            PickupStreamDefinition food = ctx.GetPickupStreamDefinition(PickupStreamId.Food);
            FillStreamToCap(ctx, food, includeEligible: true);

            _orchestrator.UpdateSpawning(ctx, food.CadenceSeconds);

            Assert.AreEqual(1, ctx.PickupStreams.GetPending(PickupStreamId.Food));
            Assert.AreEqual(0, ctx.ReplacementPolicyInvocationCount);
        }

        [Test]
        public void FailedPlacement_RetriesOnlyAtNextCadenceBoundary()
        {
            GameContext ctx = CreateContext(
                GameMode.Arcade, foodCap: 1, width: 0f, height: 0f);

            _orchestrator.UpdateSpawning(ctx, 1f);
            Assert.AreEqual(1, ctx.PickupStreams.GetPending(PickupStreamId.Food));
            Assert.AreEqual(0, ctx.ReplacementPolicyInvocationCount,
                "A failed under-cap placement must not receive a replacement attempt in the same cadence.");

            ctx.State.ArenaConfig.Width = 5000f;
            ctx.State.ArenaConfig.Height = 5000f;
            _orchestrator.UpdateSpawning(ctx, 0.5f);
            Assert.AreEqual(0, _pool.ActiveCount(PickupType.Food, PickupSource.Ambient));

            _orchestrator.UpdateSpawning(ctx, 0.5f);
            Assert.AreEqual(1, _pool.ActiveCount(PickupType.Food, PickupSource.Ambient));
            Assert.AreEqual(0, ctx.PickupStreams.GetPending(PickupStreamId.Food));
        }

        [Test]
        public void CappedFailedPlacement_DoesNotReleaseCandidate()
        {
            GameContext ctx = CreateContext(
                GameMode.Arcade, foodCap: 1, width: 0f, height: 0f);
            Pickup food = AcquireAmbient(PickupType.Food, new Vector2(2000f, 0f), 15f);

            _orchestrator.UpdateSpawning(ctx, 1f);

            Assert.IsTrue(_pool.IsActive(food));
            Assert.AreEqual(16f, food.AgeSeconds);
            Assert.AreEqual(1, ctx.PickupStreams.GetPending(PickupStreamId.Food));
        }

        [Test]
        public void InactiveCandidate_CannotCommitReplacement()
        {
            GameContext ctx = CreateContext(GameMode.Arcade, foodCap: 1);
            Pickup food = AcquireAmbient(PickupType.Food, new Vector2(2000f, 0f), 20f);
            _pool.Release(food);

            bool committed = SpawningOrchestrator.TryCommitReplacement(
                ctx,
                ctx.GetPickupStreamDefinition(PickupStreamId.Food),
                food,
                new Vector2(100f, 100f));

            Assert.IsFalse(committed);
            Assert.AreEqual(0, _pool.ActiveCount(PickupType.Food, PickupSource.Ambient));
        }

        [Test]
        public void AmbientCoinOpportunity_UsesCapacityThenReplacementAndCommitsBothUnits()
        {
            GameContext ctx = CreateContext(GameMode.Arcade);
            PickupStreamDefinition coin = ctx.GetPickupStreamDefinition(PickupStreamId.AmbientCoin);
            Pickup eligible = null;
            for (int i = 0; i < coin.Cap - 1; i++)
            {
                Pickup pickup = AcquireAmbient(PickupType.Coin, new Vector2(100f, 100f), 20f);
                if (i == 0)
                {
                    pickup.AgeSeconds = 20f;
                    SetPickupPositionByReacquiring(pickup, new Vector2(2000f, 0f), 20f);
                    eligible = pickup;
                }
            }

            _orchestrator.UpdateSpawning(ctx, coin.CadenceSeconds);

            Assert.AreEqual(coin.Cap, _pool.ActiveCount(PickupType.Coin, PickupSource.Ambient));
            Assert.AreEqual(0, ctx.PickupStreams.GetPending(PickupStreamId.AmbientCoin));
            Assert.AreEqual(0f, eligible.AgeSeconds);
            Assert.AreEqual(1, ctx.ReplacementPolicyInvocationCount,
                "After the first requested unit fills capacity, the second uses one replacement pass.");
        }

        [Test]
        public void PendingFrames_DoNotScanAndNextBoundaryCoalescesAtRequestCount()
        {
            GameContext ctx = CreateContext(GameMode.Arcade);
            PickupStreamDefinition coin = ctx.GetPickupStreamDefinition(PickupStreamId.AmbientCoin);
            FillStreamToCap(ctx, coin, includeEligible: false);

            _orchestrator.UpdateSpawning(ctx, 4f);
            Assert.AreEqual(2, ctx.PickupStreams.GetPending(PickupStreamId.AmbientCoin));
            Assert.AreEqual(1, ctx.ReplacementPolicyInvocationCount);

            _orchestrator.UpdateSpawning(ctx, 2f);
            Assert.AreEqual(1, ctx.ReplacementPolicyInvocationCount);

            _orchestrator.UpdateSpawning(ctx, 2f);
            Assert.AreEqual(2, ctx.PickupStreams.GetPending(PickupStreamId.AmbientCoin));
            Assert.AreEqual(2, ctx.ReplacementPolicyInvocationCount);
        }

        [Test]
        public void CoalescedAmbientAttempt_ReconcilesNormalReplacementAndPendingUnits()
        {
            GameContext ctx = CreateContext(GameMode.Arcade);
            PickupStreamDefinition coin = ctx.GetPickupStreamDefinition(PickupStreamId.AmbientCoin);
            FillStreamToCap(ctx, coin, includeEligible: false);
            DemoReport.Enable("memory://pickup_stream_report.json");
            DemoReport.Begin("mall", "arcade", 42, 8);

            _orchestrator.UpdateSpawning(ctx, coin.CadenceSeconds);
            Pickup candidate = _pool.Active[0];
            SetPickupPositionByReacquiring(candidate, new Vector2(2000f, 0f), 20f);
            _orchestrator.UpdateSpawning(ctx, coin.CadenceSeconds);

            Dictionary<string, object> attempt = FindPickupEvent(
                "pickup_stream_attempt", "ambient_coin", occurrence: 1);
            int attempted = (int)attempt["attempted"];
            int normalSpawned = (int)attempt["normal_spawned"];
            int replaced = (int)attempt["replaced"];
            int pendingAfter = (int)attempt["pending_after"];
            Assert.AreEqual(2, (int)attempt["pending_before"]);
            Assert.AreEqual(2, (int)attempt["new_request"]);
            Assert.AreEqual(2, attempted);
            Assert.AreEqual(0, normalSpawned);
            Assert.AreEqual(1, replaced);
            Assert.AreEqual(1, pendingAfter);
            Assert.AreEqual(attempted, normalSpawned + replaced + pendingAfter);
            Assert.AreEqual("none", attempt["normal_positions"]);
            Assert.AreNotEqual("none", attempt["replacement_positions"]);
        }

        [Test]
        public void RewardBatch_CrossingHardCapEmitsReconciledBatchOnce()
        {
            GameContext ctx = CreateContext(GameMode.Endless, withPlayer: false);
            for (int i = 0; i < GameConstants.RewardCoinHardCap - 2; i++)
            {
                Pickup reward = _pool.Acquire(
                    PickupType.Coin, PickupSource.BattleReward, new Vector2(i, 0f));
                reward.AgeSeconds = i;
            }
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.SeedAction = _ => { };
            DemoRng.Initialize(42);
            DemoReport.Enable("memory://pickup_reward_report.json");
            DemoReport.Begin("mall", "endless", 42, 1);

            RewardBatchOutcome outcome = SpawningOrchestrator.SpawnBattleRewardCoins(
                ctx, new Vector2(500f, 700f), 5);

            List<Dictionary<string, object>> events = GetPickupEvents();
            Assert.AreEqual(1, events.Count);
            Dictionary<string, object> batch = events[0];
            Assert.AreEqual("pickup_reward_batch", batch["event"]);
            Assert.AreEqual(5, batch["requested"]);
            Assert.AreEqual(5, batch["spawned"]);
            Assert.AreEqual(3, batch["overflow_forfeited"]);
            Assert.AreEqual(GameConstants.RewardCoinHardCap - 2, batch["active_before"]);
            Assert.AreEqual(GameConstants.RewardCoinHardCap, batch["active_after"]);
            Assert.AreEqual(outcome.Requested, outcome.Spawned);
            Assert.AreEqual(
                outcome.ActiveBefore + outcome.Spawned - outcome.OverflowForfeited,
                outcome.ActiveAfter);
        }

        [Test]
        public void LifecycleEvents_PreserveReleaseOrderAndPreReleaseProvenance()
        {
            GameContext ctx = CreateContext(GameMode.Endless, withPlayer: false);
            ctx.DemoFrameCount = 60;
            ctx.State.ElapsedTime = 1f;
            Pickup ambient = _pool.Acquire(
                PickupType.Food, PickupSource.Ambient, new Vector2(10f, 20f));
            Pickup reward = _pool.Acquire(
                PickupType.Coin, PickupSource.BattleReward, new Vector2(30f, 40f));
            DemoReport.Enable("memory://pickup_lifecycle_report.json");
            DemoReport.Begin("mall", "endless", 42, 1);

            SpawningOrchestrator.EmitLifecycleRelease(ctx, ambient, "collected");
            SpawningOrchestrator.EmitLifecycleRelease(ctx, reward, "expired");

            List<Dictionary<string, object>> events = GetPickupEvents();
            Assert.AreEqual(2, events.Count);
            Assert.AreEqual("collected", events[0]["action"]);
            Assert.AreEqual("food", events[0]["type"]);
            Assert.AreEqual("ambient", events[0]["source"]);
            Assert.AreEqual(1, events[0]["source_active_before"]);
            Assert.AreEqual(0, events[0]["source_active_after"]);
            Assert.AreEqual(2, events[0]["total_active_before"]);
            Assert.AreEqual(1, events[0]["total_active_after"]);
            Assert.AreEqual(10f, events[0]["position_x"]);
            Assert.AreEqual("expired", events[1]["action"]);
            Assert.AreEqual("coin", events[1]["type"]);
            Assert.AreEqual("battle_reward", events[1]["source"]);
            Assert.AreEqual(1, events[1]["source_active_before"]);
            Assert.AreEqual(0, events[1]["source_active_after"]);
            Assert.AreEqual(30f, events[1]["position_x"]);
        }

        [Test]
        public void PickupProofSetup_StagesDerivedCountsAndThreeDistinctShieldRoles()
        {
            GameContext ctx = CreateContext(GameMode.Endless, foodCap: 4, foodRate: 4f);
            ctx.DemoRunSeconds = 24;
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.SeedAction = _ => { };
            DemoRng.Initialize(42);
            DemoReport.Enable("memory://pickup_proof_setup.json");
            DemoReport.Begin("mall", "endless", 42, 24);
            _orchestrator.SpawnInitialFood(ctx);

            _orchestrator.StagePickupStreamProof(ctx);

            Assert.AreEqual(4, ctx.ActiveCount(PickupType.Food, PickupSource.Ambient));
            Assert.AreEqual(99, ctx.ActiveCount(PickupType.Coin, PickupSource.Ambient));
            Assert.AreEqual(3, ctx.ActiveCount(PickupType.Shield, PickupSource.Ambient));
            Assert.AreEqual(8, ctx.ActiveCount(PickupType.Energy, PickupSource.Ambient));
            Assert.AreEqual(200, ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward));
            Assert.AreEqual(314, _pool.Active.Count);
            Assert.AreEqual(0, DemoReport.FailureCount);
            Pickup stagedFoodCandidate = null;
            for (int i = 0; i < _pool.Active.Count; i++)
            {
                Pickup pickup = _pool.Active[i];
                if (pickup.Type == PickupType.Food &&
                    Mathf.Approximately(pickup.AgeSeconds, 13.9f))
                {
                    stagedFoodCandidate = pickup;
                    break;
                }
            }

            List<Dictionary<string, object>> events = GetPickupEvents();
            Dictionary<string, object> setup = null;
            Dictionary<string, object> eligibleFood = null;
            Dictionary<string, object> stableReward = null;
            int shieldMembers = 0;
            for (int i = 0; i < events.Count; i++)
            {
                Dictionary<string, object> entry = events[i];
                if (Equals(entry["event"], "pickup_proof_setup"))
                    setup = entry;
                if (Equals(entry["event"], "pickup_proof_member") &&
                    Equals(entry["stream"], "food") &&
                    Equals(entry["role"], "eligible"))
                {
                    eligibleFood = entry;
                }
                if (Equals(entry["event"], "pickup_proof_member") &&
                    Equals(entry["stream"], "shield"))
                {
                    shieldMembers++;
                }
                if (Equals(entry["event"], "pickup_proof_member") &&
                    Equals(entry["stream"], "reward") &&
                    Equals(entry["role"], "stable"))
                {
                    stableReward = entry;
                }
            }

            Assert.IsNotNull(setup);
            Assert.AreEqual(315, setup["computed_bound"]);
            Assert.AreEqual(314, setup["prefill_total"]);
            Assert.AreEqual(3, setup["shield_cap"]);
            Assert.AreEqual(114, setup["accounting_start_total"]);
            Assert.AreEqual(114, setup["ambient_start_total"]);
            Assert.AreEqual(0, setup["reward_start_total"]);
            Assert.AreEqual(true, setup["setup_ok"]);
            Assert.AreEqual(3, shieldMembers);
            Assert.IsNotNull(eligibleFood);
            Assert.IsNotNull(stableReward);
            Assert.AreEqual(13.9f, eligibleFood["age_at_setup"]);
            Assert.AreEqual(1.1f, eligibleFood["eligible_at_seconds"]);
            Assert.AreEqual(ctx.PickupProofRewardAcquisitionId, stableReward["acquisition_id"]);
            Assert.IsTrue(_pool.TryGetActiveAcquisition(
                ctx.PickupProofRewardAcquisitionId, out Pickup rewardSubject));
            Assert.AreEqual(PickupSource.BattleReward, rewardSubject.Source);
            Assert.AreEqual(ctx.PickupProofRewardPosition, rewardSubject.PositionPx);

            Assert.IsNotNull(stagedFoodCandidate);
            _orchestrator.UpdateSpawning(ctx, 1f);
            Assert.IsTrue(_pool.IsActive(stagedFoodCandidate));
            Assert.AreEqual(14.9f, stagedFoodCandidate.AgeSeconds, 0.0001f);
            Assert.AreEqual(1, ctx.PickupStreams.GetPending(PickupStreamId.Food));

            _orchestrator.UpdateSpawning(ctx, 0.25f);
            Assert.IsTrue(_pool.IsActive(stagedFoodCandidate));
            Assert.AreEqual(0f, stagedFoodCandidate.AgeSeconds);
            Assert.AreEqual(0, ctx.PickupStreams.GetPending(PickupStreamId.Food));

            Dictionary<string, object> foodObservation = FindPickupEvent(
                "pickup_proof_observation", "food", 0);
            Assert.AreEqual(eligibleFood["acquisition_id"],
                foodObservation["replacement_origin_acquisition_id"]);
            Assert.AreNotEqual(eligibleFood["acquisition_id"],
                foodObservation["replacement_acquisition_id"]);
            Assert.AreEqual(false, foodObservation["eligible_active"]);
            Assert.AreEqual(true, foodObservation["protected_active"]);
        }

        [Test]
        public void PickupProofCrossSeed_ProductionSequenceChangesOnlySeededPositions()
        {
            string first = RunControlledPickupProofSequence(42);
            string second = RunControlledPickupProofSequence(43);

            Assert.AreNotEqual(first, second,
                "different placement seeds must change at least one production-emitted position");
            Assert.AreEqual(NormalizeProofPositions(first), NormalizeProofPositions(second),
                "with scripted state held constant, event order and accounting must be seed-invariant");
        }

        [Test]
        public void ConfigurePickupStreams_ClearsPickupProofExpectationsForNextRound()
        {
            GameContext ctx = CreateContext(GameMode.Endless, foodCap: 4, foodRate: 4f);
            ctx.DemoRunSeconds = 24;
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.SeedAction = _ => { };
            DemoRng.Initialize(42);
            DemoReport.Enable("memory://pickup_proof_reset.json");
            DemoReport.Begin("mall", "endless", 42, 24);
            _orchestrator.SpawnInitialFood(ctx);
            _orchestrator.StagePickupStreamProof(ctx);
            Assert.IsTrue(ctx.PickupProofEnabled);

            ctx.ConfigurePickupStreams();

            Assert.IsFalse(ctx.PickupProofEnabled);
            Assert.AreEqual(0, ctx.PickupProofRewardAcquisitionId);
            Assert.AreEqual(Vector2.zero, ctx.PickupProofRewardPosition);
            for (int i = 0; i < ctx.PickupProofExpectations.Length; i++)
                Assert.IsFalse(ctx.PickupProofExpectations[i].Enabled);
        }

        [Test]
        public void PickupAging_AppliesToEveryTypeAndSource()
        {
            GameContext ctx = CreateContext(GameMode.Arcade, withPlayer: false);
            Pickup food = AcquireAmbient(PickupType.Food, Vector2.zero, 1f);
            Pickup coin = _pool.Acquire(PickupType.Coin, PickupSource.BattleReward, Vector2.zero);
            Pickup shield = AcquireAmbient(PickupType.Shield, Vector2.zero, 1f);
            Pickup energy = AcquireAmbient(PickupType.Energy, Vector2.zero, 1f);

            _orchestrator.UpdateSpawning(ctx, 0.5f);

            Assert.AreEqual(1.5f, food.AgeSeconds);
            Assert.AreEqual(0.5f, coin.AgeSeconds);
            Assert.AreEqual(1.5f, shield.AgeSeconds);
            Assert.AreEqual(1.5f, energy.AgeSeconds);
        }

        [Test]
        public void PreparePickupScratch_UsesRealBoundAndOnlyEnlarges()
        {
            GameContext ctx = CreateContext(GameMode.Endless, foodCap: 60, withPlayer: false);

            ctx.PreparePickupScratch(60, 100, 3, 8, 200);

            Assert.GreaterOrEqual(ctx.ActiveScratch.Capacity, 300);
            Assert.GreaterOrEqual(ctx.BotFoodScratch.Capacity, 60);
            Assert.GreaterOrEqual(ctx.PickupCandidateScratch.Capacity, 371);
            Assert.GreaterOrEqual(ctx.SelectedPickupReferences.Capacity, 2);
            Assert.AreEqual(371, ctx.PreparedPickupTotalBound);

            ctx.PreparePickupScratch(20, 10, 1, 3, 20);
            Assert.AreEqual(371, ctx.PreparedPickupTotalBound);
            Assert.GreaterOrEqual(ctx.PickupCandidateScratch.Capacity, 371);
        }

        [Test]
        public void PreparedOperations_AllocateNoManagedMemory()
        {
            GameRng.PrepareForRound();
            _pool.PrepareForRound(60, 100, 3, 8, 200);

            GameContext warmSpawn = CreateContext(GameMode.Arcade, foodCap: 1);
            _orchestrator.UpdateSpawning(warmSpawn, 1f);
            _pool.ReleaseAll();

            GameContext underCap = CreateContext(GameMode.Arcade, foodCap: 60);
            _orchestrator.UpdateSpawning(underCap, 0f);
            long before = GC.GetAllocatedBytesForCurrentThread();
            _orchestrator.UpdateSpawning(underCap, 1f);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "under-cap ambient spawn");

            Pickup rewardWarm = SpawnController.SpawnPickup(
                _pool, PickupType.Coin, PickupSource.BattleReward, Vector2.zero);
            _pool.Release(rewardWarm);
            before = GC.GetAllocatedBytesForCurrentThread();
            SpawnController.SpawnPickup(
                _pool, PickupType.Coin, PickupSource.BattleReward, Vector2.zero);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "reward acquisition");

            _pool.ReleaseAll();
            GameContext warmReplacement = CreateContext(GameMode.Arcade, foodCap: 1);
            FillStreamToCap(
                warmReplacement,
                warmReplacement.GetPickupStreamDefinition(PickupStreamId.Food),
                true);
            _orchestrator.UpdateSpawning(warmReplacement, 1f);
            _pool.ReleaseAll();

            GameContext capped = CreateContext(GameMode.Arcade, foodCap: 1);
            FillStreamToCap(capped, capped.GetPickupStreamDefinition(PickupStreamId.Food), true);
            _orchestrator.UpdateSpawning(capped, 0f);
            before = GC.GetAllocatedBytesForCurrentThread();
            _orchestrator.UpdateSpawning(capped, 1f);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "capped replacement");

            capped.SnapshotActive(PickupType.Food);
            before = GC.GetAllocatedBytesForCurrentThread();
            capped.SnapshotActive(PickupType.Food);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "pickup snapshot");

            _pool.ReleaseAll();
            GameContext pending = CreateContext(GameMode.Arcade, foodCap: 1, withPlayer: false);
            FillStreamToCap(pending, pending.GetPickupStreamDefinition(PickupStreamId.Food), false);
            _orchestrator.UpdateSpawning(pending, 1f);
            before = GC.GetAllocatedBytesForCurrentThread();
            _orchestrator.UpdateSpawning(pending, 0.5f);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "non-boundary pending frame");
        }

        private GameContext CreateContext(
            GameMode mode,
            int foodCap = 4,
            bool withPlayer = true,
            float width = 5000f,
            float height = 5000f,
            float foodRate = 1f)
        {
            var ctx = new GameContext
            {
                Pickups = _pool,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = mode,
                    ArenaConfig = new ArenaConfig
                    {
                        Id = ArenaId.Mall,
                        Width = width,
                        Height = height,
                        FoodSpawnRatePerSecond = foodRate,
                        MaxFoodCount = foodCap,
                    },
                },
            };

            if (withPlayer)
            {
                if (_herdGo == null)
                    _herdGo = new GameObject("PickupStreamPlayer");
                ctx.PlayerHerd = _herdGo.GetComponent<HerdView>() ?? _herdGo.AddComponent<HerdView>();
                ctx.PlayerHerd.SetLeaderPosition(Vector2.zero);
            }

            ctx.ConfigurePickupStreams();
            ctx.PreparePickupScratch(
                foodCap, 100, 3, 8, 200);
            return ctx;
        }

        private Pickup FillStreamToCap(
            GameContext ctx,
            PickupStreamDefinition definition,
            bool includeEligible)
        {
            Pickup eligible = null;
            for (int i = 0; i < definition.Cap; i++)
            {
                Vector2 position = includeEligible && i == 0
                    ? new Vector2(2000f, 0f)
                    : new Vector2(100f, 100f);
                Pickup pickup = _pool.Acquire(
                    definition.MemberType,
                    definition.MemberSource,
                    position);
                pickup.AgeSeconds = GameConstants.AmbientReplacementMinimumAgeSeconds;
                if (i == 0)
                    eligible = pickup;
            }
            return eligible;
        }

        private Pickup AcquireAmbient(PickupType type, Vector2 position, float age)
        {
            Pickup pickup = _pool.Acquire(type, PickupSource.Ambient, position);
            pickup.AgeSeconds = age;
            return pickup;
        }

        private string RunControlledPickupProofSequence(int seed)
        {
            _pool.ReleaseAll();
            GameContext ctx = CreateContext(GameMode.Endless, foodCap: 4, foodRate: 4f);
            ctx.DemoRunSeconds = 24;
            DemoRng.Reset();
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.SeedAction = _ => { };
            DemoRng.Initialize(seed);
            DemoReport.Enable("memory://pickup_proof_cross_seed.json");
            DemoReport.Begin("mall", "endless", seed, 24);
            _orchestrator.SpawnInitialFood(ctx);
            _orchestrator.StagePickupStreamProof(ctx);

            _orchestrator.UpdateSpawning(ctx, 1f);
            _orchestrator.UpdateSpawning(ctx, 0.25f);
            _orchestrator.UpdateSpawning(ctx, 2.75f);
            _orchestrator.UpdateSpawning(ctx, 4f);
            _orchestrator.UpdateSpawning(ctx, 12f);

            Assert.AreEqual(0, DemoReport.FailureCount);
            Assert.AreEqual(4, GetPickupEvents().FindAll(entry =>
                Equals(entry["event"], "pickup_proof_observation")).Count);
            return JsonSerializer.Serialize(GetPickupEvents());
        }

        private static string NormalizeProofPositions(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            var normalized = new StringBuilder();
            foreach (JsonElement entry in document.RootElement.EnumerateArray())
            {
                foreach (JsonProperty property in entry.EnumerateObject())
                {
                    string name = property.Name;
                    if (name.Contains("position") || name == "defeat_x" || name == "defeat_y" ||
                        name == "earned_reward_x" || name == "earned_reward_y" ||
                        name == "normal_positions" || name == "replacement_positions")
                    {
                        continue;
                    }

                    normalized.Append(name).Append('=').Append(property.Value.GetRawText()).Append(';');
                }
                normalized.Append('|');
            }
            return normalized.ToString();
        }

        private void SetPickupPositionByReacquiring(Pickup pickup, Vector2 position, float age)
        {
            _pool.Release(pickup);
            Pickup reacquired = _pool.Acquire(pickup.Type, pickup.Source, position);
            Assert.AreSame(pickup, reacquired);
            reacquired.AgeSeconds = age;
        }

        private static Pickup LoadPrefab(PickupType type)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{type}.prefab");
            Assert.IsNotNull(prefab, $"{type}.prefab not found — run PickupAssetBuilder.BuildAll.");
            return prefab.GetComponent<Pickup>();
        }

        private static List<Dictionary<string, object>> GetPickupEvents()
        {
            FieldInfo field = typeof(DemoReport).GetField(
                "_pickupEvents", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }

        private static Dictionary<string, object> FindPickupEvent(
            string eventName,
            string stream,
            int occurrence)
        {
            int found = 0;
            List<Dictionary<string, object>> events = GetPickupEvents();
            for (int i = 0; i < events.Count; i++)
            {
                Dictionary<string, object> entry = events[i];
                if (!Equals(entry["event"], eventName) ||
                    !entry.TryGetValue("stream", out object value) ||
                    !Equals(value, stream))
                {
                    continue;
                }

                if (found == occurrence)
                    return entry;
                found++;
            }

            Assert.Fail($"Missing {eventName}/{stream} occurrence {occurrence}.");
            return null;
        }
    }
}
