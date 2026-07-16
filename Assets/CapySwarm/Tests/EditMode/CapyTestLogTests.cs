namespace CapySwarm.Tests
{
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
    }
}
