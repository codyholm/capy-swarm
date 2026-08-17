using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CapySwarm.Game;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Types;

namespace CapySwarm.Tests
{
    [TestFixture]
    public sealed class GameplayHarnessTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Scene gameScene = SceneManager.GetSceneByPath(GameplayHarnessSupport.ScenePath);
            if (gameScene.IsValid() && gameScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(gameScene);

            GameplayHarnessSupport.ResetHarnessStatics();
        }

        [UnityTest]
        public IEnumerator RunSeededDemo()
        {
            string rawArgs = Environment.GetEnvironmentVariable(CapyDemoArgsProvider.EnvironmentVariableName);
            if (string.IsNullOrWhiteSpace(rawArgs))
            {
                Assert.Ignore($"{CapyDemoArgsProvider.EnvironmentVariableName} is unset; gameplay suite owns this harness test.");
                yield break;
            }

            string reportPath = GameplayHarnessSupport.GetReportPathOrFail(rawArgs);
            int runSeconds = GameplayHarnessSupport.GetRunSeconds(rawArgs);
            bool allowEarlyEnd = GameplayHarnessSupport.AllowEarlyEnd(rawArgs);

            var result = new GameplayHarnessSupport.HarnessRunResult();
            yield return GameplayHarnessSupport.RunSeededDemoOnce(rawArgs, runSeconds, reportPath, result);

            Assert.IsTrue(File.Exists(reportPath), $"demo report should exist at {reportPath}");
            GameplayHarnessSupport.AssertRunReport(
                result.ReportJson,
                rawArgs,
                reportPath,
                allowEarlyEnd);
        }

        [UnityTest]
        public IEnumerator RestartRound_ClearsGroundLifecycleAndSchedulerState()
        {
            GameplayHarnessSupport.ResetHarnessStatics();

            var load = SceneManager.LoadSceneAsync(
                GameplayHarnessSupport.ScenePath,
                LoadSceneMode.Additive);
            Assert.IsNotNull(load);
            yield return load;
            yield return null;

            GameController controller = UnityEngine.Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(controller);
            GameContext oldContext = controller.Context;
            PickupStreamDefinition coinDefinition = oldContext.GetPickupStreamDefinition(
                PickupStreamId.AmbientCoin);
            Assert.IsTrue(oldContext.PickupStreams.TryBeginOpportunity(
                coinDefinition,
                coinDefinition.CadenceSeconds,
                out int pending));
            Assert.AreEqual(coinDefinition.RequestCount, pending);

            Pickup oldReward = SpawnController.SpawnPickup(
                oldContext.Pickups,
                PickupType.Coin,
                PickupSource.BattleReward,
                controller.PlayerHerd.LeaderPosition);
            oldReward.AgeSeconds = 45f;
            oldContext.State.CoinPickupsCollected = 2;
            oldContext.State.CoinsCollected = 2;

            controller.RestartRound();

            GameContext restarted = controller.Context;
            Assert.AreNotSame(oldContext, restarted);
            Assert.IsFalse(restarted.Pickups.IsActive(oldReward));
            Assert.AreEqual(2, oldContext.State.CoinPickupsCollected,
                "restart must not rewrite the completed round's collected-pickup result");
            Assert.AreEqual(2, oldContext.State.CoinsCollected,
                "restart must not rewrite the completed round's bankable result");
            Assert.AreEqual(0, restarted.State.CoinPickupsCollected);
            Assert.AreEqual(0, restarted.State.CoinsCollected);

            Assert.AreEqual(0, restarted.PickupStreams.GetPending(PickupStreamId.Food));
            Assert.AreEqual(0, restarted.PickupStreams.GetPending(PickupStreamId.AmbientCoin));
            Assert.AreEqual(0, restarted.PickupStreams.GetPending(PickupStreamId.Shield));
            Assert.AreEqual(0, restarted.PickupStreams.GetPending(PickupStreamId.Energy));

            for (int i = 0; i < restarted.Pickups.Active.Count; i++)
            {
                Pickup pickup = restarted.Pickups.Active[i];
                Assert.AreEqual(PickupType.Food, pickup.Type,
                    "fresh round bootstrap should contain only initial Food");
                Assert.AreEqual(PickupSource.Ambient, pickup.Source);
                Assert.AreEqual(0f, pickup.AgeSeconds);
            }

            yield break;
        }

        [Test]
        public void PickupStreamProofFlag_ParsesAndHarnessResetClearsProvider()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_pickup_stream_proof");
            Assert.IsTrue(DemoMode.PickupStreamProof());

            GameplayHarnessSupport.ResetHarnessStatics();

