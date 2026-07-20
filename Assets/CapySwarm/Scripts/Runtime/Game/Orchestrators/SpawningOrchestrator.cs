using System.Globalization;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game.Orchestrators
{
    internal readonly struct RewardBatchOutcome
    {
        public int Requested { get; }
        public int Spawned { get; }
        public int OverflowForfeited { get; }
        public int ActiveBefore { get; }
        public int ActiveAfter { get; }

        public RewardBatchOutcome(
            int requested,
            int spawned,
            int overflowForfeited,
            int activeBefore,
            int activeAfter)
        {
            Requested = requested;
            Spawned = spawned;
            OverflowForfeited = overflowForfeited;
            ActiveBefore = activeBefore;
            ActiveAfter = activeAfter;
        }
    }

    internal struct AmbientAttemptOutcome
    {
        public int NormalSpawned;
        public int Replaced;
        public int NormalPositionCount;
        public int ReplacementPositionCount;
        public Vector2 NormalPosition0;
        public Vector2 NormalPosition1;
        public Vector2 ReplacementPosition0;
        public Vector2 ReplacementPosition1;
        public int ReplacementOriginAcquisitionId0;
        public int ReplacementOriginAcquisitionId1;
        public int ReplacementAcquisitionId0;
        public int ReplacementAcquisitionId1;

        public int Resolved => NormalSpawned + Replaced;

        public void RecordNormal(Vector2 position)
        {
            if (NormalPositionCount == 0)
                NormalPosition0 = position;
            else if (NormalPositionCount == 1)
                NormalPosition1 = position;
            NormalPositionCount++;
        }

        public void RecordReplacement(
            Vector2 position,
            int originAcquisitionId,
            int replacementAcquisitionId)
        {
            if (ReplacementPositionCount == 0)
            {
                ReplacementPosition0 = position;
                ReplacementOriginAcquisitionId0 = originAcquisitionId;
                ReplacementAcquisitionId0 = replacementAcquisitionId;
            }
            else if (ReplacementPositionCount == 1)
            {
                ReplacementPosition1 = position;
                ReplacementOriginAcquisitionId1 = originAcquisitionId;
                ReplacementAcquisitionId1 = replacementAcquisitionId;
            }
            ReplacementPositionCount++;
        }
    }

    /// <summary>
    /// Frame steps 7 &amp; 8 (pinned order): unified ambient pickup supply, then the shield expiry
    /// timer. Every position is gameplay pixels; pooled instantiation is handled by
    /// <see cref="SpawnController"/> and <see cref="PickupPool"/>.
    ///
    /// Spawn-point finding is deterministic and camera-independent: it tries a player-centered box
    /// derived from the caller's explicit spread factor, then falls back to the full arena.
    /// </summary>
    public sealed class SpawningOrchestrator
    {
        private static readonly Vector2 DesignViewportSizePx = new Vector2(1080f, 1920f);

        // ==================== FRAME STEP 7: spawning ====================
        public void UpdateSpawning(GameContext ctx, float dt)
        {
            var state = ctx?.State;
            if (state?.ArenaConfig == null || ctx.Pickups == null) return;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f)
                throw new System.ArgumentOutOfRangeException(nameof(dt));

            AgePickups(ctx, dt);
            ExpireBattleRewardCoins(ctx);

            ctx.AvoidPoints.Clear();
            if (ctx.PlayerHerd != null)
                ctx.AvoidPoints.Add(ctx.PlayerHerd.LeaderPosition);

            TryUpdateStream(ctx, ctx.GetPickupStreamDefinition(PickupStreamId.Food), dt);
            TryUpdateStream(ctx, ctx.GetPickupStreamDefinition(PickupStreamId.AmbientCoin), dt);
            TryUpdateStream(ctx, ctx.GetPickupStreamDefinition(PickupStreamId.Shield), dt);
            TryUpdateStream(ctx, ctx.GetPickupStreamDefinition(PickupStreamId.Energy), dt);
        }

        internal static RewardBatchOutcome SpawnBattleRewardCoins(
            GameContext ctx,
            Vector2 defeatPositionPx,
            int count)
        {
            if (ctx == null)
                throw new System.ArgumentNullException(nameof(ctx));
            if (ctx.Pickups == null)
                throw new System.InvalidOperationException(
                    "A pickup pool is required to spawn battle rewards.");
            if (count < 0)
                throw new System.ArgumentOutOfRangeException(nameof(count));

            int activeBefore = ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward);
            int spawned = 0;
            int overflowForfeited = 0;

            for (int i = 0; i < count; i++)
            {
                if (ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward) >=
                    GameConstants.RewardCoinHardCap)
                {
                    Pickup oldest = FindOldestBattleRewardCoin(ctx.Pickups.Active);
                    if (oldest == null)
                        throw new System.InvalidOperationException(
                            "Reward coin count reached its hard cap without an active reward candidate.");

                    ctx.Pickups.Release(oldest);
                    overflowForfeited++;
                }

                Vector2 offset = new Vector2(
                    GameRng.RangeF(-20f, 20f),
                    GameRng.RangeF(-20f, 20f));
                if (SpawnController.SpawnPickup(
                        ctx.Pickups,
                        PickupType.Coin,
                        PickupSource.BattleReward,
                        defeatPositionPx + offset) != null)
                {
                    spawned++;
                }
            }

            int activeAfter = ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward);
            var outcome = new RewardBatchOutcome(
                count,
                spawned,
                overflowForfeited,
                activeBefore,
                activeAfter);
            EmitRewardBatch(ctx, defeatPositionPx, outcome);
            return outcome;
        }

        private static void AgePickups(GameContext ctx, float dt)
        {
            var active = ctx.Pickups.Active;

            for (int i = 0; i < active.Count; i++)
            {
                var pickup = active[i];
                if (pickup != null)
                    pickup.AgeSeconds += dt;
            }
        }

        private static void ExpireBattleRewardCoins(GameContext ctx)
        {
            if (ctx.PlayerHerd == null)
                return;

            Vector2 playerPosition = ctx.PlayerHerd.LeaderPosition;
            float protectedDistanceSquared =
                GameConstants.RewardCoinExpiryProtectedRangePx *
                GameConstants.RewardCoinExpiryProtectedRangePx;
            IReadOnlyList<Pickup> active = ctx.Pickups.Active;

            for (int i = active.Count - 1; i >= 0; i--)
            {
                Pickup pickup = active[i];
                if (pickup == null ||
                    pickup.Type != PickupType.Coin ||
                    pickup.Source != PickupSource.BattleReward ||
                    pickup.AgeSeconds < GameConstants.RewardCoinExpiryMinimumAgeSeconds)
                {
                    continue;
                }

                if ((pickup.PositionPx - playerPosition).sqrMagnitude <= protectedDistanceSquared)
                    continue;

                EmitLifecycleRelease(ctx, pickup, "expired");
            }
        }

        private static Pickup FindOldestBattleRewardCoin(IReadOnlyList<Pickup> active)
        {
            Pickup oldest = null;
            float oldestAge = 0f;

            for (int i = 0; i < active.Count; i++)
            {
                Pickup pickup = active[i];
                if (pickup == null ||
                    pickup.Type != PickupType.Coin ||
                    pickup.Source != PickupSource.BattleReward)
                {
                    continue;
                }

                if (oldest == null || pickup.AgeSeconds > oldestAge)
                {
                    oldest = pickup;
                    oldestAge = pickup.AgeSeconds;
                }
            }

            return oldest;
        }

        internal static PickupStreamDefinition CreateDefinition(GameContext ctx, PickupStreamId stream)
        {
            if (ctx == null)
                throw new System.ArgumentNullException(nameof(ctx));
            return ctx.GetPickupStreamDefinition(stream);
        }

        private void TryUpdateStream(GameContext ctx, PickupStreamDefinition definition, float dt)
        {
            int pendingBefore = ctx.PickupStreams.GetPending(definition.Id);
            if (!ctx.PickupStreams.TryBeginOpportunity(definition, dt, out int quantity))
                return;

            AmbientAttemptOutcome outcome = ResolveAmbientOpportunity(ctx, definition, quantity);
            ctx.PickupStreams.ResolveUnits(definition.Id, outcome.Resolved);
            EmitAmbientAttempt(ctx, definition, pendingBefore, quantity, outcome);
            EmitPickupProofObservation(ctx, definition, outcome);
        }

        private AmbientAttemptOutcome ResolveAmbientOpportunity(
            GameContext ctx,
            PickupStreamDefinition definition,
            int quantity)
        {
            var outcome = new AmbientAttemptOutcome();
            int attemptedUnits = 0;
            for (int i = 0; i < quantity; i++)
            {
                if (ctx.ActiveCount(definition.MemberType, definition.MemberSource) >= definition.Cap)
                    break;

                attemptedUnits++;
                Vector2? position = TryGetValidAmbientSpawnPoint(ctx, definition.Id);
                if (!position.HasValue)
                    continue;

                if (SpawnController.SpawnPickup(
                        ctx.Pickups,
                        definition.MemberType,
                        definition.MemberSource,
                        position.Value) != null)
                {
                    outcome.NormalSpawned++;
                    outcome.RecordNormal(position.Value);
                }
            }

            int remainingAttempts = quantity - attemptedUnits;
            if (remainingAttempts <= 0 ||
                ctx.ActiveCount(definition.MemberType, definition.MemberSource) < definition.Cap ||
                ctx.PlayerHerd == null)
            {
                return outcome;
            }

            BuildCandidateScratch(ctx);
            ctx.ReplacementPolicyInvocationCount++;
            int selectedCount = PickupReplacementPolicy.SelectFarthestEligible(
                ctx.PickupCandidateScratch,
                definition,
                ctx.PlayerHerd.LeaderPosition.x,
                ctx.PlayerHerd.LeaderPosition.y,
                Mathf.Min(remainingAttempts, ctx.SelectedPickupCandidateIndices.Length),
                ctx.SelectedPickupCandidateIndices);

            ctx.SelectedPickupReferences.Clear();
            IReadOnlyList<Pickup> active = ctx.Pickups.Active;
            for (int i = 0; i < selectedCount; i++)
            {
                PickupReplacementCandidate selected =
                    ctx.PickupCandidateScratch[ctx.SelectedPickupCandidateIndices[i]];
                ctx.SelectedPickupReferences.Add(active[selected.ActiveIndex]);
            }

            int replacementCursor = 0;
            for (int attempt = 0;
                 attempt < remainingAttempts && replacementCursor < selectedCount;
                 attempt++)
            {
                Vector2? position = TryGetValidAmbientSpawnPoint(ctx, definition.Id);
                if (!position.HasValue)
                    continue;

                Pickup candidate = ctx.SelectedPickupReferences[replacementCursor];
                int originAcquisitionId = candidate.AcquisitionId;
                if (!TryCommitReplacement(
                        ctx, definition, candidate, position.Value, out Pickup replacement))
                    continue;

                outcome.Replaced++;
                outcome.RecordReplacement(
                    position.Value,
                    originAcquisitionId,
                    replacement.AcquisitionId);
                replacementCursor++;
            }

            return outcome;
        }

        private static void BuildCandidateScratch(GameContext ctx)
        {
            ctx.PickupCandidateScratch.Clear();
            IReadOnlyList<Pickup> active = ctx.Pickups.Active;
            for (int i = 0; i < active.Count; i++)
            {
                Pickup pickup = active[i];
                if (pickup == null)
                    continue;

                ctx.PickupCandidateScratch.Add(new PickupReplacementCandidate(
                    i,
                    pickup.Type,
                    pickup.Source,
                    pickup.AgeSeconds,
                    pickup.PositionPx.x,
                    pickup.PositionPx.y));
            }
        }

        internal static bool TryCommitReplacement(
            GameContext ctx,
            PickupStreamDefinition definition,
            Pickup candidate,
            Vector2 replacementPosition)
        {
            return TryCommitReplacement(
                ctx, definition, candidate, replacementPosition, out _);
        }

        private static bool TryCommitReplacement(
            GameContext ctx,
            PickupStreamDefinition definition,
            Pickup candidate,
            Vector2 replacementPosition,
            out Pickup replacement)
        {
            replacement = null;
            if (ctx?.Pickups == null ||
                candidate == null ||
                candidate.Type != definition.MemberType ||
                candidate.Source != definition.MemberSource ||
                !ctx.Pickups.IsActive(candidate))
            {
                return false;
            }

            ctx.Pickups.Release(candidate);

            replacement = SpawnController.SpawnPickup(
                ctx.Pickups,
                definition.MemberType,
                definition.MemberSource,
                replacementPosition);
            return replacement != null;
        }

        private static void EmitPickupProofObservation(
            GameContext ctx,
            PickupStreamDefinition definition,
            AmbientAttemptOutcome outcome)
        {
            if (!ctx.PickupProofEnabled || outcome.Replaced <= 0)
                return;

            int index = (int)definition.Id;
            PickupProofExpectation expectation = ctx.PickupProofExpectations[index];
            if (!expectation.Enabled || expectation.Observed)
                return;

            bool protectedActive = ctx.Pickups.TryGetActiveAcquisition(
                expectation.ProtectedAcquisitionId,
                out Pickup protectedPickup);
            bool eligibleActive = ctx.Pickups.TryGetActiveAcquisition(
                expectation.EligibleAcquisitionId,
                out _);
            string protectedType = protectedActive ? TypeName(protectedPickup.Type) : "none";
            string protectedSource = protectedActive ? SourceName(protectedPickup.Source) : "none";
            Vector2 protectedPosition = protectedActive
                ? protectedPickup.PositionPx
                : expectation.ProtectedPosition;

            DemoReport.AddPickupProofObservation(
                ctx.DemoFrameCount,
                ctx.State?.ElapsedTime ?? 0f,
                StreamName(definition.Id),
                expectation.ProtectedAcquisitionId,
                protectedActive,
                protectedType,
                protectedSource,
                protectedPosition.x,
                protectedPosition.y,
                expectation.EligibleAcquisitionId,
                eligibleActive,
                outcome.ReplacementOriginAcquisitionId0,
                outcome.ReplacementAcquisitionId0,
                outcome.ReplacementPosition0.x,
                outcome.ReplacementPosition0.y);

            expectation.Observed = true;
            ctx.PickupProofExpectations[index] = expectation;
        }

        private static void EmitAmbientAttempt(
            GameContext ctx,
            PickupStreamDefinition definition,
            int pendingBefore,
            int attempted,
            AmbientAttemptOutcome outcome)
        {
            bool logEnabled = CapyTestLog.IsEnabled;
            bool reportEnabled = DemoReport.IsEnabled;
            if (!logEnabled && !reportEnabled)
                return;

            int pendingAfter = ctx.PickupStreams.GetPending(definition.Id);
            string stream = StreamName(definition.Id);
            string source = SourceName(definition.MemberSource);
            int streamActive = ctx.ActiveCount(definition.MemberType, definition.MemberSource);
            int sourceActive = ActiveCount(ctx.Pickups.Active, definition.MemberSource);
            int totalActive = ctx.Pickups.Active.Count;
            string normalPositions = FormatPositions(
                outcome.NormalPositionCount, outcome.NormalPosition0, outcome.NormalPosition1);
            string replacementPositions = FormatPositions(
                outcome.ReplacementPositionCount,
                outcome.ReplacementPosition0,
                outcome.ReplacementPosition1);
            float tSeconds = ctx.State?.ElapsedTime ?? 0f;

            if (logEnabled)
            {
                CapyTestLog.PickupStreamAttempt(
                    ctx.DemoFrameCount, tSeconds, stream, source, pendingBefore,
                    definition.RequestCount, attempted, outcome.NormalSpawned, outcome.Replaced,
                    pendingAfter, streamActive, sourceActive, totalActive,
                    normalPositions, replacementPositions);
            }

            if (reportEnabled)
            {
                DemoReport.AddPickupEvent(
                    ctx.DemoFrameCount, tSeconds, stream, source, pendingBefore,
                    definition.RequestCount, attempted, outcome.NormalSpawned, outcome.Replaced,
                    pendingAfter, streamActive, sourceActive, totalActive,
                    normalPositions, replacementPositions);
            }
        }

        private static void EmitRewardBatch(
            GameContext ctx,
            Vector2 defeatPositionPx,
            RewardBatchOutcome outcome)
        {
            bool logEnabled = CapyTestLog.IsEnabled;
            bool reportEnabled = DemoReport.IsEnabled;
            if (!logEnabled && !reportEnabled)
                return;

            float tSeconds = ctx.State?.ElapsedTime ?? 0f;
            if (logEnabled)
            {
                CapyTestLog.PickupRewardBatch(
                    ctx.DemoFrameCount, tSeconds, outcome.Requested, outcome.Spawned,
                    outcome.OverflowForfeited, outcome.ActiveBefore, outcome.ActiveAfter,
                    defeatPositionPx.x, defeatPositionPx.y);
            }

            if (reportEnabled)
            {
                DemoReport.AddPickupEvent(
                    ctx.DemoFrameCount, tSeconds, outcome.Requested, outcome.Spawned,
                    outcome.OverflowForfeited, outcome.ActiveBefore, outcome.ActiveAfter,
                    defeatPositionPx.x, defeatPositionPx.y);
            }
        }

        internal static void EmitLifecycleRelease(GameContext ctx, Pickup pickup, string action)
        {
            bool logEnabled = CapyTestLog.IsEnabled;
            bool reportEnabled = DemoReport.IsEnabled;
            if (!logEnabled && !reportEnabled)
            {
                ctx.Pickups.Release(pickup);
                return;
            }

            PickupType type = pickup.Type;
            PickupSource source = pickup.Source;
            Vector2 position = pickup.PositionPx;
            int sourceActiveBefore = ActiveCount(ctx.Pickups.Active, source);
            int totalActiveBefore = ctx.Pickups.Active.Count;
            ctx.Pickups.Release(pickup);
            int sourceActiveAfter = ActiveCount(ctx.Pickups.Active, source);
            int totalActiveAfter = ctx.Pickups.Active.Count;
            float tSeconds = ctx.State?.ElapsedTime ?? 0f;
            string typeName = TypeName(type);
            string sourceName = SourceName(source);

            if (logEnabled)
            {
                CapyTestLog.PickupLifecycle(
                    ctx.DemoFrameCount, tSeconds, action, typeName, sourceName,
                    sourceActiveBefore, sourceActiveAfter, totalActiveBefore, totalActiveAfter,
                    position.x, position.y);
            }

            if (reportEnabled)
            {
                DemoReport.AddPickupEvent(
                    ctx.DemoFrameCount, tSeconds, action, typeName, sourceName,
                    sourceActiveBefore, sourceActiveAfter, totalActiveBefore, totalActiveAfter,
                    position.x, position.y);
            }
        }

        private static int ActiveCount(IReadOnlyList<Pickup> active, PickupSource source)
        {
            int count = 0;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] != null && active[i].Source == source)
                    count++;
            }
            return count;
        }

        private static string FormatPositions(int count, Vector2 first, Vector2 second)
        {
            if (count <= 0)
                return "none";

            string firstPosition = FormatPosition(first);
            return count == 1 ? firstPosition : firstPosition + "|" + FormatPosition(second);
        }

        private static string FormatPosition(Vector2 position)
        {
            return position.x.ToString("R", CultureInfo.InvariantCulture) + "," +
                position.y.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string StreamName(PickupStreamId stream)
        {
            switch (stream)
            {
                case PickupStreamId.Food: return "food";
                case PickupStreamId.AmbientCoin: return "ambient_coin";
                case PickupStreamId.Shield: return "shield";
                case PickupStreamId.Energy: return "energy";
                default: throw new System.ArgumentOutOfRangeException(nameof(stream));
            }
        }

        private static string TypeName(PickupType type) => type.ToString().ToLowerInvariant();
        private static string SourceName(PickupSource source) => source == PickupSource.BattleReward
            ? "battle_reward"
            : "ambient";

        private Vector2? TryGetValidAmbientSpawnPoint(GameContext ctx, PickupStreamId stream)
        {
            switch (stream)
            {
                case PickupStreamId.Food:
                    return TryGetValidSpawnPoint(ctx, GameConstants.PickupSpawnSpreadFactor,
                        GameConstants.FoodRadius + 6f, ctx.AvoidPoints, 80f, 50f);
                case PickupStreamId.AmbientCoin:
                    return TryGetValidSpawnPoint(ctx, GameConstants.PickupSpawnSpreadFactor,
                        GameConstants.CoinRadius + 6f, ctx.AvoidPoints, 100f, 50f);
                case PickupStreamId.Shield:
                    return TryGetValidSpawnPoint(ctx, GameConstants.PickupSpawnSpreadFactor,
                        GameConstants.ShieldSpawnClearance, ctx.AvoidPoints, 120f, 60f);
                case PickupStreamId.Energy:
                    return TryGetValidSpawnPoint(ctx, GameConstants.PickupSpawnSpreadFactor,
                        GameConstants.EnergyRadius + 6f, ctx.AvoidPoints, 120f, 60f);
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(stream));
            }
        }

        // ==================== FRAME STEP 8: shield timer ====================
        public void UpdateShield(GameContext ctx)
        {
            var state = ctx?.State;
            if (state == null) return;

            if (state.HasActiveShield && state.ElapsedTime >= state.ShieldExpiresAt)
            {
                state.HasActiveShield = false;
                bool visible = state.HasActiveShield || (ctx.Abilities?.HasBubbleGuardCharges ?? false);
                ctx.PlayerHerd?.SetShieldActive(visible);
            }
        }

        // ==================== round bootstrap: initial food burst ====================
        public void SpawnInitialFood(GameContext ctx)
        {
            var state = ctx?.State;
            if (state?.ArenaConfig == null || ctx.Pickups == null) return;

            ctx.AvoidPoints.Clear();
            if (ctx.PlayerHerd != null)
                ctx.AvoidPoints.Add(ctx.PlayerHerd.LeaderPosition);

            int initialCount = Mathf.Min(GameConstants.InitialFoodCount, state.ArenaConfig.MaxFoodCount);
            for (int i = 0; i < initialCount; i++)
            {
                var pos = TryGetValidSpawnPoint(ctx, GameConstants.PickupSpawnSpreadFactor,
                    GameConstants.FoodRadius + 6f, ctx.AvoidPoints, 80f, 50f);
                if (pos.HasValue)
                    SpawnController.SpawnPickup(
                        ctx.Pickups, PickupType.Food, PickupSource.Ambient, pos.Value);
            }
        }

        internal void StagePickupStreamProof(GameContext ctx)
        {
            if (ctx?.State?.ArenaConfig == null || ctx.Pickups == null || ctx.PlayerHerd == null)
                return;

            int foodCap = ctx.State.ArenaConfig.MaxFoodCount;
            int computedBound = checked(
                foodCap +
                GameConstants.AmbientCoinMaxCount +
                GameConstants.ShieldMaxCount +
                GameConstants.EnergyMaxCount +
                GameConstants.RewardCoinHardCap);

            bool setupOk = ctx.State.Mode == GameMode.Endless && ctx.DemoRunSeconds == 24;
            int proofDirectionOffset = SelectPickupStreamProofDirectionOffset();
            if (ctx.State.Mode != GameMode.Endless)
                DemoReport.AddFailure("pickup_proof_mode", "Pickup stream proof requires Endless mode.", ctx.DemoFrameCount);
            if (ctx.DemoRunSeconds != 24)
                DemoReport.AddFailure("pickup_proof_duration", "Pickup stream proof requires exactly 24 seconds.", ctx.DemoFrameCount);

            int initialFoodCount = ctx.ActiveCount(PickupType.Food, PickupSource.Ambient);
            if (initialFoodCount < 2)
            {
                DemoReport.AddFailure("pickup_proof_initial_food", "Initial Food bootstrap produced fewer than two proof members.", ctx.DemoFrameCount);
                return;
            }

            if (!TryFindProofPosition(ctx, GameConstants.FoodRadius + 6f, 1800f, 2200f, proofDirectionOffset, out Vector2 protectedFoodPosition) ||
                !TryFindProofPosition(ctx, GameConstants.FoodRadius + 6f, 3000f, 3800f, 1 + proofDirectionOffset, out Vector2 eligibleFoodPosition) ||
                !TryFindProofPosition(ctx, GameConstants.FoodRadius + 6f, 1800f, 2200f, 2 + proofDirectionOffset, out Vector2 fillerFoodPosition))
            {
                DemoReport.AddFailure("pickup_proof_food_positions", "Food proof positions are unavailable.", ctx.DemoFrameCount);
                return;
            }

            ReleaseProofStreamMembers(ctx, PickupType.Food, PickupSource.Ambient);
            Pickup protectedFood = SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Food, PickupSource.Ambient, protectedFoodPosition);
            Pickup eligibleFood = SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Food, PickupSource.Ambient, eligibleFoodPosition);
            if (protectedFood == null || eligibleFood == null)
            {
                DemoReport.AddFailure("pickup_proof_food_spawn", "Eligible Food proof member failed to spawn.", ctx.DemoFrameCount);
                return;
            }
            // Keep the staged candidate through the required t=1 before-capture; the next quarter-
            // second Food boundary after it crosses age 15 performs the real replacement.
            const float foodEligibilityDelaySeconds = 1.1f;
            eligibleFood.AgeSeconds =
                GameConstants.AmbientReplacementMinimumAgeSeconds - foodEligibilityDelaySeconds;
            if (!FillProofStream(ctx, PickupType.Food, foodCap, fillerFoodPosition))
            {
                DemoReport.AddFailure("pickup_proof_food_fill", "Food proof fill failed.", ctx.DemoFrameCount);
                return;
            }

            if (!TryFindProofPosition(ctx, GameConstants.CoinRadius + 6f, 1800f, 2200f, 2 + proofDirectionOffset, out Vector2 protectedCoinPosition) ||
                !TryFindProofPosition(ctx, GameConstants.CoinRadius + 6f, 3000f, 3800f, 3 + proofDirectionOffset, out Vector2 eligibleCoinPosition) ||
                !TryFindProofPosition(ctx, GameConstants.CoinRadius + 6f, 1800f, 2200f, 4 + proofDirectionOffset, out Vector2 fillerCoinPosition))
            {
                DemoReport.AddFailure("pickup_proof_coin_positions", "Ambient Coin proof positions are unavailable.", ctx.DemoFrameCount);
                return;
            }

            Pickup protectedCoin = SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Coin, PickupSource.Ambient, protectedCoinPosition);
            Pickup eligibleCoin = SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Coin, PickupSource.Ambient, eligibleCoinPosition);
            if (protectedCoin == null || eligibleCoin == null)
            {
                DemoReport.AddFailure("pickup_proof_coin_spawn", "Staged Ambient Coin proof member failed to spawn.", ctx.DemoFrameCount);
                return;
            }
            eligibleCoin.AgeSeconds = GameConstants.AmbientReplacementMinimumAgeSeconds;
            if (!FillProofStream(
                    ctx, PickupType.Coin, GameConstants.AmbientCoinMaxCount - 1, fillerCoinPosition))
            {
                DemoReport.AddFailure("pickup_proof_coin_fill", "Ambient Coin proof fill failed.", ctx.DemoFrameCount);
                return;
            }

            if (!TryFindProofPosition(ctx, GameConstants.ShieldSpawnClearance, 1000f, 1200f, 8 + proofDirectionOffset, out Vector2 protectedShieldPosition) ||
                !TryFindProofPosition(ctx, GameConstants.ShieldSpawnClearance, 3000f, 3800f, 9 + proofDirectionOffset, out Vector2 eligibleShieldPosition) ||
                !TryFindProofPosition(ctx, GameConstants.ShieldSpawnClearance, 1800f, 2200f, 10 + proofDirectionOffset, out Vector2 fillerShieldPosition))
            {
                DemoReport.AddFailure("pickup_proof_shield_positions", "Shield proof positions are unavailable.", ctx.DemoFrameCount);
                return;
            }

            Pickup protectedShield = SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Shield, PickupSource.Ambient, protectedShieldPosition);
            Pickup eligibleShield = SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Shield, PickupSource.Ambient, eligibleShieldPosition);
            Pickup fillerShield = SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Shield, PickupSource.Ambient, fillerShieldPosition);
            if (protectedShield == null || eligibleShield == null || fillerShield == null)
            {
                DemoReport.AddFailure("pickup_proof_shield_spawn", "Staged Shield proof member failed to spawn.", ctx.DemoFrameCount);
                return;
            }
            eligibleShield.AgeSeconds = GameConstants.AmbientReplacementMinimumAgeSeconds;

            if (!TryFindProofPosition(ctx, GameConstants.EnergyRadius + 6f, 1800f, 2200f, 5 + proofDirectionOffset, out Vector2 protectedEnergyPosition) ||
                !TryFindProofPosition(ctx, GameConstants.EnergyRadius + 6f, 3000f, 3800f, 6 + proofDirectionOffset, out Vector2 eligibleEnergyPosition) ||
                !TryFindProofPosition(ctx, GameConstants.EnergyRadius + 6f, 1800f, 2200f, 7 + proofDirectionOffset, out Vector2 fillerEnergyPosition))
            {
                DemoReport.AddFailure("pickup_proof_energy_positions", "Energy proof positions are unavailable.", ctx.DemoFrameCount);
                return;
            }

            Pickup protectedEnergy = SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Energy, PickupSource.Ambient, protectedEnergyPosition);
            Pickup eligibleEnergy = SpawnController.SpawnPickup(
                ctx.Pickups, PickupType.Energy, PickupSource.Ambient, eligibleEnergyPosition);
            if (protectedEnergy == null || eligibleEnergy == null)
            {
                DemoReport.AddFailure("pickup_proof_energy_spawn", "Staged Energy proof member failed to spawn.", ctx.DemoFrameCount);
                return;
            }
            eligibleEnergy.AgeSeconds = GameConstants.AmbientReplacementMinimumAgeSeconds;
            if (!FillProofStream(ctx, PickupType.Energy, GameConstants.EnergyMaxCount, fillerEnergyPosition))
            {
                DemoReport.AddFailure("pickup_proof_energy_fill", "Energy proof fill failed.", ctx.DemoFrameCount);
                return;
            }

            if (!TryFindProofPosition(ctx, GameConstants.CoinRadius + 6f, 2200f, 3400f, 8 + proofDirectionOffset, out Vector2 earnedRewardPosition))
            {
                DemoReport.AddFailure("pickup_proof_reward_position", "Earned reward proof position is unavailable.", ctx.DemoFrameCount);
                return;
            }

            RewardBatchOutcome initialRewards = SpawnBattleRewardCoins(
                ctx, earnedRewardPosition, GameConstants.RewardCoinHardCap);
            Pickup oldestReward = FindFirstActive(ctx.Pickups.Active, PickupType.Coin, PickupSource.BattleReward);
            if (oldestReward != null)
                oldestReward.AgeSeconds = 1f;
            RewardBatchOutcome overflow = SpawnBattleRewardCoins(ctx, earnedRewardPosition, 1);
            Pickup expiringReward = FindFirstActive(ctx.Pickups.Active, PickupType.Coin, PickupSource.BattleReward);
            if (expiringReward != null)
                expiringReward.AgeSeconds = 55f;
            Pickup stableReward = FindFirstActiveExcept(
                ctx.Pickups.Active,
                PickupType.Coin,
                PickupSource.BattleReward,
                expiringReward);
            if (stableReward == null)
            {
                DemoReport.AddFailure(
                    "pickup_proof_reward_subject",
                    "Stable BattleReward proof member failed to stage.",
                    ctx.DemoFrameCount);
                return;
            }

            ConfigureProofExpectation(
                ctx, PickupStreamId.Food, protectedFood, eligibleFood);
            ConfigureProofExpectation(
                ctx, PickupStreamId.AmbientCoin, protectedCoin, eligibleCoin);
            ConfigureProofExpectation(
                ctx, PickupStreamId.Shield, protectedShield, eligibleShield);
            ConfigureProofExpectation(
                ctx, PickupStreamId.Energy, protectedEnergy, eligibleEnergy);
            ctx.PickupProofRewardAcquisitionId = stableReward.AcquisitionId;
            ctx.PickupProofRewardPosition = stableReward.PositionPx;
            ctx.PickupProofEnabled = true;

            RecordProofMember("food", "protected", protectedFood, 0f);
            RecordProofMember("food", "eligible", eligibleFood, foodEligibilityDelaySeconds);
            RecordProofMember("ambient_coin", "protected", protectedCoin, 0f);
            RecordProofMember("ambient_coin", "eligible", eligibleCoin, 0f);
            RecordProofMember("shield", "protected", protectedShield, 0f);
            RecordProofMember("shield", "eligible", eligibleShield, 0f);
            RecordProofMember("shield", "filler", fillerShield, 0f);
            RecordProofMember("energy", "protected", protectedEnergy, 0f);
            RecordProofMember("energy", "eligible", eligibleEnergy, 0f);
            RecordProofMember("reward", "stable", stableReward, 0f);
            RecordProofMember("reward", "expires", expiringReward, 5f);

            int foodCount = ctx.ActiveCount(PickupType.Food, PickupSource.Ambient);
            int ambientCoinCount = ctx.ActiveCount(PickupType.Coin, PickupSource.Ambient);
            int shieldCount = ctx.ActiveCount(PickupType.Shield, PickupSource.Ambient);
            int energyCount = ctx.ActiveCount(PickupType.Energy, PickupSource.Ambient);
            int rewardCount = ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward);
            int prefillTotal = ctx.Pickups.Active.Count;
            int ambientStartTotal = checked(
                foodCap +
                (GameConstants.AmbientCoinMaxCount - 1) +
                GameConstants.ShieldMaxCount +
                GameConstants.EnergyMaxCount);

            setupOk &= RequireProofCount(ctx, "food", foodCount, foodCap);
            setupOk &= RequireProofCount(
                ctx, "ambient_coin", ambientCoinCount, GameConstants.AmbientCoinMaxCount - 1);
            setupOk &= RequireProofCount(ctx, "shield", shieldCount, GameConstants.ShieldMaxCount);
            setupOk &= RequireProofCount(ctx, "energy", energyCount, GameConstants.EnergyMaxCount);
            setupOk &= RequireProofCount(ctx, "reward", rewardCount, GameConstants.RewardCoinHardCap);
            setupOk &= RequireProofCount(ctx, "total", prefillTotal, computedBound - 1);
            if (initialRewards.Spawned != GameConstants.RewardCoinHardCap ||
                initialRewards.OverflowForfeited != 0 ||
                overflow.Spawned != 1 ||
                overflow.OverflowForfeited != 1)
            {
                DemoReport.AddFailure(
                    "pickup_proof_reward_batches",
                    "Reward proof must fill the cap and trigger exactly one overflow.",
                    ctx.DemoFrameCount);
                setupOk = false;
            }

            DemoReport.AddPickupProofSetup(
                ctx.DemoFrameCount,
                ctx.State.ElapsedTime,
                computedBound,
                prefillTotal,
                foodCap,
                GameConstants.AmbientCoinMaxCount,
                GameConstants.ShieldMaxCount,
                GameConstants.EnergyMaxCount,
                GameConstants.RewardCoinHardCap,
                ctx.PlayerHerd.LeaderPosition.x,
                ctx.PlayerHerd.LeaderPosition.y,
                earnedRewardPosition.x,
                earnedRewardPosition.y,
                ambientStartTotal,
                ambientStartTotal,
                0,
                setupOk);
        }

        private static bool RequireProofCount(GameContext ctx, string label, int actual, int expected)
        {
            if (actual == expected)
                return true;

            DemoReport.AddFailure(
                "pickup_proof_" + label + "_count",
                label + " proof count was " + actual + "; expected " + expected + ".",
                ctx.DemoFrameCount);
            return false;
        }

        private static bool FillProofStream(
            GameContext ctx,
            PickupType type,
            int target,
            Vector2 position)
        {
            while (ctx.ActiveCount(type, PickupSource.Ambient) < target)
            {
                if (SpawnController.SpawnPickup(
                        ctx.Pickups, type, PickupSource.Ambient, position) == null)
                {
                    return false;
                }
            }
            return true;
        }

        private static void ReleaseProofStreamMembers(
            GameContext ctx,
            PickupType type,
            PickupSource source)
        {
            IReadOnlyList<Pickup> active = ctx.Pickups.Active;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Pickup pickup = active[i];
                if (pickup != null && pickup.Type == type && pickup.Source == source)
                    ctx.Pickups.Release(pickup);
            }
        }

        private static Pickup FindFirstActive(
            IReadOnlyList<Pickup> active,
            PickupType type,
            PickupSource source)
        {
            for (int i = 0; i < active.Count; i++)
            {
                Pickup pickup = active[i];
                if (pickup != null && pickup.Type == type && pickup.Source == source)
                    return pickup;
            }
            return null;
        }

        private static Pickup FindFirstActiveExcept(
            IReadOnlyList<Pickup> active,
            PickupType type,
            PickupSource source,
            Pickup excluded)
        {
            for (int i = 0; i < active.Count; i++)
            {
                Pickup pickup = active[i];
                if (pickup != null && pickup != excluded &&
                    pickup.Type == type && pickup.Source == source)
                {
                    return pickup;
                }
            }
            return null;
        }

        private static bool TryFindProofPosition(
            GameContext ctx,
            float clearance,
            float minimumDistance,
            float maximumDistance,
            int startDirection,
            out Vector2 position)
        {
            Vector2 player = ctx.PlayerHerd.LeaderPosition;
            for (int radiusStep = 0; radiusStep < 4; radiusStep++)
            {
                float distance = Mathf.Lerp(minimumDistance, maximumDistance, radiusStep / 3f);
                for (int offset = 0; offset < 8; offset++)
                {
                    Vector2 direction = PickupStreamProofDirection(startDirection + offset);
                    Vector2 candidate = player + (direction * distance);
                    if (IsSpawnCandidateValid(ctx, candidate, clearance, 60f))
                    {
                        position = candidate;
                        return true;
                    }
                }
            }

            position = default;
            return false;
        }

        internal static int SelectPickupStreamProofDirectionOffset()
        {
            return GameRng.Range(0, 8);
        }

        internal static Vector2 PickupStreamProofDirection(int index)
        {
            const float diagonal = 0.70710677f;
            switch (index & 7)
            {
                case 0: return Vector2.right;
                case 1: return new Vector2(diagonal, diagonal);
                case 2: return Vector2.up;
                case 3: return new Vector2(-diagonal, diagonal);
                case 4: return Vector2.left;
                case 5: return new Vector2(-diagonal, -diagonal);
                case 6: return Vector2.down;
                default: return new Vector2(diagonal, -diagonal);
            }
        }

        private static void RecordProofMember(
            string stream,
            string role,
            Pickup pickup,
            float eligibleAtSeconds)
        {
            if (pickup == null)
                return;

            DemoReport.AddPickupProofMember(
                0,
                0f,
                stream,
                role,
                TypeName(pickup.Type),
                SourceName(pickup.Source),
                pickup.AcquisitionId,
                pickup.PositionPx.x,
                pickup.PositionPx.y,
                pickup.AgeSeconds,
                eligibleAtSeconds);
        }

        private static void ConfigureProofExpectation(
            GameContext ctx,
            PickupStreamId stream,
            Pickup protectedPickup,
            Pickup eligiblePickup)
        {
            ctx.PickupProofExpectations[(int)stream] = new PickupProofExpectation
            {
                Enabled = true,
                Observed = false,
                ProtectedAcquisitionId = protectedPickup.AcquisitionId,
                EligibleAcquisitionId = eligiblePickup.AcquisitionId,
                ProtectedPosition = protectedPickup.PositionPx,
            };
        }

        // ==================== spawn-point finder (shared by pickups + BotManager) ====================
        public Vector2? TryGetValidSpawnPoint(
            GameContext ctx,
            float spreadFactor,
            float clearanceRadius,
            List<Vector2> avoidPoints,
            float avoidRadius,
            float margin,
            int maxAttempts = 30)
        {
            var state = ctx?.State;
            if (state?.ArenaConfig == null) return null;

            Rect arena = ctx.ArenaBoundsPx;

            // Prefer a box around the player first (viewport bias), then the full arena.
            Vector2 center = ctx.PlayerHerd != null
                ? ctx.PlayerHerd.LeaderPosition
                : new Vector2(state.ArenaConfig.Width / 2f, state.ArenaConfig.Height / 2f);

            Vector2 preferredHalfSizePx = DesignViewportSizePx * spreadFactor;
            Rect preferred = IntersectRect(
                new Rect(center.x - preferredHalfSizePx.x, center.y - preferredHalfSizePx.y,
                    preferredHalfSizePx.x * 2f, preferredHalfSizePx.y * 2f),
                arena);

            if (preferred.width > 0f && preferred.height > 0f)
            {
                var hit = FindValidPoint(ctx, preferred, clearanceRadius, avoidPoints, avoidRadius, margin, maxAttempts);
                if (hit.HasValue) return hit;
            }

            return FindValidPoint(ctx, arena, clearanceRadius, avoidPoints, avoidRadius, margin, maxAttempts);
        }

        public static bool IsSpawnCandidateValid(
            GameContext ctx,
            Vector2 candidate,
            float clearanceRadius,
            float arenaInset)
        {
            if (ctx?.State?.ArenaConfig == null)
                return false;

            Rect arena = ctx.ArenaBoundsPx;
            if (candidate.x < arena.xMin + arenaInset || candidate.x > arena.xMax - arenaInset ||
                candidate.y < arena.yMin + arenaInset || candidate.y > arena.yMax - arenaInset)
            {
                return false;
            }

            if (ctx.UsePhysicsObstacles)
                return SpawnHelper.IsPointClearConfig(ctx.State.ArenaConfig, candidate, clearanceRadius);

            return SpawnHelper.IsPointClearRects(ctx.ObstacleRects, candidate);
        }

        /// <summary>
        /// Validates physics-obstacle arenas with the caller's circle clearance, while non-physics
        /// arenas retain their existing padded-rectangle validation. This keeps all callers on the
        /// same deterministic spawn picker while honoring the obstacle representation of each arena.
        /// </summary>
        private static Vector2? FindValidPoint(
            GameContext ctx,
            Rect bounds,
            float clearanceRadius,
            List<Vector2> avoidPoints,
            float avoidRadius,
            float margin,
            int maxAttempts)
        {
            if (ctx.UsePhysicsObstacles && ctx.State?.ArenaConfig != null)
                return SpawnHelper.TryGetValidPointWithObstacleClearance(
                    bounds, ctx.State.ArenaConfig, clearanceRadius, avoidPoints, avoidRadius, margin, maxAttempts);

            return SpawnHelper.TryGetValidPointInBounds(
                bounds, ctx.ObstacleRects, avoidPoints, avoidRadius, margin, maxAttempts);
        }

        private static Rect IntersectRect(Rect a, Rect b)
        {
            float xMin = Mathf.Max(a.xMin, b.xMin);
            float yMin = Mathf.Max(a.yMin, b.yMin);
            float xMax = Mathf.Min(a.xMax, b.xMax);
            float yMax = Mathf.Min(a.yMax, b.yMax);
            if (xMax <= xMin || yMax <= yMin)
                return new Rect(0f, 0f, 0f, 0f);
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }
    }
}
