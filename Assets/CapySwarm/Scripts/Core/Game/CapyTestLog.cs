using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CapySwarm.Game
{
    /// <summary>
    /// Structured log emitter for CAPYTEST automation testing.
    /// Format: CAPYTEST v=1 event=<name> key=value ...
    /// </summary>
    public static class CapyTestLog
    {
        private const string Prefix = "CAPYTEST v=1";
        private static bool _enabled = false;

        public static bool IsEnabled => _enabled;

        public static void Enable() => _enabled = true;
        public static void Disable() => _enabled = false;

        // For testing: last formatted line (before print)
        private static string _lastFormattedLine = null;
        public static string LastFormattedLine => _lastFormattedLine;

        private static readonly Action<string> NoOpPrintAction = _ => { };

        // Explicit/configured state stays distinct from the no-op fallback so Runtime can install
        // its logger even if an engine-free caller used this property first.
        private static Action<string> _printAction = null;

        /// <summary>
        /// Delegate for printing log lines. Runtime installs its engine logger through
        /// <see cref="ConfigureRuntimeDefault"/>; engine-free callers default to a no-op.
        /// </summary>
        public static Action<string> PrintAction
        {
            get => _printAction ?? NoOpPrintAction;
            set => _printAction = value;
        }

        internal static void ConfigureRuntimeDefault(Action<string> print)
        {
            if (_printAction == null)
                _printAction = print;
        }

        public static void ResetDelegates()
        {
            _printAction = null;
        }

        private static void Log(string eventName, params (string key, object value)[] fields)
        {
            if (!_enabled) return;

            _lastFormattedLine = FormatLine(eventName, fields);
            PrintAction(_lastFormattedLine);
        }

        /// <summary>
        /// Format a log line without printing. Useful for testing.
        /// </summary>
        public static string FormatLine(string eventName, params (string key, object value)[] fields)
        {
            var sb = new StringBuilder(Prefix);
            sb.Append($" event={eventName}");

            foreach (var (key, value) in fields)
            {
                var v = value is IFormattable formattable
                    ? formattable.ToString(null, CultureInfo.InvariantCulture)
                    : value?.ToString() ?? "none";
                // Escape spaces in values
                if (v.Contains(' '))
                    v = $"\"{v}\"";
                sb.Append($" {key}={v}");
            }

            return sb.ToString();
        }

        public static void RunStart(string arena, string mode, int? seed, int runSeconds,
            bool captureEnabled, float? captureStartSeconds = null, float? captureEverySeconds = null,
            float? snapshotEverySeconds = null, string reportPath = null)
        {
            var fields = new System.Collections.Generic.List<(string, object)>
            {
                ("arena", arena),
                ("mode", mode),
                ("seed", seed.HasValue ? seed.Value : (object)"none"),
                ("run_seconds", runSeconds),
                ("capture_enabled", captureEnabled.ToString().ToLowerInvariant())
            };

            if (captureEnabled)
            {
                if (captureStartSeconds.HasValue)
                    fields.Add(("capture_start_seconds", captureStartSeconds.Value));
                if (captureEverySeconds.HasValue)
                    fields.Add(("capture_every_seconds", captureEverySeconds.Value));
            }

            if (snapshotEverySeconds.HasValue)
                fields.Add(("snapshot_every_seconds", snapshotEverySeconds.Value));

            fields.Add(("report_path", reportPath ?? "none"));

            Log("run_start", fields.ToArray());
        }

        public static void Spawn(string type, int count, int total, string enemyType = null)
        {
            if (enemyType != null)
                Log("spawn", ("type", type), ("enemy_type", enemyType), ("count", count), ("total", total));
            else
                Log("spawn", ("type", type), ("count", count), ("total", total));
        }

        public static void Pickup(string type, string by, int playerSize)
        {
            Log("pickup", ("type", type), ("by", by), ("player_size", playerSize));
        }

        public static void PickupStreamAttempt(
            int frame,
            float tSeconds,
            string stream,
            string source,
            int pendingBefore,
            int newRequest,
            int attempted,
            int normalSpawned,
            int replaced,
            int pendingAfter,
            int streamActive,
            int sourceActive,
            int totalActive,
            string normalPositions,
            string replacementPositions)
        {
            if (!_enabled)
                return;

            Log("pickup_stream_attempt",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("stream", stream),
                ("source", source),
                ("pending_before", pendingBefore),
                ("new_request", newRequest),
                ("attempted", attempted),
                ("normal_spawned", normalSpawned),
                ("replaced", replaced),
                ("pending_after", pendingAfter),
                ("stream_active", streamActive),
                ("source_active", sourceActive),
                ("total_active", totalActive),
                ("normal_positions", normalPositions),
                ("replacement_positions", replacementPositions));
        }

        public static void PickupRewardBatch(
            int frame,
            float tSeconds,
            int requested,
            int spawned,
            int overflowForfeited,
            int activeBefore,
            int activeAfter,
            float defeatX,
            float defeatY)
        {
            if (!_enabled)
                return;

            Log("pickup_reward_batch",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("requested", requested),
                ("spawned", spawned),
                ("overflow_forfeited", overflowForfeited),
                ("active_before", activeBefore),
                ("active_after", activeAfter),
                ("defeat_x", defeatX),
                ("defeat_y", defeatY));
        }

        public static void PickupLifecycle(
            int frame,
            float tSeconds,
            string action,
            string type,
            string source,
            int sourceActiveBefore,
            int sourceActiveAfter,
            int totalActiveBefore,
            int totalActiveAfter,
            float positionX,
            float positionY)
        {
            if (!_enabled)
                return;

            Log("pickup_lifecycle",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("action", action),
                ("type", type),
                ("source", source),
                ("source_active_before", sourceActiveBefore),
                ("source_active_after", sourceActiveAfter),
                ("total_active_before", totalActiveBefore),
                ("total_active_after", totalActiveAfter),
                ("position_x", positionX),
                ("position_y", positionY));
        }

        public static void AbilityChoiceOpened(int frame, float tSeconds, string source)
        {
            Log("ability_choice_opened",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("source", source));
        }

        public static void AbilityChoicesRolled(int frame, float tSeconds, string source, IReadOnlyList<string> choices)
        {
            Log("ability_choices_rolled",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("source", source),
                ("choices", JoinValues(choices)));
        }

        public static void AbilityRerolled(int frame, float tSeconds, string source, int rerollCount, IReadOnlyList<string> choices)
        {
            Log("ability_rerolled",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("source", source),
                ("reroll_count", rerollCount),
                ("choices", JoinValues(choices)));
        }

        public static void AbilityPicked(int frame, float tSeconds, string abilityId, int tier, int abilitiesChosen, string source)
        {
            Log("ability_picked",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("ability_id", abilityId),
                ("tier", tier),
                ("abilities_chosen", abilitiesChosen),
                ("source", source));
        }

        public static void AbilityCast(int frame, float tSeconds, string abilityId, int tier, int count)
        {
            Log("ability_cast",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("ability_id", abilityId),
                ("tier", tier),
                ("count", count));
        }

        public static void AbilityHit(int frame, float tSeconds, string abilityId, int damage, bool defeated)
        {
            Log("ability_hit",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("ability_id", abilityId),
                ("damage", damage),
                ("defeated", defeated.ToString().ToLowerInvariant()));
        }

        public static void AbilityDefeat(int frame, float tSeconds, string abilityId, int damage)
        {
            Log("ability_defeat",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("ability_id", abilityId),
                ("damage", damage));
        }

        public static void AbilityChargeAbsorbed(int frame, float tSeconds, string abilityId, int chargesRemaining)
        {
            Log("ability_charge_absorbed",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("ability_id", abilityId),
                ("charges_remaining", chargesRemaining));
        }

        public static void AbilityCooldownsReset(int frame, float tSeconds, string source)
        {
            Log("ability_cooldowns_reset",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("source", source));
        }

        /// <summary>Emitted when a tier change crosses an evolution boundary
        /// (2-&gt;3 or 4-&gt;5) -- see AbilityChoiceSystem.DidCrossStageBoundary. Fresh grants never
        /// reach this event.</summary>
        public static void AbilityEvolved(int frame, float tSeconds, string abilityId, int fromStage, int toStage, int tier, string source)
        {
            Log("ability_evolved",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("ability_id", abilityId),
                ("from_stage", fromStage),
                ("to_stage", toStage),
                ("tier", tier),
                ("source", source));
        }

        /// <summary>Emitted once per selected goal at round start
        /// (RunGoalsOrchestrator.SelectFor) -- no frame/t_seconds, since selection happens before
        /// FixedUpdate starts ticking the round.</summary>
        public static void GoalSelected(string goalId, string axis, int threshold)
        {
            Log("goal_selected",
                ("goal_id", goalId),
                ("axis", axis),
                ("threshold", threshold));
        }

        /// <summary>Emitted exactly once per goal, the frame its
        /// stat first crosses its threshold -- see RunGoalsOrchestrator.Tick's completion latch.</summary>
        public static void GoalCompleted(int frame, float tSeconds, string goalId, int threshold, int bonus)
        {
            Log("goal_completed",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("goal_id", goalId),
                ("threshold", threshold),
                ("bonus", bonus));
        }

        public static void Battle(int playerSizeBefore, int playerSizeAfter, int botSizeBefore, int botSizeAfter, string result)
        {
            Log("battle",
                ("player_size_before", playerSizeBefore),
                ("player_size_after", playerSizeAfter),
                ("bot_size_before", botSizeBefore),
                ("bot_size_after", botSizeAfter),
                ("result", result));
        }

        public static void BattleContact(float leaderDistance, float minSegmentDistance, float contactRadius)
        {
            Log("battle_contact",
                ("leader_distance", leaderDistance),
                ("min_segment_distance", minSegmentDistance),
                ("contact_radius", contactRadius));
        }

        public static void RespawnScheduled(string enemyType, float delaySeconds, int? frame = null, float? tSeconds = null)
        {
            if (frame.HasValue && tSeconds.HasValue)
            {
                Log("respawn_scheduled",
                    ("enemy_type", enemyType),
                    ("delay_seconds", delaySeconds),
                    ("frame", frame.Value),
                    ("t_seconds", tSeconds.Value));
                return;
            }

            Log("respawn_scheduled", ("enemy_type", enemyType), ("delay_seconds", delaySeconds));
        }

        public static void Respawned(string enemyType, float posX, float posY)
        {
            Log("respawned", ("enemy_type", enemyType), ("position_x", posX), ("position_y", posY));
        }

        public static void Snapshot(int frame, float tSeconds, float playerX, float playerY, int playerSize, int botCount)
        {
            Log("snapshot",
                ("frame", frame),
                ("t_seconds", tSeconds),
                ("player_x", playerX),
                ("player_y", playerY),
                ("player_size", playerSize),
                ("bot_count", botCount));
        }

        public static void AssertionFailed(string id, string message, int frame)
        {
            Log("assertion_failed", ("id", id), ("message", message), ("frame", frame));
        }

        public static void Report(string path, string format = "json")
        {
            Log("report", ("path", path), ("format", format));
        }

        public static void Summary(int totalSpawns, int totalPickups, int totalBattles, int totalRespawns,
            int finalPlayerSize, int finalBotCount, int assertionFailures)
        {
            Log("summary",
                ("total_spawns", totalSpawns),
                ("total_pickups", totalPickups),
                ("total_battles", totalBattles),
                ("total_respawns", totalRespawns),
                ("final_player_size", finalPlayerSize),
                ("final_bot_count", finalBotCount),
                ("assertion_failures", assertionFailures));
        }

        private static string JoinValues(IReadOnlyList<string> values)
        {
            if (values == null || values.Count == 0)
                return "none";

            return string.Join(",", values);
        }
    }
}
