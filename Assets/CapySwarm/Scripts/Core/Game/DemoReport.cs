using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CapySwarm.Game
{
    /// <summary>
    /// Collects demo-run telemetry (counters, snapshots, assertion failures) and writes
    /// a single end-of-run JSON report. This is the primary automation truth artifact.
    /// </summary>
    public static class DemoReport
    {
        private static readonly Action<string> NoOpLogAction = _ => { };

        private static bool _enabled = false;
        private static string _path = null;
        private static Action<string> _infoAction = null;
        private static Action<string> _errorAction = null;

        private static readonly Dictionary<string, int> _counters = new();
        private static readonly List<Dictionary<string, object>> _snapshots = new();
        private static readonly List<Dictionary<string, object>> _abilityPicks = new();
        private static readonly List<Dictionary<string, object>> _abilityEvents = new();
        private static readonly List<Dictionary<string, object>> _balanceEvents = new();
        private static readonly List<Dictionary<string, object>> _pickupEvents = new();
        private static readonly List<Dictionary<string, object>> _failures = new();

        private static string _arena = "unknown";
        private static string _mode = "unknown";
        private static int? _seed = null;
        private static int _runSeconds = 0;
        private static int _fixedFps = 60;

        public static void Enable(string path)
        {
            _enabled = !string.IsNullOrWhiteSpace(path);
            _path = path;
        }

        public static bool IsEnabled => _enabled;
        public static string Path => _path;

        public static Action<string> InfoAction
        {
            get => _infoAction ?? NoOpLogAction;
            set => _infoAction = value;
        }

        public static Action<string> ErrorAction
        {
            get => _errorAction ?? NoOpLogAction;
            set => _errorAction = value;
        }

        internal static void ConfigureRuntimeDefaults(Action<string> info, Action<string> error)
        {
            if (_infoAction == null)
                _infoAction = info;
            if (_errorAction == null)
                _errorAction = error;
        }

        public static void ResetDelegates()
        {
            _infoAction = null;
            _errorAction = null;
        }

        public static void Begin(string arena, string mode, int? seed, int runSeconds, int fixedFps = 60)
        {
            _arena = arena;
            _mode = mode;
            _seed = seed;
            _runSeconds = runSeconds;
            _fixedFps = fixedFps;

            _counters.Clear();
            _snapshots.Clear();
            _abilityPicks.Clear();
            _abilityEvents.Clear();
            _balanceEvents.Clear();
            _pickupEvents.Clear();
            _failures.Clear();

            _counters["total_spawns"] = 0;
            _counters["total_pickups"] = 0;
            _counters["total_battles"] = 0;
            _counters["total_respawns"] = 0;
            _counters["ability_picks"] = 0;
            _counters["ability_events"] = 0;
        }

        public static void Inc(string counterKey, int delta = 1)
        {
            if (!IsEnabled)
                return;

            if (!_counters.ContainsKey(counterKey))
                _counters[counterKey] = 0;
            _counters[counterKey] += delta;
        }

        public static int GetCounter(string counterKey) => _counters.TryGetValue(counterKey, out int v) ? v : 0;

        public static void AddSnapshot(
            int frame,
            float tSeconds,
            float playerX,
            float playerY,
            int playerSize,
            int botCount,
            int battleScore,
            int abilitiesChosen,
            int nextAbilityScoreThreshold,
            int pressureLevel,
            int energySpawnRateLevel,
            float speedMultiplier,
            object botMetrics = null,
            int livesRemaining = 0,
            int maxHerdSize = 0,
            int botsDefeated = 0,
            int coinPickupsCollected = 0,
            int coinsCollected = 0,
            int foodActive = 0,
            int coinActive = 0,
            int shieldActive = 0,
            int energyActive = 0)
        {
            if (!IsEnabled)
                return;

            var snap = new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["player_x"] = playerX,
                ["player_y"] = playerY,
                ["player_size"] = playerSize,
                ["bot_count"] = botCount,
                ["battle_score"] = battleScore,
                ["abilities_chosen"] = abilitiesChosen,
                ["next_ability_score_threshold"] = nextAbilityScoreThreshold,
                ["difficulty_level"] = pressureLevel,
                ["pressure_level"] = pressureLevel,
                ["energy_spawn_rate_level"] = energySpawnRateLevel,
                ["speed_multiplier"] = speedMultiplier,
                ["lives_remaining"] = livesRemaining,
                ["max_herd_size"] = maxHerdSize,
                ["bots_defeated"] = botsDefeated,
                ["coin_pickups_collected"] = coinPickupsCollected,
                ["coins_collected"] = coinsCollected,
                ["food_active"] = foodActive,
                ["coin_active"] = coinActive,
                ["shield_active"] = shieldActive,
                ["energy_active"] = energyActive,
            };

            if (botMetrics != null)
                snap["bot_metrics"] = botMetrics;

            _snapshots.Add(snap);
        }

        public static void AddAbilityPick(int frame, float tSeconds, string abilityId, int abilitiesChosen, int battleScore, int nextThreshold)
        {
            if (!IsEnabled)
                return;

            _abilityPicks.Add(new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["ability_id"] = abilityId,
                ["abilities_chosen"] = abilitiesChosen,
                ["battle_score"] = battleScore,
                ["next_ability_score_threshold"] = nextThreshold,
            });

            Inc("ability_picks", 1);
        }

        public static void AddAbilityEvent(int frame, float tSeconds, string eventName, string abilityId, Dictionary<string, object> fields = null)
        {
            if (!IsEnabled)
                return;

            var entry = new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["event"] = eventName,
                ["ability_id"] = string.IsNullOrWhiteSpace(abilityId) ? "none" : abilityId,
            };

            if (fields != null)
            {
                foreach (var kv in fields)
                    entry[kv.Key] = kv.Value;
            }

            _abilityEvents.Add(entry);
            Inc("ability_events", 1);
        }

        /// <summary>
        /// Adds one ordered balance outcome. The method is deliberately gated before creating the
        /// event dictionary so normal runtime (non-demo) frames remain allocation-free.
        /// </summary>
        public static void AddBalanceEvent(
            int frame,
            float tSeconds,
            string eventName,
            Dictionary<string, object> fields = null)
        {
            if (!IsEnabled)
                return;

            var entry = new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["event"] = eventName,
            };

            if (fields != null)
            {
                foreach (var kv in fields)
                    entry[kv.Key] = kv.Value;
            }

            _balanceEvents.Add(entry);
        }

        public static void AddPickupEvent(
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
            if (!IsEnabled)
                return;

            _pickupEvents.Add(new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["event"] = "pickup_stream_attempt",
                ["stream"] = stream,
                ["source"] = source,
                ["pending_before"] = pendingBefore,
                ["new_request"] = newRequest,
                ["attempted"] = attempted,
                ["normal_spawned"] = normalSpawned,
                ["replaced"] = replaced,
                ["pending_after"] = pendingAfter,
                ["stream_active"] = streamActive,
                ["source_active"] = sourceActive,
                ["total_active"] = totalActive,
                ["normal_positions"] = normalPositions,
                ["replacement_positions"] = replacementPositions,
            });
        }

        public static void AddPickupProofSetup(
            int frame,
            float tSeconds,
            int computedBound,
            int prefillTotal,
            int foodCap,
            int ambientCoinCap,
            int shieldCap,
            int energyCap,
            int rewardCap,
            float playerX,
            float playerY,
            float earnedRewardX,
            float earnedRewardY,
            int accountingStartTotal,
            int ambientStartTotal,
            int rewardStartTotal,
            bool setupOk)
        {
            if (!IsEnabled)
                return;

            _pickupEvents.Add(new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["event"] = "pickup_proof_setup",
                ["computed_bound"] = computedBound,
                ["prefill_total"] = prefillTotal,
                ["food_cap"] = foodCap,
                ["ambient_coin_cap"] = ambientCoinCap,
                ["shield_cap"] = shieldCap,
                ["energy_cap"] = energyCap,
                ["reward_cap"] = rewardCap,
                ["player_x"] = playerX,
                ["player_y"] = playerY,
                ["earned_reward_x"] = earnedRewardX,
                ["earned_reward_y"] = earnedRewardY,
                ["accounting_start_total"] = accountingStartTotal,
                ["ambient_start_total"] = ambientStartTotal,
                ["reward_start_total"] = rewardStartTotal,
                ["setup_ok"] = setupOk,
            });
        }

        public static void AddPickupProofMember(
            int frame,
            float tSeconds,
            string stream,
            string role,
            string type,
            string source,
            int acquisitionId,
            float positionX,
            float positionY,
            float ageAtSetup,
            float eligibleAtSeconds)
        {
            if (!IsEnabled)
                return;

            _pickupEvents.Add(new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["event"] = "pickup_proof_member",
                ["stream"] = stream,
                ["role"] = role,
                ["type"] = type,
                ["source"] = source,
                ["acquisition_id"] = acquisitionId,
                ["position_x"] = positionX,
                ["position_y"] = positionY,
                ["age_at_setup"] = ageAtSetup,
                ["eligible_at_seconds"] = eligibleAtSeconds,
            });
        }

        public static void AddPickupProofObservation(
            int frame,
            float tSeconds,
            string stream,
            int protectedAcquisitionId,
            bool protectedActive,
            string protectedType,
            string protectedSource,
            float protectedPositionX,
            float protectedPositionY,
            int eligibleAcquisitionId,
            bool eligibleActive,
            int replacementOriginAcquisitionId,
            int replacementAcquisitionId,
            float replacementPositionX,
            float replacementPositionY)
        {
            if (!IsEnabled)
                return;

            _pickupEvents.Add(new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["event"] = "pickup_proof_observation",
                ["stream"] = stream,
                ["protected_acquisition_id"] = protectedAcquisitionId,
                ["protected_active"] = protectedActive,
                ["protected_type"] = protectedType,
                ["protected_source"] = protectedSource,
                ["protected_position_x"] = protectedPositionX,
                ["protected_position_y"] = protectedPositionY,
                ["eligible_acquisition_id"] = eligibleAcquisitionId,
                ["eligible_active"] = eligibleActive,
                ["replacement_origin_acquisition_id"] = replacementOriginAcquisitionId,
                ["replacement_acquisition_id"] = replacementAcquisitionId,
                ["replacement_position_x"] = replacementPositionX,
                ["replacement_position_y"] = replacementPositionY,
            });
        }

        public static void AddPickupProofCapture(
            int frame,
            float tSeconds,
            int captureIndex,
            string stream,
            string phase,
            int subjectAcquisitionId,
            bool subjectActive,
            string subjectType,
            string subjectSource,
            float subjectPositionX,
            float subjectPositionY)
        {
            if (!IsEnabled)
                return;

            _pickupEvents.Add(new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["event"] = "pickup_proof_capture",
                ["capture_index"] = captureIndex,
                ["stream"] = stream,
                ["phase"] = phase,
                ["subject_acquisition_id"] = subjectAcquisitionId,
                ["subject_active"] = subjectActive,
                ["subject_type"] = subjectType,
                ["subject_source"] = subjectSource,
                ["subject_position_x"] = subjectPositionX,
                ["subject_position_y"] = subjectPositionY,
            });
        }

        public static void AddPickupEvent(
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
            if (!IsEnabled)
                return;

            _pickupEvents.Add(new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["event"] = "pickup_reward_batch",
                ["requested"] = requested,
                ["spawned"] = spawned,
                ["overflow_forfeited"] = overflowForfeited,
                ["active_before"] = activeBefore,
                ["active_after"] = activeAfter,
                ["defeat_x"] = defeatX,
                ["defeat_y"] = defeatY,
            });
        }

        public static void AddPickupEvent(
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
            if (!IsEnabled)
                return;

            _pickupEvents.Add(new Dictionary<string, object>
            {
                ["frame"] = frame,
                ["t_seconds"] = tSeconds,
                ["event"] = "pickup_lifecycle",
                ["action"] = action,
                ["type"] = type,
                ["source"] = source,
                ["source_active_before"] = sourceActiveBefore,
                ["source_active_after"] = sourceActiveAfter,
                ["total_active_before"] = totalActiveBefore,
                ["total_active_after"] = totalActiveAfter,
                ["position_x"] = positionX,
                ["position_y"] = positionY,
            });
        }

        public static void AddFailure(string id, string message, int frame)
        {
            if (!IsEnabled)
                return;

            _failures.Add(new Dictionary<string, object>
            {
                ["id"] = id,
                ["message"] = message,
                ["frame"] = frame,
            });
        }

        public static int FailureCount => _failures.Count;

        public static void Write(
            int finalPlayerSize,
            int finalBotCount,
            string endReason = "duration",
            Dictionary<string, object> finalSummary = null)
        {
            if (!_enabled || string.IsNullOrWhiteSpace(_path))
                return;

            var payload = new Dictionary<string, object>
            {
                ["version"] = 1,
                ["arena"] = _arena,
                ["mode"] = _mode,
                ["seed"] = _seed.HasValue ? _seed.Value : "none",
                ["run_seconds"] = _runSeconds,
                ["fixed_fps"] = _fixedFps,
                ["counters"] = _counters,
                ["final_player_size"] = finalPlayerSize,
                ["final_bot_count"] = finalBotCount,
                ["end_reason"] = string.IsNullOrWhiteSpace(endReason) ? "duration" : endReason,
                ["final_summary"] = finalSummary ?? new Dictionary<string, object>(),
                ["assertion_failures"] = _failures.Count,
                ["failures"] = _failures,
                ["snapshots"] = _snapshots,
                ["ability_picks"] = _abilityPicks,
                ["ability_events"] = _abilityEvents,
                ["balance_events"] = _balanceEvents,
                ["pickup_events"] = _pickupEvents,
            };

            try
            {
                var dir = System.IO.Path.GetDirectoryName(_path);
                if (!string.IsNullOrWhiteSpace(dir))
                    Directory.CreateDirectory(dir);

                var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
                {
                    WriteIndented = true,
                });

                File.WriteAllText(_path, json);
                InfoAction($"[DemoReport] Wrote report to {_path}");
            }
            catch (Exception ex)
            {
                ErrorAction($"[DemoReport] Failed to write report: {ex.Message}");
            }
        }
    }
}
