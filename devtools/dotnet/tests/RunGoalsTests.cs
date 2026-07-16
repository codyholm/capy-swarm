namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using Assert = NUnit.Framework.Assert;
    using CollectionAssert = NUnit.Framework.CollectionAssert;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using Random = System.Random;

    /// <summary>
    /// The pure run-goal engine (seeded selection, live progress, and completion latch) in
    /// <see cref="RunGoals"/>/<see cref="RunGoal"/>. Runtime wiring, telemetry, and coin bonuses are
    /// covered separately by RunGoalsOrchestratorTests.
    /// </summary>
    [TestSuite]
    public class RunGoalsTests
    {
        private sealed class ScriptedRandom : Random
        {
            private readonly int[] _results;
            private int _nextResult;

            public ScriptedRandom(params int[] results)
            {
                _results = results;
            }

            public List<(int MinValue, int MaxValue)> Calls { get; } = new List<(int, int)>();

            public override int Next(int minValue, int maxValue)
            {
                Calls.Add((minValue, maxValue));
                if (_nextResult >= _results.Length)
                    throw new InvalidOperationException("No scripted result remains for this RNG draw.");

                int result = _results[_nextResult++];
                if (result < minValue || result >= maxValue)
                    throw new InvalidOperationException($"Scripted result {result} is outside [{minValue}, {maxValue}).");

                return result;
            }
        }

        private static Mission Mission(
            string id,
            MissionType type,
            int target,
            GameMode? mode = null,
            ArenaId? arenaId = null)
        {
            return new Mission
            {
                Id = id,
                Title = id,
                Description = id,
                Type = type,
                Target = target,
                Mode = mode,
                ArenaId = arenaId,
            };
        }

        // ==================== seeded selection ====================

        [TestCase]
        public void SelectGoals_SameSeedAndState_ProducesSameOrderedIds()
        {
            var stateA = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };
            var stateB = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };

            var goalsA = RunGoals.SelectGoals(stateA, new Random(42)).Select(g => g.Id).ToList();
            var goalsB = RunGoals.SelectGoals(stateB, new Random(42)).Select(g => g.Id).ToList();

            CollectionAssert.AreEqual(goalsA, goalsB);
        }

        [TestCase]
        public void SelectGoals_Seeds42And43_ProduceDifferentMembership()
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };

            var seed42Membership = RunGoals.SelectGoals(state, new Random(42))
                .Select(g => g.Id)
                .OrderBy(id => id)
                .ToList();
            var seed43Membership = RunGoals.SelectGoals(state, new Random(43))
                .Select(g => g.Id)
                .OrderBy(id => id)
                .ToList();

            Assert.IsFalse(seed42Membership.SequenceEqual(seed43Membership),
                "named seeds must change selected membership, not merely reorder the same three goals.");
        }

        [TestCase]
        public void SelectGoals_ReturnsDistinctAxes_AndNeverExceedsMaximum()
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };

            var goals = RunGoals.SelectGoals(state, new Random(42));

            Assert.AreEqual(RunGoals.MaxActiveGoals, goals.Count);
            Assert.AreEqual(goals.Count, goals.Select(g => g.Type).Distinct().Count());
        }

        [TestCase]
        public void SelectGoalsFromCatalog_AppliesModeAndArenaEligibility()
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };
            var catalog = new List<Mission>
            {
                Mission("arcade_score", MissionType.Score, 100, mode: GameMode.Arcade),
                Mission("mall_score", MissionType.Score, 100, arenaId: ArenaId.Mall),
                Mission("backrooms_herd", MissionType.HerdSize, 10, arenaId: ArenaId.Backrooms),
                Mission("any_herd", MissionType.HerdSize, 10),
                Mission("endless_bots", MissionType.BotsDefeated, 1, mode: GameMode.Endless),
            };

            var goals = RunGoals.SelectGoalsFromCatalog(state, new Random(7), catalog, maxGoals: 5);
            var selectedIds = goals.Select(g => g.Id).ToList();

            CollectionAssert.AreEquivalent(new[] { "mall_score", "any_herd", "endless_bots" }, selectedIds);
            Assert.IsFalse(selectedIds.Contains("arcade_score"));
            Assert.IsFalse(selectedIds.Contains("backrooms_herd"));
        }

        [TestCase]
        public void SelectGoalsFromCatalog_TwoUnmetMissionsOnOneAxis_RetainsFirstCatalogMission()
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };
            var catalog = new List<Mission>
            {
                Mission("score_first", MissionType.Score, 100),
                Mission("score_second", MissionType.Score, 200),
                Mission("herd", MissionType.HerdSize, 10),
            };
            var rng = new ScriptedRandom(0, 1);

            var goals = RunGoals.SelectGoalsFromCatalog(state, rng, catalog, maxGoals: 2);
            RunGoal scoreGoal = goals.Single(g => g.Type == MissionType.Score);

            Assert.IsTrue(ReferenceEquals(catalog[0], scoreGoal.Mission));
            Assert.AreEqual("score_first", scoreGoal.Id);
            Assert.IsFalse(goals.Any(g => g.Id == "score_second"));
        }

        [TestCase]
        public void SelectGoals_SkipsAnAlreadyMetMissionForNextOneOnTheSameAxis()
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall, MaxHerdSize = 30 };

            var goals = RunGoals.SelectGoals(state, new Random(42), maxGoals: 5);

            Assert.IsTrue(goals.Any(g => g.Id == "herd_50_any"));
            Assert.IsFalse(goals.Any(g => g.Id == "herd_25_any"));
        }

        [TestCase]
        public void SelectGoals_FullyMetAxesDisappear()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                ArenaId = ArenaId.Mall,
                BotsDefeated = 999,
            };

            var goals = RunGoals.SelectGoals(state, new Random(42), maxGoals: 5);

            Assert.AreEqual(3, goals.Count);
            Assert.IsFalse(goals.Any(g => g.Type == MissionType.Score));
            Assert.IsFalse(goals.Any(g => g.Type == MissionType.BotsDefeated));
            CollectionAssert.AreEquivalent(
                new[] { MissionType.HerdSize, MissionType.Coins, MissionType.TimeSurvived },
                goals.Select(g => g.Type).ToList());
        }

        [TestCase]
        public void SelectGoals_FewerThanMaximum_WhenOnlyTwoAxesRemainEligible()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                ArenaId = ArenaId.Mall,
                BotsDefeated = 999,
                CoinPickupsCollected = 999,
            };

            var goals = RunGoals.SelectGoals(state, new Random(42));

            Assert.AreEqual(2, goals.Count);
            CollectionAssert.AreEquivalent(
                new[] { MissionType.HerdSize, MissionType.TimeSurvived },
                goals.Select(g => g.Type).ToList());
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void SelectGoals_NonPositiveMaximum_ReturnsEmptyWithoutDrawing(int maxGoals)
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };
            var rng = new ScriptedRandom();

            var goals = RunGoals.SelectGoals(state, rng, maxGoals);

            Assert.AreEqual(0, goals.Count);
            Assert.AreEqual(0, rng.Calls.Count);
        }

        [TestCase]
        public void SelectGoals_NullState_ReturnsEmptyWithoutDrawing()
        {
            var rng = new ScriptedRandom();

            var goals = RunGoals.SelectGoals(null, rng);

            Assert.AreEqual(0, goals.Count);
            Assert.AreEqual(0, rng.Calls.Count);
        }

        [TestCase]
        public void SelectGoalsFromCatalog_UsesExactPartialFisherYatesDrawsIncludingSingleton()
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };
            var catalog = new List<Mission>
            {
                Mission("score", MissionType.Score, 100),
                Mission("herd", MissionType.HerdSize, 10),
                Mission("bots", MissionType.BotsDefeated, 1),
            };
            var originalCatalogOrder = catalog.Select(m => m.Id).ToList();
            var rng = new ScriptedRandom(2, 2, 2);

            var goals = RunGoals.SelectGoalsFromCatalog(state, rng, catalog, maxGoals: 9);

            CollectionAssert.AreEqual(new[] { "bots", "score", "herd" }, goals.Select(g => g.Id).ToList());
            CollectionAssert.AreEqual(
                new[] { (0, 3), (1, 3), (2, 3) },
                rng.Calls.Select(call => (call.MinValue, call.MaxValue)).ToList());
            CollectionAssert.AreEqual(originalCatalogOrder, catalog.Select(m => m.Id).ToList(),
                "selection must shuffle a local candidate list, not the supplied catalog.");
        }

        [TestCase]
        public void SelectGoalsFromCatalog_FiveCandidatesCappedAtThree_UsesExactlyThreeDraws()
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };
            var catalog = new List<Mission>
            {
                Mission("score", MissionType.Score, 100),
                Mission("herd", MissionType.HerdSize, 10),
                Mission("bots", MissionType.BotsDefeated, 1),
                Mission("coins", MissionType.Coins, 1),
                Mission("time", MissionType.TimeSurvived, 1),
            };
            var rng = new ScriptedRandom(4, 4, 4);

            var goals = RunGoals.SelectGoalsFromCatalog(state, rng, catalog, maxGoals: 3);

            CollectionAssert.AreEqual(new[] { "time", "score", "herd" }, goals.Select(g => g.Id).ToList());
            Assert.AreEqual(3, rng.Calls.Count);
            CollectionAssert.AreEqual(
                new[] { (0, 5), (1, 5), (2, 5) },
                rng.Calls.Select(call => (call.MinValue, call.MaxValue)).ToList());
        }

        [TestCase]
        public void SelectGoalsFromCatalog_SingleCandidate_StillDrawsZeroToOne()
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };
            var catalog = new List<Mission>
            {
                Mission("herd", MissionType.HerdSize, 10),
            };
            var rng = new ScriptedRandom(0);

            var goals = RunGoals.SelectGoalsFromCatalog(state, rng, catalog, maxGoals: 3);

            Assert.AreEqual(1, goals.Count);
            Assert.IsTrue(ReferenceEquals(catalog[0], goals[0].Mission));
            Assert.AreEqual(1, rng.Calls.Count);
            CollectionAssert.AreEqual(
                new[] { (0, 1) },
                rng.Calls.Select(call => (call.MinValue, call.MaxValue)).ToList());
        }

        // ==================== completion latch ====================

        [TestCase]
        public void EvaluateProgress_BelowThreshold_ReturnsEmpty_GoalNotCompleted()
        {
            var state = new RoundState { Mode = GameMode.Endless, MaxHerdSize = 24 };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "herd_25_any"));

            var newlyCompleted = RunGoals.EvaluateProgress(new[] { goal }, state);

            AssertInt(newlyCompleted.Count).IsEqual(0);
            AssertBool(goal.Completed).IsFalse();
        }

        [TestCase]
        public void EvaluateProgress_CrossingThreshold_LatchesOnceAndReturnsTheGoal()
        {
            var state = new RoundState { Mode = GameMode.Endless, MaxHerdSize = 25 };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "herd_25_any"));

            var newlyCompleted = RunGoals.EvaluateProgress(new[] { goal }, state);

            AssertInt(newlyCompleted.Count).IsEqual(1);
            AssertString(newlyCompleted[0].Id).IsEqual("herd_25_any");
            AssertBool(goal.Completed).IsTrue();
        }

        [TestCase]
        public void EvaluateProgress_AlreadyCompleted_NeverReFires_EvenAsStatKeepsGrowing()
        {
            var state = new RoundState { Mode = GameMode.Endless, MaxHerdSize = 25 };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "herd_25_any"));

            RunGoals.EvaluateProgress(new[] { goal }, state); // first crossing -- latches

            state.MaxHerdSize = 999; // stat keeps growing after completion, as it does every round
            var secondCall = RunGoals.EvaluateProgress(new[] { goal }, state);

            AssertInt(secondCall.Count).IsEqual(0);
            AssertBool(goal.Completed).IsTrue();
        }

        [TestCase]
        public void EvaluateProgress_NullGoalsOrState_ReturnsEmpty_DoesNotThrow()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "herd_25_any"));

            AssertInt(RunGoals.EvaluateProgress(null, state).Count).IsEqual(0);
            AssertInt(RunGoals.EvaluateProgress(new[] { goal }, null).Count).IsEqual(0);
        }

        // ==================== RunGoal.CurrentValue / IsMet mirror Missions' switch ====================

        [TestCase]
        public void CurrentValue_ScoreAxis_UsesCalculatedScore_NotFinalScoreField()
        {
            var state = new RoundState { MaxHerdSize = 10, BotsDefeated = 2 };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "score_500_any"));

            AssertInt(goal.CurrentValue(state)).IsEqual(GameConstants.CalculateScore(10, 2));
        }

        [TestCase]
        public void CurrentValue_TimeSurvivedAxis_TruncatesElapsedTime_WithoutChangingTheCrossingInstant()
        {
            var goal = new RunGoal(Missions.All.First(m => m.Id == "endless_60s"));

            AssertInt(goal.CurrentValue(new RoundState { ElapsedTime = 59.9f })).IsEqual(59);
            AssertBool(goal.IsMet(new RoundState { ElapsedTime = 59.9f })).IsFalse();
            AssertBool(goal.IsMet(new RoundState { ElapsedTime = 60.0f })).IsTrue();
        }

        [TestCase]
        public void CurrentValue_CoinsAxis_UsesPickupCount_NotBankableCoinTotal()
        {
            var state = new RoundState
            {
                CoinsCollected = 100,
                CoinPickupsCollected = 39,
            };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "coins_40_any"));

            AssertInt(goal.CurrentValue(state)).IsEqual(39);
            AssertBool(goal.IsMet(state)).IsFalse();

            state.CoinPickupsCollected = 40;

            AssertInt(goal.CurrentValue(state)).IsEqual(40);
            AssertBool(goal.IsMet(state)).IsTrue();
        }
    }
}
