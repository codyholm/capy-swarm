namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.Globalization;
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using Before = NUnit.Framework.SetUpAttribute;
    using After = NUnit.Framework.TearDownAttribute;

    [TestSuite]
    public class CapyTestLogTests
    {
        [Before]
        public void Setup()
        {
            // Replace Unity print with no-op to avoid Unity runtime dependency
            CapyTestLog.PrintAction = _ => { };
            CapyTestLog.Disable();
        }

        [After]
        public void Teardown()
        {
            CapyTestLog.Disable();
            CapyTestLog.ResetDelegates();
        }

        [TestCase]
        public void FormatLine_BasicEvent_HasCorrectPrefix()
        {
            var line = CapyTestLog.FormatLine("test_event");
            AssertString(line).StartsWith("CAPYTEST v=1");
            AssertString(line).Contains("event=test_event");
        }

        [TestCase]
        public void FormatLine_WithFields_FormatsKeyValuePairs()
        {
            var line = CapyTestLog.FormatLine("spawn",
                ("type", "bot"),
                ("count", 3),
                ("total", 10));

            AssertString(line).Contains("type=bot");
            AssertString(line).Contains("count=3");
            AssertString(line).Contains("total=10");
        }

        [TestCase]
        public void FormatLine_ValueWithSpaces_IsQuoted()
        {
            var line = CapyTestLog.FormatLine("test",
                ("message", "hello world"));

            AssertString(line).Contains("message=\"hello world\"");
        }

        [TestCase]
        public void FormatLine_NullValue_BecomesNone()
        {
            var line = CapyTestLog.FormatLine("test",
                ("value", (object)null));

            AssertString(line).Contains("value=none");
        }

        [TestCase]
        public void FormatLine_Snapshot_HasAllRequiredFields()
        {
            var line = CapyTestLog.FormatLine("snapshot",
                ("frame", 100),
                ("t_seconds", 1.5f),
                ("player_x", 100.5f),
                ("player_y", 200.5f),
                ("player_size", 5),
                ("bot_count", 3));

            AssertString(line).Contains("event=snapshot");
            AssertString(line).Contains("frame=100");
            AssertString(line).Contains("t_seconds=");
            AssertString(line).Contains("player_x=");
            AssertString(line).Contains("player_y=");
            AssertString(line).Contains("player_size=5");
            AssertString(line).Contains("bot_count=3");
        }

        [TestCase]
        public void FormatLine_Battle_HasResultField()
        {
            var line = CapyTestLog.FormatLine("battle",
                ("player_size_before", 5),
                ("player_size_after", 6),
                ("bot_size_before", 4),
                ("bot_size_after", 3),
                ("result", "player_won"));

            AssertString(line).Contains("result=player_won");
        }

        [TestCase]
        public void Pickup_WhenEnabled_SetsLastFormattedLine()
        {
            CapyTestLog.Enable();
            CapyTestLog.Pickup("food", "player", 5);

            AssertString(CapyTestLog.LastFormattedLine).Contains("event=pickup");
            AssertString(CapyTestLog.LastFormattedLine).Contains("type=food");
            AssertString(CapyTestLog.LastFormattedLine).Contains("by=player");
            AssertString(CapyTestLog.LastFormattedLine).Contains("player_size=5");

            CapyTestLog.Disable();
        }

        [TestCase]
        public void PickupStreamAttempt_WhenEnabled_LogsExactOrderedSchemaWithInvariantNumbers()
        {
            CultureInfo previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            CapyTestLog.Enable();
            try
            {
                CapyTestLog.PickupStreamAttempt(
                    240, 4.5f, "ambient_coin", "ambient", 1, 2, 2, 1, 1, 0,
                    100, 109, 309, "10.25,20.5", "30.75,40.125");

                AssertString(CapyTestLog.LastFormattedLine).IsEqual(
                    "CAPYTEST v=1 event=pickup_stream_attempt frame=240 t_seconds=4.5 " +
                    "stream=ambient_coin source=ambient pending_before=1 new_request=2 attempted=2 " +
                    "normal_spawned=1 replaced=1 pending_after=0 stream_active=100 source_active=109 " +
                    "total_active=309 normal_positions=10.25,20.5 replacement_positions=30.75,40.125");
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [TestCase]
        public void PickupRewardAndLifecycle_WhenEnabled_LogExactOrderedSchemas()
        {
            CapyTestLog.Enable();

            CapyTestLog.PickupRewardBatch(300, 5f, 5, 5, 3, 198, 200, 500f, 700f);
            AssertString(CapyTestLog.LastFormattedLine).IsEqual(
                "CAPYTEST v=1 event=pickup_reward_batch frame=300 t_seconds=5 requested=5 spawned=5 " +
                "overflow_forfeited=3 active_before=198 active_after=200 defeat_x=500 defeat_y=700");

            CapyTestLog.PickupLifecycle(
                301, 5.25f, "expired", "coin", "battle_reward",
                200, 199, 371, 370, 1900.5f, 800.25f);
            AssertString(CapyTestLog.LastFormattedLine).IsEqual(
                "CAPYTEST v=1 event=pickup_lifecycle frame=301 t_seconds=5.25 action=expired " +
                "type=coin source=battle_reward source_active_before=200 source_active_after=199 " +
                "total_active_before=371 total_active_after=370 position_x=1900.5 position_y=800.25");
        }

        [TestCase]
        public void AbilityPicked_WhenEnabled_LogsAbilityTelemetryFields()
        {
            CapyTestLog.Enable();
            CapyTestLog.AbilityPicked(12, 3.5f, "SnackToss", 2, 4, "demo_flag");

            var line = CapyTestLog.LastFormattedLine;
            AssertString(line).Contains("event=ability_picked");
            AssertString(line).Contains("frame=12");
            AssertString(line).Contains("ability_id=SnackToss");
            AssertString(line).Contains("tier=2");
            AssertString(line).Contains("abilities_chosen=4");
            AssertString(line).Contains("source=demo_flag");

            CapyTestLog.Disable();
        }

        [TestCase]
        public void AbilityCast_WhenEnabled_LogsAbilityAndCastCount()
        {
            CapyTestLog.Enable();
            CapyTestLog.AbilityCast(18, 4.25f, "ThunderLash", 5, 1);

            var line = CapyTestLog.LastFormattedLine;
            AssertString(line).Contains("event=ability_cast");
            AssertString(line).Contains("ability_id=ThunderLash");
            AssertString(line).Contains("tier=5");
            AssertString(line).Contains("count=1");

            CapyTestLog.Disable();
        }

        [TestCase]
        public void AbilityEvolved_WhenEnabled_LogsStageTransitionFields()
        {
            CapyTestLog.Enable();
            CapyTestLog.AbilityEvolved(24, 6.5f, "SnackToss", 0, 1, 3, "threshold_overlay");

            var line = CapyTestLog.LastFormattedLine;
            AssertString(line).Contains("event=ability_evolved");
            AssertString(line).Contains("ability_id=SnackToss");
            AssertString(line).Contains("from_stage=0");
            AssertString(line).Contains("to_stage=1");
            AssertString(line).Contains("tier=3");
            AssertString(line).Contains("source=threshold_overlay");

            CapyTestLog.Disable();
        }

        [TestCase]
        public void GoalSelected_WhenEnabled_LogsAxisAndThresholdFields_NoFrameOrTimeFields()
        {
            CapyTestLog.Enable();
            CapyTestLog.GoalSelected("herd_25_any", "HerdSize", 25);

            var line = CapyTestLog.LastFormattedLine;
            AssertString(line).Contains("event=goal_selected");
            AssertString(line).Contains("goal_id=herd_25_any");
            AssertString(line).Contains("axis=HerdSize");
            AssertString(line).Contains("threshold=25");
            AssertBool(line.Contains("frame=")).IsFalse();
            AssertBool(line.Contains("t_seconds=")).IsFalse();

            CapyTestLog.Disable();
        }

        [TestCase]
        public void GoalCompleted_WhenEnabled_LogsFrameThresholdAndBonusFields()
        {
            CapyTestLog.Enable();
            CapyTestLog.GoalCompleted(42, 12.5f, "herd_25_any", 25, 25);

            var line = CapyTestLog.LastFormattedLine;
            AssertString(line).Contains("event=goal_completed");
            AssertString(line).Contains("frame=42");
            AssertString(line).Contains("t_seconds=");
            AssertString(line).Contains("goal_id=herd_25_any");
            AssertString(line).Contains("threshold=25");
            AssertString(line).Contains("bonus=25");

            CapyTestLog.Disable();
        }

        [TestCase]
        public void RespawnScheduled_WithFrameAndTime_EmitsBothFields()
        {
            const int frame = 864;
            const float tSeconds = 14.4f;
            CapyTestLog.Enable();

            CapyTestLog.RespawnScheduled("hedgehog", 3.23f, frame, tSeconds);

            var line = CapyTestLog.LastFormattedLine;
            AssertString(line).Contains("event=respawn_scheduled");
            AssertString(line).Contains($"frame={frame}");
            AssertString(line).Contains($"t_seconds={tSeconds}");
        }

        [TestCase]
        public void Summary_HasAllCounterFields()
        {
            CapyTestLog.Enable();
            CapyTestLog.Summary(10, 20, 5, 3, 15, 4, 0);

            var line = CapyTestLog.LastFormattedLine;
            AssertString(line).Contains("total_spawns=10");
            AssertString(line).Contains("total_pickups=20");
            AssertString(line).Contains("total_battles=5");
            AssertString(line).Contains("total_respawns=3");
            AssertString(line).Contains("final_player_size=15");
            AssertString(line).Contains("final_bot_count=4");
            AssertString(line).Contains("assertion_failures=0");
        }

        [TestCase]
        public void ConfigureRuntimeDefault_AfterFallbackUse_InstallsCallbackAndResetClearsIt()
        {
            CapyTestLog.ResetDelegates();
            CapyTestLog.Enable();
            CapyTestLog.Pickup("food", "player", 5);

            var lines = new List<string>();
            CapyTestLog.ConfigureRuntimeDefault(lines.Add);
            CapyTestLog.Pickup("coin", "player", 7);

            AssertInt(lines.Count).IsEqual(1);
            AssertString(lines[0]).IsEqual(
                "CAPYTEST v=1 event=pickup type=coin by=player player_size=7");

            CapyTestLog.Disable();
            CapyTestLog.ResetDelegates();
            AssertBool(CapyTestLog.IsEnabled).IsFalse();
            CapyTestLog.Enable();
            CapyTestLog.Pickup("shield", "player", 8);
            AssertInt(lines.Count).IsEqual(1);
        }

        [TestCase]
        public void ConfigureRuntimeDefault_DoesNotOverwriteExplicitCallback()
        {
            CapyTestLog.ResetDelegates();
            var explicitLines = new List<string>();
            var defaultLines = new List<string>();
            CapyTestLog.PrintAction = explicitLines.Add;

            CapyTestLog.ConfigureRuntimeDefault(defaultLines.Add);
            CapyTestLog.Enable();
            CapyTestLog.Pickup("energy", "player", 9);

            AssertInt(explicitLines.Count).IsEqual(1);
            AssertString(explicitLines[0]).IsEqual(
                "CAPYTEST v=1 event=pickup type=energy by=player player_size=9");
            AssertInt(defaultLines.Count).IsEqual(0);
        }
    }
}
