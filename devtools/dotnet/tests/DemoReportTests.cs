namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using System.Text.Json;
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using After = NUnit.Framework.TearDownAttribute;

    [TestSuite]
    public class DemoReportTests
    {
        [After]
        public void Teardown()
        {
            DemoReport.Enable(null);
            DemoReport.ResetDelegates();
        }

        [TestCase]
        public void AddSnapshot_KeepsDifficultyLevelAliasForVersion1Reports()
        {
            DemoReport.Enable("memory://demo_report.json");
            DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 35);

            DemoReport.AddSnapshot(
                frame: 30,
                tSeconds: 0.5f,
                playerX: 10f,
                playerY: 20f,
                playerSize: 3,
                botCount: 2,
                battleScore: 60,
                abilitiesChosen: 1,
                nextAbilityScoreThreshold: 110,
                pressureLevel: 4,
                energySpawnRateLevel: 2,
                speedMultiplier: 1.1f);

            var snapshots = GetSnapshots();
            AssertInt(snapshots.Count).IsEqual(1);

            var snapshot = snapshots[0];
            AssertThat(snapshot.ContainsKey("difficulty_level")).IsTrue();
            AssertThat(snapshot.ContainsKey("pressure_level")).IsTrue();
            AssertThat(snapshot.ContainsKey("energy_spawn_rate_level")).IsTrue();
            AssertInt((int)snapshot["difficulty_level"]).IsEqual(4);
            AssertInt((int)snapshot["pressure_level"]).IsEqual(4);
            AssertInt((int)snapshot["energy_spawn_rate_level"]).IsEqual(2);
        }

        [TestCase]
        public void AddSnapshot_AddsBalanceStateFieldsAndBalanceEventsStayOrdered()
        {
            DemoReport.Enable("memory://demo_report.json");
            DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 35);

            DemoReport.AddSnapshot(
                frame: 30,
                tSeconds: 0.5f,
                playerX: 10f,
                playerY: 20f,
                playerSize: 4,
                botCount: 2,
                battleScore: 60,
                abilitiesChosen: 1,
                nextAbilityScoreThreshold: 110,
                pressureLevel: 4,
                energySpawnRateLevel: 2,
                speedMultiplier: 1.1f,
                livesRemaining: 2,
                maxHerdSize: 7,
                botsDefeated: 3,
                coinPickupsCollected: 5,
                coinsCollected: 8,
                foodActive: 10,
                coinActive: 4,
                shieldActive: 1,
                energyActive: 2);
            DemoReport.AddBalanceEvent(31, 0.52f, "life_lost",
                new Dictionary<string, object> { ["cause"] = "battle", ["remaining_lives"] = 2 });
            DemoReport.AddBalanceEvent(32, 0.53f, "goal_completed",
                new Dictionary<string, object> { ["goal_id"] = "coins", ["bonus"] = 25 });

            var snapshots = GetSnapshots();
            AssertInt((int)snapshots[0]["lives_remaining"]).IsEqual(2);
            AssertInt((int)snapshots[0]["max_herd_size"]).IsEqual(7);
            AssertInt((int)snapshots[0]["bots_defeated"]).IsEqual(3);
            AssertInt((int)snapshots[0]["coin_pickups_collected"]).IsEqual(5);
            AssertInt((int)snapshots[0]["coins_collected"]).IsEqual(8);
            AssertInt((int)snapshots[0]["food_active"]).IsEqual(10);
            AssertInt((int)snapshots[0]["coin_active"]).IsEqual(4);
            AssertInt((int)snapshots[0]["shield_active"]).IsEqual(1);
            AssertInt((int)snapshots[0]["energy_active"]).IsEqual(2);

            var events = GetBalanceEvents();
            AssertInt(events.Count).IsEqual(2);
            AssertString((string)events[0]["event"]).IsEqual("life_lost");
            AssertString((string)events[1]["event"]).IsEqual("goal_completed");
            AssertInt((int)events[0]["remaining_lives"]).IsEqual(2);

            DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 35);
            AssertInt(GetBalanceEvents().Count).IsEqual(0);
        }

        [TestCase]
        public void Write_AddsEndReasonFinalSummaryAndBalanceEventsWithoutChangingVersion()
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), $"capy_balance_report_{Guid.NewGuid():N}.json");
            try
            {
                DemoReport.Enable(path);
                DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 12);
                DemoReport.AddBalanceEvent(60, 1f, "battle_resolved",
                    new Dictionary<string, object> { ["result"] = "player_won" });
                DemoReport.Write(
                    finalPlayerSize: 9,
                    finalBotCount: 2,
                    endReason: "game_over",
                    finalSummary: new Dictionary<string, object>
                    {
                        ["elapsed_seconds"] = 4f,
                        ["player_size"] = 9,
                        ["max_herd_size"] = 10,
                    });

                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
                JsonElement root = document.RootElement;
                AssertInt(root.GetProperty("version").GetInt32()).IsEqual(1);
                AssertString(root.GetProperty("end_reason").GetString()).IsEqual("game_over");
                AssertInt(root.GetProperty("final_player_size").GetInt32()).IsEqual(9);
                AssertInt(root.GetProperty("final_bot_count").GetInt32()).IsEqual(2);
                AssertInt(root.GetProperty("balance_events").GetArrayLength()).IsEqual(1);
                AssertString(root.GetProperty("balance_events")[0].GetProperty("event").GetString())
                    .IsEqual("battle_resolved");
                AssertInt(root.GetProperty("final_summary").GetProperty("player_size").GetInt32()).IsEqual(9);
            }
            finally
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
        }

        [TestCase]
        public void PickupEvents_PreserveOrderedSchemasAndBeginResetsThem()
        {
            DemoReport.Enable("memory://demo_report.json");
            DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 24);

            DemoReport.AddPickupEvent(
                240, 4f, "ambient_coin", "ambient", 2, 2, 2, 1, 1, 0,
                100, 109, 309, "10,20", "30,40");
            DemoReport.AddPickupEvent(241, 4.1f, 5, 5, 3, 198, 200, 500f, 700f);
            DemoReport.AddPickupEvent(
                242, 4.2f, "expired", "coin", "battle_reward",
                200, 199, 309, 308, 1900f, 800f);

            List<Dictionary<string, object>> events = GetPickupEvents();
            AssertInt(events.Count).IsEqual(3);
            AssertString(string.Join(",", events[0].Keys)).IsEqual(
                "frame,t_seconds,event,stream,source,pending_before,new_request,attempted," +
                "normal_spawned,replaced,pending_after,stream_active,source_active,total_active," +
                "normal_positions,replacement_positions");
            AssertString((string)events[0]["event"]).IsEqual("pickup_stream_attempt");
            AssertString((string)events[1]["event"]).IsEqual("pickup_reward_batch");
            AssertString((string)events[2]["event"]).IsEqual("pickup_lifecycle");

            DemoReport.Begin("park", "arcade", seed: 7, runSeconds: 12);
            AssertInt(GetPickupEvents().Count).IsEqual(0);
        }

        [TestCase]
        public void Write_IncludesPickupEventsArrayWithStableShape()
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), $"capy_pickup_report_{Guid.NewGuid():N}.json");
            try
            {
                DemoReport.Enable(path);
                DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 24);
                DemoReport.AddPickupEvent(
                    60, 1f, "collected", "coin", "ambient",
                    3, 2, 4, 3, 10.5f, 20.25f);

                DemoReport.Write(finalPlayerSize: 2, finalBotCount: 1);

                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
                JsonElement events = document.RootElement.GetProperty("pickup_events");
                AssertInt(events.GetArrayLength()).IsEqual(1);
                JsonElement entry = events[0];
                AssertString(entry.GetProperty("event").GetString()).IsEqual("pickup_lifecycle");
                AssertString(entry.GetProperty("action").GetString()).IsEqual("collected");
                AssertString(entry.GetProperty("source").GetString()).IsEqual("ambient");
                AssertFloat((float)entry.GetProperty("position_x").GetDouble()).IsEqual(10.5f);
            }
            finally
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
        }

        [TestCase]
        public void PickupProofMetadata_RecordsDerivedBoundMembersAndCaptureLabelsInOrder()
        {
            DemoReport.Enable("memory://pickup_proof.json");
            DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 24);

            DemoReport.AddPickupProofMember(
                0, 0f, "shield", "protected", "shield", "ambient",
                1, 100f, 200f, 0f, 0f);
            DemoReport.AddPickupProofMember(
                0, 0f, "shield", "eligible", "shield", "ambient",
                2, 2500f, 200f, 15f, 0f);
            DemoReport.AddPickupProofObservation(
                1200, 20f, "shield", 1, true, "shield", "ambient",
                100f, 200f, 2, false, 2, 3, 3000f, 400f);
            DemoReport.AddPickupProofCapture(
                1260, 21f, 9, "shield", "after", 1, true,
                "shield", "ambient", 100f, 200f);
            DemoReport.AddPickupProofSetup(
                0, 0f, 371, 370, 60, 100, 3, 8, 200,
                4860f, 4860f, 3000f, 4000f, 170, 170, 0, true);

            List<Dictionary<string, object>> events = GetPickupEvents();
            AssertInt(events.Count).IsEqual(5);
            AssertString((string)events[0]["role"]).IsEqual("protected");
            AssertString((string)events[1]["role"]).IsEqual("eligible");
            AssertInt((int)events[0]["acquisition_id"]).IsEqual(1);
            AssertString((string)events[2]["event"]).IsEqual("pickup_proof_observation");
            AssertString((string)events[3]["event"]).IsEqual("pickup_proof_capture");
            AssertInt((int)events[3]["capture_index"]).IsEqual(9);
            AssertString((string)events[3]["subject_source"]).IsEqual("ambient");
            AssertInt((int)events[4]["computed_bound"]).IsEqual(371);
            AssertInt((int)events[4]["shield_cap"]).IsEqual(3);
            AssertThat((bool)events[4]["setup_ok"]).IsTrue();
        }

        [TestCase]
        public void ConfigureRuntimeDefaults_AfterFallbackWrite_InstallsCallbacksAndResetClearsThem()
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), $"capy_demo_report_logging_{Guid.NewGuid():N}.json");
            try
            {
                DemoReport.ResetDelegates();
                DemoReport.Enable(path);
                DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 10);
                DemoReport.Write(finalPlayerSize: 2, finalBotCount: 1);

                var info = new List<string>();
                var errors = new List<string>();
                DemoReport.ConfigureRuntimeDefaults(info.Add, errors.Add);
                DemoReport.Write(finalPlayerSize: 3, finalBotCount: 2);

                AssertInt(info.Count).IsEqual(1);
                AssertString(info[0]).IsEqual($"[DemoReport] Wrote report to {path}");
                AssertInt(errors.Count).IsEqual(0);

                DemoReport.ResetDelegates();
                DemoReport.Write(finalPlayerSize: 4, finalBotCount: 3);
                AssertInt(info.Count).IsEqual(1);
                AssertInt(errors.Count).IsEqual(0);
            }
            finally
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
        }

        [TestCase]
        public void ConfigureRuntimeDefaults_DoesNotOverwriteExplicitCallbacks_OnFailedWrite()
        {
            string directory = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), $"capy_demo_report_failure_{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            try
            {
                var explicitInfo = new List<string>();
                var explicitErrors = new List<string>();
                var defaultInfo = new List<string>();
                var defaultErrors = new List<string>();
                DemoReport.ResetDelegates();
                DemoReport.InfoAction = explicitInfo.Add;
                DemoReport.ErrorAction = explicitErrors.Add;
                DemoReport.ConfigureRuntimeDefaults(defaultInfo.Add, defaultErrors.Add);
                DemoReport.Enable(directory);
                DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 10);

                DemoReport.Write(finalPlayerSize: 2, finalBotCount: 1);

                AssertInt(explicitInfo.Count).IsEqual(0);
                AssertInt(explicitErrors.Count).IsEqual(1);
                AssertString(explicitErrors[0]).StartsWith("[DemoReport] Failed to write report: ");
                AssertInt(defaultInfo.Count).IsEqual(0);
                AssertInt(defaultErrors.Count).IsEqual(0);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        private static List<Dictionary<string, object>> GetSnapshots()
        {
            var field = typeof(DemoReport).GetField("_snapshots", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }

        private static List<Dictionary<string, object>> GetPickupEvents()
        {
            var field = typeof(DemoReport).GetField(
                "_pickupEvents", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }

        private static List<Dictionary<string, object>> GetBalanceEvents()
        {
            var field = typeof(DemoReport).GetField(
                "_balanceEvents", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }
    }
}
