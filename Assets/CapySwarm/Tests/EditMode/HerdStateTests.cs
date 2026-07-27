namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// The pure herd brain (<see cref="HerdState"/>): arc-length follower placement, the
    /// buffered three-pass separation tick, growth/shrink bookkeeping, and the 500-cap path history.
    /// All coordinates are GAMEPLAY PIXELS (the space the collision math consumes). Expected values
    /// are derived from GameConstants + the DefaultPlayer FormationProfile, NOT read back from the
    /// code under test:
    ///
    ///   • player raw sprite footprint 64px × UniversalCharacterScale 1.5 = rendered 96px (== PlayerBaseline).
    ///   • rowSpacing   = 96 × RowSpacingMult 0.34 × InterimFormationSpacingFactor 1.35 = 44.064 px
    ///   • lateral      = 96 × LateralSpacingMultiplier 0.40 × 1.35                     = 51.84 px
    ///   • followerRadius = 48 × FollowerSeparationMultiplier 0.85 = 40.80 px (separation is not widened)
    ///   • back jitter  = cos(seed·9.7) × 4  → bounded ±4 px along −forward (documented cosmetic noise)
    /// </summary>
    [TestFixture]
    public sealed class HerdStateTests
    {
        // Derived-from-constants expectations (see class summary).
        private const float PlayerRawFootprint = 64f;                                   // capybara PNG dim
        private const float RenderedFootprint = 96f;                                    // 64 × 1.5
        private const float RowSpacing = 96f * 0.34f * GameConstants.InterimFormationSpacingFactor; // 44.064
        private const float FollowerRadius = 48f * GameConstants.FollowerSeparationMultiplier; // 40.8
        private const float BackJitterMax = 4.001f;

        private static HerdState NewPlayerHerd(int followerCount, int herdId = 7)
        {
            var state = new HerdState(isPlayer: true, herdId: herdId, initialFollowerCount: followerCount);
            state.SetFootprints(PlayerRawFootprint, PlayerRawFootprint);
            return state;
        }

        // Build a straight horizontal trail along +X from x=0..length at y=yLine.
        private static HerdState StraightTrailHerd(int followerCount, float length, float yLine, int herdId = 7)
        {
            var state = NewPlayerHerd(followerCount, herdId);
            state.SetDirection(new Vector2(1f, 0f));
            state.SetLeaderPosition(new Vector2(0f, yLine));
            for (int x = 1; x <= length; x++)
                state.Tick(new Vector2(x, yLine));
            return state;
        }

        // ============================ heading contract ============================

        [Test]
        public void SetDirection_KeepsExactZero_AndNormalizesArbitrarilySmallNonZeroHeading()
        {
            var state = NewPlayerHerd(0);

            state.SetDirection(Vector2.zero);
            Assert.That(state.TargetDirection, Is.EqualTo(Vector2.zero));

            state.SetDirection(new Vector2(0.000001f, -0.000002f));
            Vector2 expectedHeading = new Vector2(1f, -2f).normalized;
            Assert.That(Vector2.Distance(state.TargetDirection, expectedHeading), Is.LessThan(1e-5f),
                "an arbitrarily small non-zero input must retain its gameplay heading.");
            Assert.That(state.TargetDirection.magnitude, Is.EqualTo(1f).Within(1e-5f),
                "TargetDirection remains a unit heading rather than storing analog magnitude.");

            state.SetDirection(new Vector2(float.Epsilon, -float.Epsilon));
            Assert.That(Vector2.Distance(state.TargetDirection, new Vector2(1f, -1f).normalized), Is.LessThan(1e-5f),
                "the smallest finite non-zero input must retain its gameplay heading.");
            Assert.That(state.TargetDirection.magnitude, Is.EqualTo(1f).Within(1e-5f));

            state.SetDirection(new Vector2(float.MaxValue, -float.MaxValue * 0.5f));
            Assert.That(Vector2.Distance(state.TargetDirection, new Vector2(1f, -0.5f).normalized), Is.LessThan(1e-5f),
                "large finite inputs must normalize without overflowing.");
            Assert.That(state.TargetDirection.magnitude, Is.EqualTo(1f).Within(1e-5f));
        }

        // ============================ arc-length placement ============================

        [Test]
        public void StraightTrail_CenterFollower_SitsAtArcLengthOffset_OnThePath()
        {
            // 5 followers (Legacy3Flank) → index 3 is (row 1, col 1): centre lane, odd col stagger.
            const float leaderX = 200f;
            const float yLine = 500f;
            var state = StraightTrailHerd(5, leaderX, yLine);

            // distanceBack = row·rowSpacing + (col&1)·rowSpacing·0.12 = 1.12 × rowSpacing.
            float expectedBack = RowSpacing * 1.12f; // 49.35168 px

            Vector2 basePos = state.FollowerBasePosition(3);

            // Centre lane ⇒ zero lateral offset ⇒ the follower lies exactly on the straight trail line.
            Assert.That(basePos.y, Is.EqualTo(yLine).Within(1e-3f),
                "centre-lane follower must sit on the straight trail, not beeline off it");

            // Its arc-length distance back matches the formation offset (± bounded back-jitter only).
            float actualBack = leaderX - basePos.x;
            Assert.That(actualBack, Is.EqualTo(expectedBack).Within(BackJitterMax),
                "follower must trail by the arc-length row offset derived from rowSpacing");
        }

        [Test]
        public void CurvedTrail_Follower_WrapsTheCorner_NotABeeline()
        {
            // L-shaped trail: 200 px along +X, then a short 30 px leg along +Y. A follower 49.35 px
            // back must round the corner onto the horizontal leg (x well below the leader's x); a
            // straight-line beeline would keep it at the leader's x on the vertical leg.
            var state = NewPlayerHerd(5);
            state.SetDirection(new Vector2(1f, 0f));
            state.SetLeaderPosition(new Vector2(0f, 500f));
            for (int x = 1; x <= 200; x++)
                state.Tick(new Vector2(x, 500f));
            for (int dy = 1; dy <= 30; dy++)
                state.Tick(new Vector2(200f, 500f + dy)); // +Y leg (gameplay +Y is "down")

            // Recompute with the final heading pinned to the vertical leg.
            state.SetDirection(new Vector2(0f, 1f));
            state.Tick(new Vector2(200f, 530f));

            Vector2 basePos = state.FollowerBasePosition(3);

            // distanceBack 49.35: 30 px down the vertical leg to the corner (200,500), then ~19.35 px
            // back along the horizontal leg → x ≈ 180.6. A beeline stays at x ≈ 200.
            Assert.That(basePos.x, Is.LessThan(197f),
                "follower must follow the path around the corner, not beeline straight back");
            Assert.That(basePos.y, Is.EqualTo(500f).Within(BackJitterMax),
                "after wrapping the corner the follower rides the horizontal leg (y ≈ 500)");
        }

        [Test]
        public void FormationSpacing_BothAxes_IncludeInterimSpacingFactor()
        {
            // GetRowSpacingPx and GetLateralSpacing (both private) each multiply their base spacing by
            // GameConstants.InterimFormationSpacingFactor. Prove BOTH axes carry it, observed through
            // follower geometry on a straight +X trail (forward = (1,0) ⇒ right = (0,1)): a follower's
            // trailing distance is the row axis; its perpendicular +Y offset is the lateral axis.
            const float leaderX = 400f;
            const float yLine = 500f;
            var state = StraightTrailHerd(5, leaderX, yLine);

            // Row axis: centre-lane follower (index 3, col 1 ⇒ zero lateral) trails by 1.12 × rowSpacing;
            // RowSpacing already folds in the factor, so a spacing path missing the factor fails here.
            Vector2 centre = state.FollowerBasePosition(3);
            Assert.That(leaderX - centre.x, Is.EqualTo(RowSpacing * 1.12f).Within(BackJitterMax),
                "row spacing must include InterimFormationSpacingFactor");

            // Lateral axis: index 1 (row 0, col 2 ⇒ lane +1) sits one lateral step off the trail line
            // along +Y. Expected = rendered 96 × LateralSpacingMultiplier × DefaultPlayer.LateralSpacingMult
            // × factor; the seed-based lateral jitter is bounded to ±8% of that step.
            float expectedLateral = RenderedFootprint
                * GameConstants.LateralSpacingMultiplier
                * FormationProfile.DefaultPlayer.LateralSpacingMult
                * GameConstants.InterimFormationSpacingFactor;
            Vector2 flank = state.FollowerBasePosition(1);
            Assert.That(flank.y - yLine, Is.EqualTo(expectedLateral).Within(expectedLateral * 0.08f + 1e-3f),
                "lateral spacing must include InterimFormationSpacingFactor");
        }

        // ============================ buffered separation ============================

        [Test]
        public void SeparationPass_IsBuffered_SymmetricPairGetsEqualAndOppositeNudges()
        {
            // Two grid-adjacent followers 39.8 px apart (overlap 1.0 px < followerRadius 40.8). Nudge
            // magnitude = overlap 1.0 × SeparationNudgeStrength 2.0 = 2.0 px (BELOW the 4 px clamp).
            //
            // Buffered ⇒ each nudge is computed from the other's ORIGINAL base ⇒ equal & opposite ±2.
            // Interleaved (move A, then read A) ⇒ B would be >40.8 from the moved A ⇒ nudge_B = 0.
            // So equal-and-opposite ±2 is the discriminator that proves compute-then-apply.
            var state = NewPlayerHerd(0);

            var bases = new[] { new Vector2(0f, 0f), new Vector2(39.8f, 0f) };
            var rows = new[] { 1, 1 };
            var cols = new[] { 0, 1 };
            var nudges = new Vector2[2];
            state.RunSeparationForTest(bases, rows, cols, 3, new Vector2(1e4f, 1e4f), nudges);

            Assert.That(nudges[0].x, Is.EqualTo(-2f).Within(0.05f));
            Assert.That(nudges[0].y, Is.EqualTo(0f).Within(0.05f));
            Assert.That(nudges[1].x, Is.EqualTo(2f).Within(0.05f));
            Assert.That(nudges[1].y, Is.EqualTo(0f).Within(0.05f));
        }

        [Test]
        public void SeparationPass_ClampsNudgeToSizeAwareMax()
        {
            // Heavy overlap (10 px apart ⇒ raw nudge 30.8 × 2 = 61.6 px) must clamp to
            // SeparationMaxNudge 4 × formationScale 1.0 = 4 px.
            var state = NewPlayerHerd(0);

            var bases = new[] { new Vector2(0f, 0f), new Vector2(10f, 0f) };
            var rows = new[] { 1, 1 };
            var cols = new[] { 0, 1 };
            var nudges = new Vector2[2];
            state.RunSeparationForTest(bases, rows, cols, 3, new Vector2(1e4f, 1e4f), nudges);

            Assert.That(nudges[0].magnitude, Is.EqualTo(4f).Within(1e-3f));
            Assert.That(nudges[1].magnitude, Is.EqualTo(4f).Within(1e-3f));
        }

        [Test]
        public void Tick_Separation_IsComputeThenApply_NotInterleaved()
        {
            // A degenerate (zero-length) trail piles every follower on the leader ⇒ maximal overlap ⇒
            // separation fires. The buffered discipline means Target == Base + Nudge exactly for all.
            var state = NewPlayerHerd(10);
            state.SetLeaderPosition(new Vector2(100f, 100f));
            state.Tick(new Vector2(100f, 100f));

            bool anyNudge = false;
            for (int i = 0; i < state.FollowerCount; i++)
            {
                Vector2 basePos = state.FollowerBasePosition(i);
                Vector2 nudge = state.FollowerNudge(i);
                Vector2 target = state.GetFollowerTarget(i);

                Assert.That(target.x, Is.EqualTo(basePos.x + nudge.x).Within(1e-3f), $"follower {i} X");
                Assert.That(target.y, Is.EqualTo(basePos.y + nudge.y).Within(1e-3f), $"follower {i} Y");

                if (nudge.sqrMagnitude > 1e-4f)
                    anyNudge = true;
            }

            Assert.IsTrue(anyNudge, "a collision-prone pile must produce at least one separation nudge");
        }

        // ============================ growth / shrink ============================

        [Test]
        public void Grow_AddsFollowerAtTrailArcLengthPosition()
        {
            const float leaderX = 200f;
            const float yLine = 500f;
            var state = StraightTrailHerd(3, leaderX, yLine);
            Assert.That(state.FollowerCount, Is.EqualTo(3));

            state.Grow(1); // new follower is index 3 → (row 1, col 1), centre lane.
            Assert.That(state.FollowerCount, Is.EqualTo(4));
            Assert.That(state.TotalSize, Is.EqualTo(5));

            Vector2 spawn = state.ComputeFollowerSpawnPosition(3);
            float expectedBack = RowSpacing * 1.12f;

            Assert.That(spawn.y, Is.EqualTo(yLine).Within(1e-3f),
                "a grown follower spawns onto the trail, not at the origin/leader");
            Assert.That(leaderX - spawn.x, Is.EqualTo(expectedBack).Within(BackJitterMax),
                "the grown follower spawns at its arc-length row offset along the trail");
        }

        [Test]
        public void Shrink_NeverRemovesHero_SurvivesAtSizeOne()
        {
            var state = NewPlayerHerd(0);
            state.Grow(2);
            Assert.That(state.TotalSize, Is.EqualTo(3));

            state.Shrink(5); // over-shrink
            Assert.That(state.FollowerCount, Is.EqualTo(0));
            Assert.That(state.TotalSize, Is.EqualTo(1), "the permanent hero is never removed");
        }

        // ============================ path history ============================

        [Test]
        public void PathHistory_IsSeededFull_AndInsertsMostRecentAtFront()
        {
            var state = NewPlayerHerd(0);
            // Constructor seeds a full 500-entry history so followers never beeline from origin.
            Assert.That(state.PathHistoryCount, Is.EqualTo(HerdState.PathHistoryMax));

            var p = new Vector2(123f, 456f);
            state.Tick(p);
            Assert.That(state.PathHistoryAt(0), Is.EqualTo(p), "the newest leader position is inserted at index 0");
        }

        [Test]
        public void PathHistory_IsCappedAt500_UnderSustainedTicking()
        {
            var state = NewPlayerHerd(0);
            for (int i = 0; i < 600; i++)
                state.Tick(new Vector2(i, 0f));
            Assert.That(state.PathHistoryCount, Is.EqualTo(HerdState.PathHistoryMax),
                "path history is bounded to PathHistoryMax (oldest points drop off the tail)");
        }

        // ============================ footprints / radii ============================

        [Test]
        public void SetFootprints_RendersPlayerFootprintToBaseline()
        {
            var state = NewPlayerHerd(0);
            // raw 64 × UniversalCharacterScale 1.5 × sizeMult 1.0 = 96 = PlayerBaseline.
            Assert.That(state.LeaderRenderedFootprintPx, Is.EqualTo(RenderedFootprint).Within(1e-3f));
            Assert.That(state.FollowerRenderedFootprintPx, Is.EqualTo(RenderedFootprint).Within(1e-3f));
        }

        [Test]
        public void EffectiveRadii_MatchGameConstantsForDefaultPlayer()
        {
            var state = NewPlayerHerd(0); // collisionScale = 1

            Assert.That(state.EffectiveCollisionRadius, Is.EqualTo(GameConstants.SegmentRadius).Within(1e-3f));
            Assert.That(state.GetEffectiveLeaderRadius(), Is.EqualTo(GameConstants.LeaderDetectionRadius).Within(1e-3f));
            Assert.That(state.GetEffectiveFoodRadius(),
                Is.EqualTo(GameConstants.LeaderDetectionRadius + GameConstants.FoodCollisionRadius).Within(1e-3f));
            Assert.That(state.GetEffectiveCoinRadius(),
                Is.EqualTo(GameConstants.LeaderDetectionRadius + GameConstants.CoinCollisionRadius).Within(1e-3f));
        }

        // ============================ knockback ============================

        [Test]
        public void NudgeLeaderTo_ShiftsWholeHerdByDelta_NoSnap()
        {
            var state = StraightTrailHerd(5, 200f, 500f);
            Vector2 leaderBefore = state.LeaderPosition;
            Vector2 followerBefore = state.GetFollowerTarget(3);

            var delta = new Vector2(25f, -40f);
            state.NudgeLeaderTo(leaderBefore + delta);

            Assert.That(state.LeaderPosition, Is.EqualTo(leaderBefore + delta));
            Vector2 followerAfter = state.GetFollowerTarget(3);
            Assert.That(followerAfter.x, Is.EqualTo(followerBefore.x + delta.x).Within(1e-3f),
                "knockback shifts followers by the same delta (herd moves together, no snap)");
            Assert.That(followerAfter.y, Is.EqualTo(followerBefore.y + delta.y).Within(1e-3f));
        }
    }
}