            Assert.IsFalse(DemoMode.PickupStreamProof());
        }

        [TestCase("food")]
        [TestCase("ambient_coin")]
        [TestCase("shield")]
        [TestCase("energy")]
        [TestCase("reward_overflow")]
        [TestCase("reward_expiry")]
        [TestCase("food_observation")]
        [TestCase("ambient_coin_observation")]
        [TestCase("shield_observation")]
        [TestCase("energy_observation")]
        public void PickupProofValidator_RejectsEachMissingRequiredAction(string omittedAction)
        {
            string report = BuildPickupProofReducerFixture(omittedAction);

            Assert.Throws<AssertionException>(() => GameplayHarnessSupport.AssertPickupProofReport(report));
        }

        [Test]
        public void PickupProofValidator_AcceptsCompleteOrderedFixture()
        {
            string report = BuildPickupProofReducerFixture(omittedAction: null);

            Assert.DoesNotThrow(() => GameplayHarnessSupport.AssertPickupProofReport(report));
        }

        [TestCase("pending_before")]
        [TestCase("attempted")]
        [TestCase("pending_after")]
        [TestCase("stream_active")]
        [TestCase("source_active")]
        [TestCase("total_active")]
        [TestCase("reward_active_before")]
        [TestCase("lifecycle_total_before")]
        [TestCase("protected_active")]
        [TestCase("replacement_origin")]
        [TestCase("capture_subject")]
        [TestCase("capture_position")]
        [TestCase("reward_origin")]
        public void PickupProofValidator_RejectsAccountingAndIdentityCorruption(string corruption)
        {
            string report = BuildPickupProofReducerFixture(
                omittedAction: null,
                corruption: corruption);

            Assert.Throws<AssertionException>(() => GameplayHarnessSupport.AssertPickupProofReport(report));
        }

        [Test]
        public void PickupProofValidator_RejectsNegativePending()
        {
            string report = BuildPickupProofReducerFixture(null, "negative_pending");

            AssertionException error = Assert.Throws<AssertionException>(
                () => GameplayHarnessSupport.AssertPickupProofReport(report));
            StringAssert.Contains("pending_before cannot be negative", error.Message);
        }

        [Test]
        public void PickupProofValidator_RejectsOverResolution()
        {
            string report = BuildPickupProofReducerFixture(null, "over_resolution");

            AssertionException error = Assert.Throws<AssertionException>(
                () => GameplayHarnessSupport.AssertPickupProofReport(report));
            StringAssert.Contains("cannot resolve more units", error.Message);
        }

        [Test]
        public void PickupProofValidator_RejectsRewardExpiryBeforeBound()
        {
            string report = BuildPickupProofReducerFixture(null, "expiry_before_bound");

            AssertionException error = Assert.Throws<AssertionException>(
                () => GameplayHarnessSupport.AssertPickupProofReport(report));
            StringAssert.Contains("must be reached before ordinary reward expiry", error.Message);
        }

        [Test]
        public void RunCompletionValidator_RejectsMateriallyShortRun()
        {
            string report = BuildRunReportFixture(runSeconds: 12, reachedSeconds: 6.4f);

            AssertionException error = Assert.Throws<AssertionException>(
                () => GameplayHarnessSupport.AssertRunReachedRequestedDuration(report, "fixture"));
            StringAssert.Contains("requested 12s", error.Message);
            StringAssert.Contains("reached 6.4s", error.Message);
            StringAssert.Contains("short by 5.6s", error.Message);
        }

        [Test]
        public void EarlyEndFlag_ParsesOnlyTheExplicitHarnessToken()
        {
            Assert.IsTrue(GameplayHarnessSupport.AllowEarlyEnd("--demo --demo_allow_early_end"));
            Assert.IsFalse(GameplayHarnessSupport.AllowEarlyEnd("--demo --demo_no_screenshots"));
        }

        [Test]
        public void RunCompletionValidator_AcceptsGameOverOnlyWithCompleteSummary()
        {
            string report = BuildRunReportFixture(
                runSeconds: 50,
                reachedSeconds: 12,
                endReason: "game_over",
                includeFinalSummary: true);

            Assert.DoesNotThrow(() => GameplayHarnessSupport.AssertRunReachedRequestedDuration(
                report, "fixture", allowEarlyEnd: true));
            Assert.Throws<AssertionException>(() => GameplayHarnessSupport.AssertRunReachedRequestedDuration(
                report, "fixture", allowEarlyEnd: false));
        }

        [Test]
        public void RunReportValidator_AllowEarlyEnd_AcceptsDurationCompleteWithoutGameOverMetadata()
        {
            string report = BuildRunReportFixture(
                runSeconds: 12,
                reachedSeconds: 12f,
                endReason: "duration");
            string args = "--demo --demo_arena=mall --demo_mode=endless --demo_seed=42 --demo_allow_early_end";

            Assert.DoesNotThrow(() => GameplayHarnessSupport.AssertRunReport(
                report, args, "fixture", allowEarlyEnd: true));
        }

        [Test]
        public void RunCompletionValidator_RejectsGameOverMissingSummaryOrFailures()
        {
            string missingSummary = BuildRunReportFixture(
                runSeconds: 50,
                reachedSeconds: 12,
                endReason: "game_over",
                includeFinalSummary: false);
            Assert.Throws<AssertionException>(() => GameplayHarnessSupport.AssertRunReachedRequestedDuration(
                missingSummary, "fixture", allowEarlyEnd: true));

            string withFailures = BuildRunReportFixture(
                runSeconds: 50,
                reachedSeconds: 12,
                endReason: "game_over",
                includeFinalSummary: true,
                assertionFailures: 1);
            Assert.Throws<AssertionException>(() => GameplayHarnessSupport.AssertRunReachedRequestedDuration(
                withFailures, "fixture", allowEarlyEnd: true));
        }

        [Test]
        public void EarlyEndMetadataValidator_RejectsWrongModeOrSeed()
        {
            string report = BuildRunReportFixture(
                runSeconds: 50,
                reachedSeconds: 12,
                endReason: "game_over",
                includeFinalSummary: true);
            string validArgs = "--demo --demo_arena=mall --demo_mode=endless --demo_seed=42 --demo_allow_early_end";
            Assert.DoesNotThrow(() => GameplayHarnessSupport.AssertEarlyEndMetadata(report, validArgs, "fixture"));

            string wrongMode = "--demo --demo_arena=mall --demo_mode=arcade --demo_seed=42 --demo_allow_early_end";
            Assert.Throws<AssertionException>(() => GameplayHarnessSupport.AssertEarlyEndMetadata(report, wrongMode, "fixture"));

            string wrongSeed = "--demo --demo_arena=mall --demo_mode=endless --demo_seed=7 --demo_allow_early_end";
            Assert.Throws<AssertionException>(() => GameplayHarnessSupport.AssertEarlyEndMetadata(report, wrongSeed, "fixture"));
        }

        [Test]
        public void RunCompletionValidator_RejectsShortfallJustPastTolerance()
        {
            float reachedSeconds = 12f - (1.5f / 60f);
            string report = BuildRunReportFixture(runSeconds: 12, reachedSeconds: reachedSeconds);

            Assert.Throws<AssertionException>(
                () => GameplayHarnessSupport.AssertRunReachedRequestedDuration(report, "fixture"));
        }

        [Test]
        public void RunCompletionValidator_RejectsReportWithNoTimestampedSnapshot()
        {
            string report = BuildRunReportFixture(runSeconds: 12, reachedSeconds: 12f, includeSnapshots: false);

            AssertionException error = Assert.Throws<AssertionException>(
                () => GameplayHarnessSupport.AssertRunReachedRequestedDuration(report, "fixture"));
            StringAssert.Contains("no timestamped snapshot", error.Message);
        }

        // 12s is the gameplay suite and determinism check default, 16s is the ability smoke
        // suite, and 24s is the pickup stream proof run.
        [TestCase(12)]
        [TestCase(16)]
        [TestCase(24)]
        public void RunCompletionValidator_AcceptsDocumentedDurationsWithOvershoot(int runSeconds)
        {
            float reachedSeconds = runSeconds + (1f / 60f);
            string report = BuildRunReportFixture(runSeconds, reachedSeconds);

            Assert.DoesNotThrow(() => GameplayHarnessSupport.AssertRunReachedRequestedDuration(report, "fixture"));
        }

        [TestCase(12)]
        [TestCase(16)]
        [TestCase(24)]
        public void RunCompletionValidator_AcceptsDocumentedDurationsAtSubStepUndershoot(int runSeconds)
        {
            float reachedSeconds = runSeconds - (0.5f / 60f);
            string report = BuildRunReportFixture(runSeconds, reachedSeconds);

            Assert.DoesNotThrow(() => GameplayHarnessSupport.AssertRunReachedRequestedDuration(report, "fixture"));
        }

        private static string BuildRunReportFixture(
            int runSeconds,
            float reachedSeconds,
            bool includeSnapshots = true,
            string endReason = "duration",
            bool includeFinalSummary = false,
            int assertionFailures = 0)
        {
            var snapshots = new List<Dictionary<string, object>>();
            if (includeSnapshots)
            {
                for (float t = 2f; t < reachedSeconds; t += 2f)
                {
                    snapshots.Add(new Dictionary<string, object>
                    {
                        ["frame"] = (int)(t * 60f),
                        ["t_seconds"] = t,
                    });
                }

                snapshots.Add(new Dictionary<string, object>
                {
                    ["frame"] = (int)(reachedSeconds * 60f),
                    ["t_seconds"] = reachedSeconds,
                });
            }

            var report = new Dictionary<string, object>
            {
                ["version"] = 1,
                ["run_seconds"] = runSeconds,
                ["fixed_fps"] = 60,
                ["snapshots"] = snapshots,
                ["end_reason"] = endReason,
                ["assertion_failures"] = assertionFailures,
                ["arena"] = "mall",
                ["mode"] = "endless",
                ["seed"] = 42,
            };
            if (includeFinalSummary)
            {
                report["final_summary"] = new Dictionary<string, object>
                {
                    ["elapsed_seconds"] = reachedSeconds,
                    ["player_size"] = 3,
                    ["max_herd_size"] = 3,
                    ["bot_count"] = 3,
                    ["bots_defeated"] = 0,
                    ["score"] = 0,
                    ["lives_remaining"] = 2,
                    ["coin_pickups_collected"] = 0,
                    ["coins_collected"] = 0,
                    ["abilities_chosen"] = 0,
                    ["pressure_level"] = 0,
                    ["energy_spawn_rate_level"] = 0,
                    ["speed_multiplier"] = 1f,
                };
            }
            return JsonSerializer.Serialize(report);
        }

        private static string BuildPickupProofReducerFixture(
            string omittedAction,
            string corruption = null)
        {
            List<Dictionary<string, object>> events = PickupProofFixture.Build();
            PickupProofFixture.Remove(events, omittedAction);
            PickupProofFixture.Corrupt(events, corruption);
            return JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["assertion_failures"] = 0,
                ["failures"] = Array.Empty<object>(),
                ["pickup_events"] = events,
            });
        }

        private static class PickupProofFixture
        {
            public static List<Dictionary<string, object>> Build()
            {
                var events = new List<Dictionary<string, object>>
                {
                    RewardBatch(2, 2, 0, 0, 2),
                    RewardBatch(1, 1, 1, 2, 2),
                    Member("food", "protected", "food", 1, 100f, 100f),
                    Member("food", "eligible", "food", 2, 2000f, 100f),
                    Member("ambient_coin", "protected", "coin", 3, 120f, 100f),
                    Member("ambient_coin", "eligible", "coin", 4, 2100f, 100f),
                    Member("shield", "protected", "shield", 5, 140f, 100f),
                    Member("shield", "eligible", "shield", 6, 2200f, 100f),
                    Member("energy", "protected", "energy", 7, 160f, 100f),
                    Member("energy", "eligible", "energy", 8, 2300f, 100f),
                    Member("reward", "stable", "coin", 9, 180f, 100f, "battle_reward"),
                    Member("reward", "expires", "coin", 10, 2400f, 100f, "battle_reward"),
                    Setup(),
                    Attempt("food", 1, 0, 1, 0, 1, 0, 2, 9, 11, "300,100"),
                    Observation("food", "food", 1, 2, 2, 20, 300f, 100f),
                    Attempt("ambient_coin", 2, 0, 2, 1, 1, 0, 3, 10, 12, "320,100"),
                    Observation("ambient_coin", "coin", 3, 4, 4, 21, 320f, 100f),
                    Attempt("energy", 1, 0, 1, 0, 1, 0, 2, 10, 12, "340,100"),
                    Observation("energy", "energy", 7, 8, 8, 23, 340f, 100f),
                    Attempt("shield", 1, 0, 1, 0, 1, 0, 3, 10, 12, "360,100"),
                    Observation("shield", "shield", 5, 6, 6, 22, 360f, 100f),
                    Lifecycle("expired", "coin", "battle_reward", 2, 1, 12, 11),
                    RewardBatch(1, 1, 0, 1, 2),
                    Capture(60, 0, "food", "before", 1),
                    Capture(60, 1, "ambient_coin", "before", 3),
                    Capture(60, 2, "energy", "before", 7),
                    Capture(60, 3, "reward", "before", 9),
                    Capture(300, 4, "food", "after", 1),
                    Capture(300, 5, "ambient_coin", "after", 3),
                    Capture(540, 6, "energy", "after", 7),
                    Capture(780, 7, "reward", "after", 9),
                    Capture(1020, 8, "shield", "before", 5),
                    Capture(1260, 9, "shield", "after", 5),
                };
                return events;
            }

            public static void Remove(List<Dictionary<string, object>> events, string action)
            {
                if (string.IsNullOrEmpty(action))
                    return;

                events.RemoveAll(entry =>
                {
                    string eventName = (string)entry["event"];
                    if (action.EndsWith("_observation", StringComparison.Ordinal))
                    {
                        string stream = action.Substring(
                            0, action.Length - "_observation".Length);
                        return eventName == "pickup_proof_observation" &&
                            (string)entry["stream"] == stream;
                    }
                    if (action == "reward_overflow")
                        return eventName == "pickup_reward_batch" && (int)entry["overflow_forfeited"] > 0;
                    if (action == "reward_expiry")
                        return eventName == "pickup_lifecycle" && (string)entry["action"] == "expired";
                    return eventName == "pickup_stream_attempt" &&
                        (string)entry["stream"] == action;
                });
            }

            public static void Corrupt(List<Dictionary<string, object>> events, string corruption)
            {
                if (string.IsNullOrEmpty(corruption))
                    return;

                Dictionary<string, object> foodAttempt = Find(events, "pickup_stream_attempt", "food");
                Dictionary<string, object> overflow = Find(events, "pickup_reward_batch", null, overflow: true);
                Dictionary<string, object> expiry = Find(events, "pickup_lifecycle", null);
                Dictionary<string, object> observation = Find(events, "pickup_proof_observation", "food");
                Dictionary<string, object> capture = Find(events, "pickup_proof_capture", "food");
                Dictionary<string, object> stableReward = Find(events, "pickup_proof_member", "reward");
                switch (corruption)
                {
                    case "pending_before": foodAttempt["pending_before"] = 1; break;
                    case "attempted": foodAttempt["attempted"] = 2; break;
                    case "pending_after": foodAttempt["pending_after"] = 1; break;
                    case "negative_pending": foodAttempt["pending_before"] = -1; break;
                    case "over_resolution":
                        foodAttempt["replaced"] = 2;
                        foodAttempt["pending_after"] = -1;
                        break;
                    case "stream_active": foodAttempt["stream_active"] = 3; break;
                    case "source_active": foodAttempt["source_active"] = 10; break;
                    case "total_active": foodAttempt["total_active"] = 12; break;
                    case "reward_active_before": overflow["active_before"] = 1; break;
                    case "lifecycle_total_before": expiry["total_active_before"] = 11; break;
                    case "protected_active": observation["protected_active"] = false; break;
                    case "replacement_origin": observation["replacement_origin_acquisition_id"] = 99; break;
                    case "capture_subject": capture["subject_acquisition_id"] = 99; break;
                    case "capture_position": capture["subject_position_x"] = 999f; break;
                    case "reward_origin": stableReward["position_x"] = 999f; break;
                    case "expiry_before_bound":
                        events.Remove(expiry);
                        expiry["total_active_before"] = 11;
                        expiry["total_active_after"] = 10;
                        int coinIndex = events.IndexOf(Find(
                            events, "pickup_stream_attempt", "ambient_coin"));
                        events.Insert(coinIndex, expiry);
                        for (int i = coinIndex + 1; i < events.Count; i++)
                        {
                            if ((string)events[i]["event"] == "pickup_stream_attempt")
                                events[i]["total_active"] = 11;
                        }
                        break;
                    default: throw new ArgumentOutOfRangeException(nameof(corruption));
                }
            }

            private static Dictionary<string, object> Setup()
            {
                return new Dictionary<string, object>
                {
                    ["event"] = "pickup_proof_setup", ["setup_ok"] = true,
                    ["computed_bound"] = 12, ["prefill_total"] = 11,
                    ["food_cap"] = 2, ["ambient_coin_cap"] = 3,
                    ["shield_cap"] = 3, ["energy_cap"] = 2, ["reward_cap"] = 2,
                    ["accounting_start_total"] = 9, ["ambient_start_total"] = 9,
                    ["reward_start_total"] = 0,
                    ["player_x"] = 0f, ["player_y"] = 0f,
                    ["earned_reward_x"] = 180f, ["earned_reward_y"] = 100f,
                };
            }

            private static Dictionary<string, object> Member(
                string stream, string role, string type, int id, float x, float y,
                string source = "ambient")
            {
                return new Dictionary<string, object>
                {
                    ["event"] = "pickup_proof_member", ["stream"] = stream, ["role"] = role,
                    ["type"] = type, ["source"] = source, ["acquisition_id"] = id,
                    ["position_x"] = x, ["position_y"] = y,
                };
            }

            private static Dictionary<string, object> Attempt(
                string stream, int request, int before, int attempted, int normal, int replaced,
                int after, int streamActive, int sourceActive, int totalActive, string replacementPosition)
            {
                return new Dictionary<string, object>
                {
                    ["event"] = "pickup_stream_attempt", ["stream"] = stream,
                    ["source"] = "ambient", ["pending_before"] = before,
                    ["new_request"] = request, ["attempted"] = attempted,
                    ["normal_spawned"] = normal, ["replaced"] = replaced,
                    ["pending_after"] = after, ["stream_active"] = streamActive,
                    ["source_active"] = sourceActive, ["total_active"] = totalActive,
                    ["normal_positions"] = normal > 0 ? "280,100" : "none",
                    ["replacement_positions"] = replacementPosition,
                };
            }

            private static Dictionary<string, object> Observation(
                string stream, string type, int protectedId, int eligibleId,
                int originId, int replacementId, float replacementX, float replacementY)
            {
                Dictionary<string, object> protectedMember = Member(
                    stream, "protected", type, protectedId,
                    stream == "food" ? 100f : stream == "ambient_coin" ? 120f : stream == "shield" ? 140f : 160f,
                    100f);
                return new Dictionary<string, object>
                {
                    ["event"] = "pickup_proof_observation", ["stream"] = stream,
                    ["protected_acquisition_id"] = protectedId, ["protected_active"] = true,
                    ["protected_type"] = type, ["protected_source"] = "ambient",
                    ["protected_position_x"] = protectedMember["position_x"],
                    ["protected_position_y"] = protectedMember["position_y"],
                    ["eligible_acquisition_id"] = eligibleId, ["eligible_active"] = false,
                    ["replacement_origin_acquisition_id"] = originId,
                    ["replacement_acquisition_id"] = replacementId,
                    ["replacement_position_x"] = replacementX,
                    ["replacement_position_y"] = replacementY,
                };
            }

            private static Dictionary<string, object> Capture(
                int frame, int index, string stream, string phase, int subjectId)
            {
                bool reward = stream == "reward";
                float x = stream == "food" ? 100f :
                    stream == "ambient_coin" ? 120f :
                    stream == "shield" ? 140f :
                    stream == "energy" ? 160f : 180f;
                return new Dictionary<string, object>
                {
                    ["event"] = "pickup_proof_capture", ["frame"] = frame,
                    ["t_seconds"] = frame / 60f, ["capture_index"] = index,
                    ["stream"] = stream, ["phase"] = phase,
                    ["subject_acquisition_id"] = subjectId, ["subject_active"] = true,
                    ["subject_type"] = reward ? "coin" : stream == "ambient_coin" ? "coin" : stream,
                    ["subject_source"] = reward ? "battle_reward" : "ambient",
                    ["subject_position_x"] = x, ["subject_position_y"] = 100f,
                };
            }

            private static Dictionary<string, object> RewardBatch(
                int requested, int spawned, int forfeited, int before, int after)
            {
                return new Dictionary<string, object>
                {
                    ["event"] = "pickup_reward_batch", ["requested"] = requested,
                    ["spawned"] = spawned, ["overflow_forfeited"] = forfeited,
                    ["active_before"] = before, ["active_after"] = after,
                };
            }

            private static Dictionary<string, object> Lifecycle(
                string action, string type, string source,
                int sourceBefore, int sourceAfter, int totalBefore, int totalAfter)
            {
                return new Dictionary<string, object>
                {
                    ["event"] = "pickup_lifecycle", ["action"] = action,
                    ["type"] = type, ["source"] = source,
                    ["source_active_before"] = sourceBefore,
                    ["source_active_after"] = sourceAfter,
                    ["total_active_before"] = totalBefore,
                    ["total_active_after"] = totalAfter,
                };
            }

            private static Dictionary<string, object> Find(
                List<Dictionary<string, object>> events,
                string eventName,
                string stream,
                bool overflow = false)
            {
                return events.Find(entry =>
                    (string)entry["event"] == eventName &&
                    (stream == null || (string)entry["stream"] == stream) &&
                    (!overflow || (int)entry["overflow_forfeited"] > 0));
            }
        }
    }

    [TestFixture]
    public sealed class LogCaptureProbeTests
    {
        [Test]
        [Explicit("Run explicitly with -testFilter LogCaptureProbe so the orchestrator can inspect Unity's -logFile output.")]
        public void CapytestLines_AreEmittedForUnityLogCaptureProbe()
        {
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);

            Debug.Log("CAPYTEST v=1 event=probe_start seed=42");
            Debug.Log("CAPYTEST v=1 event=probe_snapshot frame=1 t_seconds=0.0166667");
            Debug.Log("CAPYTEST v=1 event=probe_summary status=ok");
        }
    }

    [TestFixture]
    public sealed class HarnessStabilityProbeTests
    {
        [UnityTest]
        [Explicit("Run explicitly with -testFilter HarnessStabilityProbe after the harness suite is available.")]
        public IEnumerator RunTwiceWithHarnessReset_ProducesIdenticalReports()
        {
            string rawArgs = Environment.GetEnvironmentVariable(CapyDemoArgsProvider.EnvironmentVariableName);
            if (string.IsNullOrWhiteSpace(rawArgs))
            {
                Assert.Ignore($"{CapyDemoArgsProvider.EnvironmentVariableName} is unset; stability probe needs the same args as the suite.");
                yield break;
            }

            int runSeconds = GameplayHarnessSupport.GetRunSeconds(rawArgs);
            GameplayHarnessSupport.AssertSeeded(rawArgs);

            bool pickupProof = GameplayHarnessSupport.IsPickupStreamProof(rawArgs);
            string reportPath = GameplayHarnessSupport.GetReportPathOrFail(rawArgs);
            string firstPath = pickupProof
                ? GameplayHarnessSupport.ProofReportPath(reportPath, "first")
                : GameplayHarnessSupport.TempReportPath("first");
            string secondPath = pickupProof
                ? GameplayHarnessSupport.ProofReportPath(reportPath, "second")
                : GameplayHarnessSupport.TempReportPath("second");
            string firstArgs = GameplayHarnessSupport.ReplaceOrAppendArgument(rawArgs, "--demo_report_path=", firstPath);
            string secondArgs = GameplayHarnessSupport.ReplaceOrAppendArgument(rawArgs, "--demo_report_path=", secondPath);

            var first = new GameplayHarnessSupport.HarnessRunResult();
            var second = new GameplayHarnessSupport.HarnessRunResult();

            yield return GameplayHarnessSupport.RunSeededDemoOnce(firstArgs, runSeconds, firstPath, first);
            yield return GameplayHarnessSupport.RunSeededDemoOnce(secondArgs, runSeconds, secondPath, second);

            GameplayHarnessSupport.AssertReportJsonParses(first.ReportJson, firstPath);
            GameplayHarnessSupport.AssertRunReachedRequestedDuration(first.ReportJson, firstPath);
            GameplayHarnessSupport.AssertReportJsonParses(second.ReportJson, secondPath);
            GameplayHarnessSupport.AssertRunReachedRequestedDuration(second.ReportJson, secondPath);
            Assert.AreEqual(first.ReportJson, second.ReportJson,
                "two seeded harness runs in one editor session should produce byte-identical report JSON.");

            if (pickupProof)
            {
                GameplayHarnessSupport.AssertPickupProofReport(first.ReportJson);
                GameplayHarnessSupport.AssertPickupProofReport(second.ReportJson);
            }
            else
            {
                GameplayHarnessSupport.DeleteIfExists(firstPath);
                GameplayHarnessSupport.DeleteIfExists(secondPath);
            }
        }
    }

    internal static class GameplayHarnessSupport
    {
        internal const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const int FixedFps = 60;

        public sealed class HarnessRunResult
        {
            public string ReportJson { get; set; }
        }

        public static IEnumerator RunSeededDemoOnce(string rawArgs, int runSeconds, string reportPath, HarnessRunResult result)
        {
            ResetHarnessStatics();
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);

            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null;

            int frames = (runSeconds * FixedFps) + FixedFps;
            for (int i = 0; i < frames; i++)
                yield return new WaitForFixedUpdate();

            Assert.IsTrue(File.Exists(reportPath), $"demo report should exist at {reportPath}");
            result.ReportJson = File.ReadAllText(reportPath);

            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);

            ResetHarnessStatics();
        }

        public static int GetRunSeconds(string rawArgs)
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);
            int runSeconds = DemoMode.GetRunSeconds(12);
            DemoMode.ArgsProvider = null;
            return runSeconds;
        }

        public static string GetReportPathOrFail(string rawArgs)
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);
            string reportPath = DemoMode.GetReportPath();
            DemoMode.ArgsProvider = null;

            Assert.IsFalse(string.IsNullOrWhiteSpace(reportPath),
                $"{CapyDemoArgsProvider.EnvironmentVariableName} must include --demo_report_path=<path>.");
            Assert.IsFalse(reportPath.Contains(" "),
                "CAPY_DEMO_ARGS is split on spaces, so --demo_report_path must not contain spaces.");
            return reportPath;
        }

        public static void AssertSeeded(string rawArgs)
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);
            int? seed = DemoMode.GetSeed();
            DemoMode.ArgsProvider = null;
            Assert.IsTrue(seed.HasValue, "same-session stability proof requires --demo_seed=<int>.");
        }

        public static bool IsPickupStreamProof(string rawArgs)
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);
            bool enabled = DemoMode.PickupStreamProof();
            DemoMode.ArgsProvider = null;
            return enabled;
        }

        public static bool AllowEarlyEnd(string rawArgs)
        {
            string[] args = rawArgs?.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                ?? Array.Empty<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--demo_allow_early_end")
                    return true;
            }
            return false;
        }

        public static void AssertReportJsonParses(string json, string path)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(json), $"demo report should contain JSON: {path}");

            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                Assert.AreEqual(JsonValueKind.Object, doc.RootElement.ValueKind);
                Assert.IsTrue(doc.RootElement.TryGetProperty("version", out _), "report JSON should carry schema version.");
                Assert.IsTrue(doc.RootElement.TryGetProperty("snapshots", out _), "report JSON should carry snapshots.");
            }
        }

        public static void AssertRunReport(
            string json,
            string rawArgs,
            string path,
            bool allowEarlyEnd)
        {
            AssertReportJsonParses(json, path);
            if (allowEarlyEnd && IsGameOverReport(json))
                AssertEarlyEndMetadata(json, rawArgs, path);
            AssertRunReachedRequestedDuration(json, path, allowEarlyEnd);
        }

        private static bool IsGameOverReport(string json)
        {
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                return doc.RootElement.TryGetProperty("end_reason", out JsonElement endReason) &&
                    endReason.ValueKind == JsonValueKind.String &&
                    endReason.GetString() == "game_over";
            }
        }

        /// <summary>
        /// A run that reaches its requested duration always stamps its final snapshot at or
        /// past <c>run_seconds</c>: the same accumulated elapsed-time value that triggers the
        /// end of the run is also the value written into that final snapshot. A demo game-over,
        /// though, ends the run early and still writes an equally well-formed report -- which is
        /// exactly why parsing the JSON is not enough to prove the run actually ran its course.
        /// Because that end condition permits no undershoot at all, the one-fixed-step tolerance
        /// below is a deliberate safety margin rather than a required allowance: it is the
        /// smallest span of simulated time this harness can express, so nothing narrower could
        /// describe a real truncation, and it keeps the check off exact float equality. At 60 Hz
        /// that is about 0.017s, roughly 0.14% of the shortest documented 12-second run -- far
        /// too small to hide a materially truncated run.
        /// </summary>
        public static void AssertRunReachedRequestedDuration(
            string json,
            string path,
            bool allowEarlyEnd = false)
        {
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;

                string endReason = root.TryGetProperty("end_reason", out JsonElement endReasonElement)
                    ? endReasonElement.GetString()
                    : null;
                if (allowEarlyEnd && endReason == "game_over")
                {
                    Assert.IsTrue(root.TryGetProperty("final_summary", out JsonElement summary),
                        $"game-over report must carry final_summary: {path}");
                    Assert.AreEqual(JsonValueKind.Object, summary.ValueKind,
                        $"game-over report final_summary must be an object: {path}");
                    Assert.IsTrue(root.TryGetProperty("assertion_failures", out JsonElement failures),
                        $"game-over report must carry assertion_failures: {path}");
                    Assert.AreEqual(0, failures.GetInt32(),
                        $"game-over report must carry zero assertion failures: {path}");
                    return;
                }
                Assert.AreNotEqual("game_over", endReason,
                    $"demo run ended in game_over without an explicit early-end allowance: {path}");

                Assert.IsTrue(root.TryGetProperty("run_seconds", out JsonElement runSecondsElement),
                    $"demo report should carry run_seconds: {path}");
                int runSeconds = runSecondsElement.GetInt32();
                Assert.Greater(runSeconds, 0, $"run_seconds should be positive: {path}");

                int fixedFps = root.TryGetProperty("fixed_fps", out JsonElement fixedFpsElement)
                    ? fixedFpsElement.GetInt32()
                    : FixedFps;
                Assert.Greater(fixedFps, 0, $"fixed_fps should be positive: {path}");

                bool foundTimestamp = false;
                float maxTSeconds = 0f;
                if (root.TryGetProperty("snapshots", out JsonElement snapshots))
                {
                    foreach (JsonElement snapshot in snapshots.EnumerateArray())
                    {
                        if (!snapshot.TryGetProperty("t_seconds", out JsonElement tSecondsElement))
                            continue;

                        foundTimestamp = true;
                        float tSeconds = tSecondsElement.GetSingle();
                        if (tSeconds > maxTSeconds)
                            maxTSeconds = tSeconds;
                    }
                }

                Assert.IsTrue(foundTimestamp,
                    $"demo report has no timestamped snapshot, so its run duration cannot be proven: {path}");

                float tolerance = 1f / fixedFps;
                float shortfall = runSeconds - maxTSeconds;
                Assert.GreaterOrEqual(maxTSeconds, runSeconds - tolerance,
                    $"demo run at {path} requested {runSeconds.ToString("0.###", CultureInfo.InvariantCulture)}s " +
                    $"but its last snapshot only reached {maxTSeconds.ToString("0.###", CultureInfo.InvariantCulture)}s " +
                    $"(short by {shortfall.ToString("0.###", CultureInfo.InvariantCulture)}s, " +
                    $"tolerance {tolerance.ToString("0.###", CultureInfo.InvariantCulture)}s at {fixedFps} fps).");
            }
        }

        public static void AssertEarlyEndMetadata(string json, string rawArgs, string path)
        {
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                Assert.IsTrue(root.TryGetProperty("end_reason", out JsonElement reasonElement),
                    $"early-end report should carry end_reason: {path}");
                Assert.AreEqual("game_over", reasonElement.GetString(),
                    $"--allow-early-end is only valid for a measured game_over report: {path}");

                Assert.IsTrue(root.TryGetProperty("final_summary", out JsonElement summary),
                    $"early-end report should carry final_summary: {path}");
                Assert.AreEqual(JsonValueKind.Object, summary.ValueKind,
                    $"early-end final_summary should be an object: {path}");

                Assert.IsTrue(root.TryGetProperty("assertion_failures", out JsonElement failures),
                    $"early-end report should carry assertion_failures: {path}");
                Assert.AreEqual(0, failures.GetInt32(),
                    $"early-end report should carry zero assertion failures: {path}");

                string[] requiredSummaryFields =
                {
                    "elapsed_seconds", "player_size", "max_herd_size", "bot_count", "bots_defeated",
                    "score", "lives_remaining", "coin_pickups_collected", "coins_collected",
                    "abilities_chosen", "pressure_level", "energy_spawn_rate_level", "speed_multiplier",
                };
                for (int i = 0; i < requiredSummaryFields.Length; i++)
                {
                    Assert.IsTrue(summary.TryGetProperty(requiredSummaryFields[i], out _),
                        $"early-end final_summary missing {requiredSummaryFields[i]}: {path}");
                }

                DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);
                ArenaId? expectedArena = DemoMode.GetArenaOverride();
                GameMode? expectedMode = DemoMode.GetModeOverride();
                int? expectedSeed = DemoMode.GetSeed();
                DemoMode.ArgsProvider = null;

                Assert.IsTrue(expectedMode.HasValue && expectedMode.Value == GameMode.Endless,
                    "--allow-early-end is only valid for Battle (endless) runs.");
                if (expectedArena.HasValue)
                {
                    Assert.IsTrue(root.TryGetProperty("arena", out JsonElement arenaElement));
                    Assert.AreEqual(expectedArena.Value.ToString().ToLowerInvariant(), arenaElement.GetString(),
                        $"early-end report arena metadata does not match the requested arena: {path}");
                }
                if (expectedMode.HasValue)
                {
                    Assert.IsTrue(root.TryGetProperty("mode", out JsonElement modeElement));
                    Assert.AreEqual(expectedMode.Value.ToString().ToLowerInvariant(), modeElement.GetString(),
                        $"early-end report mode metadata does not match the requested mode: {path}");
                }

                Assert.IsTrue(root.TryGetProperty("seed", out JsonElement seedElement));
                if (expectedSeed.HasValue)
                    Assert.AreEqual(expectedSeed.Value, seedElement.GetInt32(),
                        $"early-end report seed metadata does not match the requested seed: {path}");
                else
                    Assert.AreEqual("none", seedElement.GetString(),
                        $"early-end report should mark an unspecified seed as none: {path}");
            }
        }

        public static string ReplaceOrAppendArgument(string rawArgs, string prefix, string value)
        {
            Assert.IsFalse(value.Contains(" "), "CAPY_DEMO_ARGS values must not contain spaces.");

            string[] args = rawArgs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var rewritten = new List<string>(args.Length + 1);
            bool replaced = false;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith(prefix, StringComparison.Ordinal))
                {
                    rewritten.Add(prefix + value);
                    replaced = true;
                }
                else
                {
                    rewritten.Add(args[i]);
                }
            }

            if (!replaced)
                rewritten.Add(prefix + value);

            return string.Join(" ", rewritten);
        }

        public static string TempReportPath(string label)
        {
            string path = Path.Combine(Path.GetTempPath(), $"capy-harness-{label}-{Guid.NewGuid():N}.json");
            Assert.IsFalse(path.Contains(" "), "temporary report path must not contain spaces.");
            return path;
        }

        public static string ProofReportPath(string reportPath, string label)
        {
            string directory = Path.GetDirectoryName(reportPath);
            string filename = Path.GetFileNameWithoutExtension(reportPath);
            string extension = Path.GetExtension(reportPath);
            return Path.Combine(directory ?? string.Empty, filename + "_" + label + extension);
        }

        public static void AssertPickupProofReport(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            Assert.AreEqual(0, root.GetProperty("assertion_failures").GetInt32());
            JsonElement events = root.GetProperty("pickup_events");
            JsonElement setup = default;
            int setupCount = 0;
            var members = new Dictionary<string, JsonElement>();
            var memberAcquisitionIds = new HashSet<int>();
            foreach (JsonElement entry in events.EnumerateArray())
            {
                string eventName = entry.GetProperty("event").GetString();
                if (eventName == "pickup_proof_setup")
                {
                    setup = entry;
                    setupCount++;
                }
                else if (eventName == "pickup_proof_member")
                {
                    string key = entry.GetProperty("stream").GetString() + ":" +
                        entry.GetProperty("role").GetString();
                    Assert.IsFalse(members.ContainsKey(key), "proof member roles must be unique");
                    int acquisitionId = entry.GetProperty("acquisition_id").GetInt32();
                    Assert.Greater(acquisitionId, 0, "proof member acquisition IDs must be positive");
                    Assert.IsTrue(memberAcquisitionIds.Add(acquisitionId),
                        "proof member acquisition IDs must be unique");
                    members[key] = entry;
                }
            }

            Assert.AreEqual(1, setupCount, "exactly one pickup proof setup is required");
            Assert.IsTrue(setup.GetProperty("setup_ok").GetBoolean());
            var caps = new Dictionary<string, int>
            {
                ["food"] = setup.GetProperty("food_cap").GetInt32(),
                ["ambient_coin"] = setup.GetProperty("ambient_coin_cap").GetInt32(),
                ["shield"] = setup.GetProperty("shield_cap").GetInt32(),
                ["energy"] = setup.GetProperty("energy_cap").GetInt32(),
            };
            int rewardCap = setup.GetProperty("reward_cap").GetInt32();
            int computedBound = setup.GetProperty("computed_bound").GetInt32();
            Assert.AreEqual(
                caps["food"] + caps["ambient_coin"] + caps["shield"] + caps["energy"] + rewardCap,
                computedBound);
            Assert.AreEqual(computedBound - 1, setup.GetProperty("prefill_total").GetInt32());
            Assert.IsTrue(members.TryGetValue("reward:stable", out JsonElement stableReward),
                "stable reward proof member is required");
            Assert.AreEqual("coin", stableReward.GetProperty("type").GetString());
            Assert.AreEqual("battle_reward", stableReward.GetProperty("source").GetString());
            Assert.LessOrEqual(
                Math.Abs(stableReward.GetProperty("position_x").GetSingle() -
                    setup.GetProperty("earned_reward_x").GetSingle()),
                20f,
                "stable reward must remain within the authored earned-position X offset");
            Assert.LessOrEqual(
                Math.Abs(stableReward.GetProperty("position_y").GetSingle() -
                    setup.GetProperty("earned_reward_y").GetSingle()),
                20f,
                "stable reward must remain within the authored earned-position Y offset");

            var active = new Dictionary<string, int>
            {
                ["food"] = caps["food"],
                ["ambient_coin"] = caps["ambient_coin"] - 1,
                ["shield"] = caps["shield"],
                ["energy"] = caps["energy"],
            };
            var pending = new Dictionary<string, int>
            {
                ["food"] = 0, ["ambient_coin"] = 0, ["shield"] = 0, ["energy"] = 0,
            };
            var requestCounts = new Dictionary<string, int>
            {
                ["food"] = 1, ["ambient_coin"] = 2, ["shield"] = 1, ["energy"] = 1,
            };
            var required = new Dictionary<string, bool>
            {
                ["food"] = false, ["ambient_coin"] = false,
                ["shield"] = false, ["energy"] = false,
            };
            var observed = new Dictionary<string, bool>
            {
                ["food"] = false, ["ambient_coin"] = false,
                ["shield"] = false, ["energy"] = false,
            };
            int ambientActive = active["food"] + active["ambient_coin"] +
                active["shield"] + active["energy"];
            int rewardActive = setup.GetProperty("reward_start_total").GetInt32();
            int totalActive = setup.GetProperty("accounting_start_total").GetInt32();
            Assert.AreEqual(ambientActive, setup.GetProperty("ambient_start_total").GetInt32());
            Assert.AreEqual(ambientActive + rewardActive, totalActive);

            int maxActive = totalActive;
            bool rewardOverflow = false;
            bool rewardExpiry = false;
            bool setupReconciled = false;
            string awaitingObservation = null;
            float replacementX = 0f;
            float replacementY = 0f;
            int boundReachedIndex = totalActive == computedBound ? 0 : -1;
            int rewardExpiryIndex = -1;
            int eventIndex = -1;

            foreach (JsonElement entry in events.EnumerateArray())
            {
                eventIndex++;
                string eventName = entry.GetProperty("event").GetString();
                if (awaitingObservation != null && eventName != "pickup_proof_observation")
                    Assert.Fail($"{awaitingObservation} replacement must be followed by its proof observation");

                if (eventName == "pickup_proof_setup")
                {
                    Assert.AreEqual(entry.GetProperty("prefill_total").GetInt32(), totalActive);
                    setupReconciled = true;
                    continue;
                }

                if (eventName == "pickup_proof_member" || eventName == "pickup_proof_capture")
                    continue;

                if (eventName == "pickup_stream_attempt")
                {
                    string stream = entry.GetProperty("stream").GetString();
                    Assert.IsTrue(caps.ContainsKey(stream), $"unknown pickup stream {stream}");
                    Assert.AreEqual("ambient", entry.GetProperty("source").GetString());
                    int pendingBefore = entry.GetProperty("pending_before").GetInt32();
                    int newRequest = entry.GetProperty("new_request").GetInt32();
                    int attempted = entry.GetProperty("attempted").GetInt32();
                    int normal = entry.GetProperty("normal_spawned").GetInt32();
                    int replaced = entry.GetProperty("replaced").GetInt32();
                    int pendingAfter = entry.GetProperty("pending_after").GetInt32();
                    Assert.GreaterOrEqual(pendingBefore, 0,
                        "pending_before cannot be negative");
                    Assert.AreEqual(pending[stream], pendingBefore);
                    Assert.AreEqual(requestCounts[stream], newRequest);
                    Assert.Greater(newRequest, 0);
                    Assert.GreaterOrEqual(attempted, 0);
                    Assert.AreEqual(Math.Max(pendingBefore, newRequest), attempted);
                    Assert.GreaterOrEqual(normal, 0);
                    Assert.GreaterOrEqual(replaced, 0);
                    Assert.LessOrEqual(normal + replaced, attempted,
                        "an ambient attempt cannot resolve more units than it attempted");
                    Assert.GreaterOrEqual(pendingAfter, 0,
                        "pending_after cannot be negative");
                    Assert.AreEqual(attempted - normal - replaced, pendingAfter);

                    active[stream] += normal;
                    ambientActive += normal;
                    totalActive += normal;
                    pending[stream] = pendingAfter;
                    Assert.LessOrEqual(active[stream], caps[stream]);
                    Assert.AreEqual(active[stream], entry.GetProperty("stream_active").GetInt32());
                    Assert.AreEqual(ambientActive, entry.GetProperty("source_active").GetInt32());
                    Assert.AreEqual(totalActive, entry.GetProperty("total_active").GetInt32());
                    Assert.LessOrEqual(totalActive, computedBound);
                    maxActive = Math.Max(maxActive, totalActive);
                    if (totalActive == computedBound && boundReachedIndex < 0)
                        boundReachedIndex = eventIndex;

                    required[stream] |= stream == "ambient_coin"
                        ? newRequest == 2 && normal == 1 && replaced == 1
                        : replaced > 0;
                    if (replaced > 0 && !observed[stream])
                    {
                        ParseFirstPosition(
                            entry.GetProperty("replacement_positions").GetString(),
                            out replacementX,
                            out replacementY);
                        awaitingObservation = stream;
                    }
                    continue;
                }

                if (eventName == "pickup_proof_observation")
                {
                    string stream = entry.GetProperty("stream").GetString();
                    Assert.AreEqual(awaitingObservation, stream);
                    JsonElement protectedMember = members[stream + ":protected"];
                    JsonElement eligibleMember = members[stream + ":eligible"];
                    int protectedId = protectedMember.GetProperty("acquisition_id").GetInt32();
                    int eligibleId = eligibleMember.GetProperty("acquisition_id").GetInt32();
                    Assert.AreEqual(protectedId, entry.GetProperty("protected_acquisition_id").GetInt32());
                    Assert.IsTrue(entry.GetProperty("protected_active").GetBoolean());
                    Assert.AreEqual(protectedMember.GetProperty("type").GetString(), entry.GetProperty("protected_type").GetString());
                    Assert.AreEqual(protectedMember.GetProperty("source").GetString(), entry.GetProperty("protected_source").GetString());
                    Assert.AreEqual(protectedMember.GetProperty("position_x").GetSingle(), entry.GetProperty("protected_position_x").GetSingle());
                    Assert.AreEqual(protectedMember.GetProperty("position_y").GetSingle(), entry.GetProperty("protected_position_y").GetSingle());
                    Assert.AreEqual(eligibleId, entry.GetProperty("eligible_acquisition_id").GetInt32());
                    Assert.IsFalse(entry.GetProperty("eligible_active").GetBoolean());
                    Assert.AreEqual(eligibleId, entry.GetProperty("replacement_origin_acquisition_id").GetInt32());
                    int replacementId = entry.GetProperty("replacement_acquisition_id").GetInt32();
                    Assert.Greater(replacementId, 0);
                    Assert.AreNotEqual(eligibleId, replacementId);
                    Assert.AreEqual(replacementX, entry.GetProperty("replacement_position_x").GetSingle());
                    Assert.AreEqual(replacementY, entry.GetProperty("replacement_position_y").GetSingle());
                    observed[stream] = true;
                    awaitingObservation = null;
                    continue;
                }

                if (eventName == "pickup_reward_batch")
                {
                    int requested = entry.GetProperty("requested").GetInt32();
                    int spawned = entry.GetProperty("spawned").GetInt32();
                    int forfeited = entry.GetProperty("overflow_forfeited").GetInt32();
                    int before = entry.GetProperty("active_before").GetInt32();
                    int after = entry.GetProperty("active_after").GetInt32();
                    Assert.GreaterOrEqual(requested, 0);
                    Assert.GreaterOrEqual(spawned, 0);
                    Assert.GreaterOrEqual(forfeited, 0);
                    Assert.GreaterOrEqual(after, 0);
                    Assert.AreEqual(rewardActive, before);
                    Assert.AreEqual(requested, spawned);
                    Assert.AreEqual(after, before + spawned - forfeited);
                    rewardActive = after;
                    totalActive += spawned - forfeited;
                    Assert.LessOrEqual(rewardActive, rewardCap);
                    Assert.LessOrEqual(totalActive, computedBound);
                    maxActive = Math.Max(maxActive, totalActive);
                    if (totalActive == computedBound && boundReachedIndex < 0)
                        boundReachedIndex = eventIndex;
                    rewardOverflow |= spawned > 0 && forfeited > 0;
                    continue;
                }

                if (eventName == "pickup_lifecycle")
                {
                    string source = entry.GetProperty("source").GetString();
                    int sourceBefore = source == "ambient" ? ambientActive : rewardActive;
                    Assert.AreEqual(sourceBefore, entry.GetProperty("source_active_before").GetInt32());
                    Assert.AreEqual(totalActive, entry.GetProperty("total_active_before").GetInt32());
                    Assert.Greater(sourceBefore, 0);
                    if (source == "ambient")
                    {
                        string stream = StreamForType(entry.GetProperty("type").GetString());
                        Assert.Greater(active[stream], 0);
                        active[stream]--;
                        ambientActive--;
                    }
                    else
                    {
                        Assert.AreEqual("battle_reward", source);
                        rewardActive--;
                    }
                    totalActive--;
                    Assert.AreEqual(source == "ambient" ? ambientActive : rewardActive,
                        entry.GetProperty("source_active_after").GetInt32());
                    Assert.AreEqual(totalActive, entry.GetProperty("total_active_after").GetInt32());
                    rewardExpiry |= entry.GetProperty("action").GetString() == "expired" &&
                        source == "battle_reward";
                    if (rewardExpiry && rewardExpiryIndex < 0)
                        rewardExpiryIndex = eventIndex;
                    continue;
                }

                Assert.Fail($"unknown pickup proof event {eventName}");
            }

            Assert.IsNull(awaitingObservation);
            Assert.IsTrue(setupReconciled, "pickup proof setup must reconcile at its ordered position");
            foreach (string stream in required.Keys)
            {
                Assert.IsTrue(required[stream], $"{stream} required action is missing");
                Assert.IsTrue(observed[stream], $"{stream} exact acquisition observation is missing");
            }
            Assert.IsTrue(rewardOverflow, "reward overflow is required");
            Assert.IsTrue(rewardExpiry, "ordinary reward expiry is required");
            Assert.AreEqual(computedBound, maxActive);
            Assert.GreaterOrEqual(boundReachedIndex, 0);
            Assert.Greater(rewardExpiryIndex, boundReachedIndex,
                "computed bound must be reached before ordinary reward expiry");

            var captures = new Dictionary<int, JsonElement>();
            foreach (JsonElement entry in events.EnumerateArray())
            {
                if (entry.GetProperty("event").GetString() != "pickup_proof_capture")
                    continue;
                int index = entry.GetProperty("capture_index").GetInt32();
                Assert.IsFalse(captures.ContainsKey(index), "proof capture indices must be unique");
                captures[index] = entry;
            }
            if (captures.Count > 0)
            {
                Assert.AreEqual(10, captures.Count);
                AssertCapture(captures, members, 0, "food", "before");
                AssertCapture(captures, members, 1, "ambient_coin", "before");
                AssertCapture(captures, members, 2, "energy", "before");
                AssertCapture(captures, members, 3, "reward", "before");
                AssertCapture(captures, members, 4, "food", "after");
                AssertCapture(captures, members, 5, "ambient_coin", "after");
                AssertCapture(captures, members, 6, "energy", "after");
                AssertCapture(captures, members, 7, "reward", "after");
                AssertCapture(captures, members, 8, "shield", "before");
                AssertCapture(captures, members, 9, "shield", "after");
                Assert.AreEqual(captures[0].GetProperty("frame").GetInt32(), captures[1].GetProperty("frame").GetInt32());
                Assert.AreEqual(captures[0].GetProperty("frame").GetInt32(), captures[2].GetProperty("frame").GetInt32());
                Assert.AreEqual(captures[0].GetProperty("frame").GetInt32(), captures[3].GetProperty("frame").GetInt32());
                Assert.AreEqual(captures[4].GetProperty("frame").GetInt32(), captures[5].GetProperty("frame").GetInt32());
                int[] boundaryIndices = { 0, 4, 6, 7, 8, 9 };
                for (int i = 1; i < boundaryIndices.Length; i++)
                {
                    Assert.AreEqual(
                        240,
                        captures[boundaryIndices[i]].GetProperty("frame").GetInt32() -
                        captures[boundaryIndices[i - 1]].GetProperty("frame").GetInt32(),
                        "proof capture boundaries must remain four seconds apart at 60 Hz");
                }
            }
        }

        private static void AssertCapture(
            Dictionary<int, JsonElement> captures,
            Dictionary<string, JsonElement> members,
            int index,
            string stream,
            string phase)
        {
            Assert.IsTrue(captures.TryGetValue(index, out JsonElement capture));
            Assert.AreEqual(stream, capture.GetProperty("stream").GetString());
            Assert.AreEqual(phase, capture.GetProperty("phase").GetString());
            Assert.Greater(capture.GetProperty("frame").GetInt32(), 0);
            Assert.IsTrue(capture.GetProperty("subject_active").GetBoolean());
            string role = stream == "reward" ? "stable" : "protected";
            JsonElement member = members[stream + ":" + role];
            Assert.AreEqual(member.GetProperty("acquisition_id").GetInt32(),
                capture.GetProperty("subject_acquisition_id").GetInt32());
            Assert.AreEqual(member.GetProperty("type").GetString(),
                capture.GetProperty("subject_type").GetString());
            Assert.AreEqual(member.GetProperty("source").GetString(),
                capture.GetProperty("subject_source").GetString());
            Assert.AreEqual(member.GetProperty("position_x").GetSingle(),
                capture.GetProperty("subject_position_x").GetSingle());
            Assert.AreEqual(member.GetProperty("position_y").GetSingle(),
                capture.GetProperty("subject_position_y").GetSingle());
        }

        private static string StreamForType(string type)
        {
            switch (type)
            {
                case "food": return "food";
                case "coin": return "ambient_coin";
                case "shield": return "shield";
                case "energy": return "energy";
                default:
                    Assert.Fail($"unknown ambient pickup type {type}");
                    return null;
            }
        }

        private static void ParseFirstPosition(string positions, out float x, out float y)
        {
            string first = positions.Split('|')[0];
            string[] coordinates = first.Split(',');
            Assert.AreEqual(2, coordinates.Length);
            x = float.Parse(coordinates[0], CultureInfo.InvariantCulture);
            y = float.Parse(coordinates[1], CultureInfo.InvariantCulture);
        }

        public static string NormalizePickupProofForSeedComparison(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            var normalized = new StringBuilder();
            foreach (JsonElement entry in document.RootElement.GetProperty("pickup_events").EnumerateArray())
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

        public static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
                File.Delete(path);
        }

        public static void ResetHarnessStatics()
        {
            ResetHarnessStaticsCore(resetLiveHerdIds: true);
        }

        public static void ResetHarnessStaticsPreservingLiveHerdIds()
        {
            ResetHarnessStaticsCore(resetLiveHerdIds: false);
        }

        private static void ResetHarnessStaticsCore(bool resetLiveHerdIds)
        {
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);

            DemoMode.ArgsProvider = null;
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);

            if (resetLiveHerdIds)
                SetPrivateStaticField(typeof(HerdState), "_nextHerdId", 0);
            SetPrivateStaticField(typeof(GameRng), "_fallback", null);
            SetPrivateStaticField(typeof(CapyTestLog), "_lastFormattedLine", null);

            ClearDemoReportCollections();
            SetPrivateStaticField(typeof(DemoReport), "_arena", "unknown");
            SetPrivateStaticField(typeof(DemoReport), "_mode", "unknown");
            SetPrivateStaticField(typeof(DemoReport), "_seed", null);
            SetPrivateStaticField(typeof(DemoReport), "_runSeconds", 0);
            SetPrivateStaticField(typeof(DemoReport), "_fixedFps", FixedFps);
        }

        private static void ClearDemoReportCollections()
        {
            ClearCollectionField("_counters");
            ClearCollectionField("_snapshots");
            ClearCollectionField("_abilityPicks");
            ClearCollectionField("_abilityEvents");
            ClearCollectionField("_balanceEvents");
            ClearCollectionField("_pickupEvents");
            ClearCollectionField("_failures");
        }

        private static void ClearCollectionField(string fieldName)
        {
            var value = GetPrivateStaticField(typeof(DemoReport), fieldName).GetValue(null);
            switch (value)
            {
                case System.Collections.IDictionary dictionary:
                    dictionary.Clear();
                    break;
                case System.Collections.IList list:
                    list.Clear();
                    break;
                default:
                    Assert.Fail($"DemoReport.{fieldName} should be a clearable collection.");
                    break;
            }
        }

        private static FieldInfo GetPrivateStaticField(Type type, string fieldName)
        {
            FieldInfo field = type.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, $"{type.Name}.{fieldName} should exist for harness reset.");
            return field;
        }

        private static void SetPrivateStaticField(Type type, string fieldName, object value)
        {
            GetPrivateStaticField(type, fieldName).SetValue(null, value);
        }
    }
}
