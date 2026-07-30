using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    /// <summary>
    /// Minimal command-line flag helper for deterministic demo/autoplay runs.
    /// Use with: `<player> --demo [--demo_arena=mall|ohio|pool_party|backrooms|night_market|volcano_valley|sprite_showcase] [--demo_mode=arcade|endless] [--demo_hide_ui]`.
    /// </summary>
    public static class DemoMode
    {
        private const string FlagDemo = "--demo";
        private const string FlagHideUi = "--demo_hide_ui";
        private const string FlagShowJoystick = "--demo_show_joystick";
        private const string FlagPickupStreamProof = "--demo_pickup_stream_proof";
        private const string ArenaPrefix = "--demo_arena=";
        private const string ModePrefix = "--demo_mode=";
        private const string CaptureDirPrefix = "--demo_capture_dir=";
        private const string CaptureEveryPrefix = "--demo_capture_every=";
        private const string CaptureCountPrefix = "--demo_capture_count=";

        // New flags for gameplay autotest suite
        private const string SeedPrefix = "--demo_seed=";
        private const string RunSecondsPrefix = "--demo_run_seconds=";
        private const string CaptureStartSecondsPrefix = "--demo_capture_start_seconds=";
        private const string CaptureEverySecondsPrefix = "--demo_capture_every_seconds=";
        private const string SnapshotEverySecondsPrefix = "--demo_snapshot_every_seconds=";
        private const string ReportPathPrefix = "--demo_report_path=";
        private const string FlagNoScreenshots = "--demo_no_screenshots";
        private const string LogLevelPrefix = "--demo_log_level=";
        private const string ForceAbilityPrefix = "--demo_force_ability=";
        private const string ForceAbilityTierPrefix = "--demo_force_ability_tier=";
        private const string AbilityPlanPrefix = "--demo_ability_plan=";
        private const string OpenAbilityChoiceAtPrefix = "--demo_open_ability_choice_at=";
        private const string RerollBeforePickPrefix = "--demo_reroll_before_pick=";
        private const string CaptureOnAbilityPrefix = "--demo_capture_on_ability=";
        private const string SkinPrefix = "--demo_skin=";
        private const string FlagSpawnAllEnemies = "--demo_spawn_all_enemies";
        private const string SpawnEnemyPrefix = "--demo_spawn_enemy=";
        private const string SpawnEnemyCountPrefix = "--demo_spawn_enemy_count=";

        public readonly struct DemoAbilityPlanStep
        {
            public AbilityId AbilityId { get; }
            public int Tier { get; }
            public float AtSeconds { get; }

            public DemoAbilityPlanStep(AbilityId abilityId, int tier, float atSeconds)
            {
                AbilityId = abilityId;
                Tier = tier;
                AtSeconds = atSeconds;
            }
        }

        // Lazy-initialized args provider - allows tests to inject argument arrays before the real
        // process command line is touched. Mirrors the DemoRng/CapyTestLog lazy-delegate pattern.
        private static IArgsProvider _argsProvider = null;

        public static IArgsProvider ArgsProvider
        {
            get => _argsProvider ??= new EnvironmentArgsProvider();
            set => _argsProvider = value;
        }

        private static string[] Args => ArgsProvider.GetArgs();

        public static bool IsEnabled() => HasFlag(FlagDemo);

        public static bool HideUi() => HasFlag(FlagHideUi);

        public static bool ShowJoystick() => HasFlag(FlagShowJoystick);

        public static bool PickupStreamProof() => HasFlag(FlagPickupStreamProof);

        public static ArenaId? GetArenaOverride()
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(ArenaPrefix, StringComparison.Ordinal))
                    continue;

                var value = arg.Substring(ArenaPrefix.Length).Trim().ToLowerInvariant();
                return value switch
                {
                    "mall" => ArenaId.Mall,
                    "ohio" => ArenaId.Ohio,
                    "pool_party" => ArenaId.PoolParty,
                    "backrooms" => ArenaId.Backrooms,
                    "night_market" => ArenaId.NightMarket,
                    "volcano_valley" => ArenaId.VolcanoValley,
                    "sprite_showcase" => ArenaId.SpriteShowcase,
                    _ => null
                };
            }

            return null;
        }

        public static GameMode? GetModeOverride()
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(ModePrefix, StringComparison.Ordinal))
                    continue;

                var value = arg.Substring(ModePrefix.Length).Trim().ToLowerInvariant();
                return value switch
                {
                    "arcade" => GameMode.Arcade,
                    "endless" => GameMode.Endless,
                    _ => null
                };
            }

            return null;
        }

        public static string GetCaptureDir()
        {
            foreach (string arg in Args)
            {
                if (arg.StartsWith(CaptureDirPrefix, StringComparison.Ordinal))
                    return arg.Substring(CaptureDirPrefix.Length).Trim();
            }
            return null;
        }

        public static int GetCaptureEveryFrames(int defaultValue = 20)
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(CaptureEveryPrefix, StringComparison.Ordinal))
                    continue;

                if (int.TryParse(arg.Substring(CaptureEveryPrefix.Length).Trim(), out int value) && value > 0)
                    return value;
            }
            return defaultValue;
        }

        public static int GetCaptureCount(int defaultValue = 8)
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(CaptureCountPrefix, StringComparison.Ordinal))
                    continue;

                if (int.TryParse(arg.Substring(CaptureCountPrefix.Length).Trim(), out int value) && value > 0)
                    return value;
            }
            return defaultValue;
        }

        // =========================================================================
        // Gameplay Autotest Suite CLI Flags
        // =========================================================================

        public static int? GetSeed()
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(SeedPrefix, StringComparison.Ordinal))
                    continue;
                if (int.TryParse(arg.Substring(SeedPrefix.Length).Trim(), out int value))
                    return value;
            }
            return null;
        }

        public static int GetRunSeconds(int defaultValue = 12)
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(RunSecondsPrefix, StringComparison.Ordinal))
                    continue;
                if (int.TryParse(arg.Substring(RunSecondsPrefix.Length).Trim(), out int value) && value > 0)
                    return value;
            }
            return defaultValue;
        }

        public static float GetCaptureStartSeconds(float defaultValue = 0f)
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(CaptureStartSecondsPrefix, StringComparison.Ordinal))
                    continue;
                if (float.TryParse(arg.Substring(CaptureStartSecondsPrefix.Length).Trim(), out float value) && value >= 0)
                    return value;
            }
            return defaultValue;
        }

        public static float GetCaptureEverySeconds(float defaultValue = 2f)
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(CaptureEverySecondsPrefix, StringComparison.Ordinal))
                    continue;
                if (float.TryParse(arg.Substring(CaptureEverySecondsPrefix.Length).Trim(), out float value) && value > 0)
                    return value;
            }
            return defaultValue;
        }

        public static float GetSnapshotEverySeconds(float defaultValue = 2f)
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(SnapshotEverySecondsPrefix, StringComparison.Ordinal))
                    continue;
                if (float.TryParse(arg.Substring(SnapshotEverySecondsPrefix.Length).Trim(), out float value) && value > 0)
                    return value;
            }
            return defaultValue;
        }

        public static string GetReportPath()
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(ReportPathPrefix, StringComparison.Ordinal))
                    continue;
                var value = arg.Substring(ReportPathPrefix.Length).Trim();
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
            return null;
        }

        public static bool NoScreenshots() => HasFlag(FlagNoScreenshots);

        public static int GetLogLevel(int defaultValue = 1)
        {
            foreach (string arg in Args)
            {
                if (!arg.StartsWith(LogLevelPrefix, StringComparison.Ordinal))
                    continue;
                if (int.TryParse(arg.Substring(LogLevelPrefix.Length).Trim(), out int value) && value >= 0 && value <= 3)
                    return value;
            }
            return defaultValue;
        }

        public static string GetForceAbilityRaw() => GetPrefixedValue(ForceAbilityPrefix);

        public static string GetForceAbilityTierRaw() => GetPrefixedValue(ForceAbilityTierPrefix);

        public static string GetAbilityPlanRaw() => GetPrefixedValue(AbilityPlanPrefix);

        public static string GetOpenAbilityChoiceAtRaw() => GetPrefixedValue(OpenAbilityChoiceAtPrefix);

        public static string GetRerollBeforePickRaw() => GetPrefixedValue(RerollBeforePickPrefix);

        public static string GetCaptureOnAbilityRaw() => GetPrefixedValue(CaptureOnAbilityPrefix);

        public static string GetSkinRaw() => GetPrefixedValue(SkinPrefix);

        public static bool SpawnAllEnemies() => HasFlag(FlagSpawnAllEnemies);

        public static string GetSpawnEnemyRaw() => GetPrefixedValue(SpawnEnemyPrefix);

        public static string GetSpawnEnemyCountRaw() => GetPrefixedValue(SpawnEnemyCountPrefix);

        /// <summary>
        /// Parse a species name into an EnemyType, tolerant of snake_case, kebab-case, spaced, or
        /// enum-style ("RedPanda") input. Checks configured enemy types first (CapySwarm.Config.
        /// EnemyTypes.Configs), then falls back to the full enum in case a species has no explicit
        /// formation config entry.
        /// </summary>
        public static bool TryParseEnemyType(string raw, out EnemyType enemyType)
        {
            enemyType = default;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string normalized = NormalizeEnemyTypeName(raw);
            foreach (var configuredType in EnemyTypes.Configs.Keys)
            {
                if (NormalizeEnemyTypeName(configuredType.ToString()) == normalized)
                {
                    enemyType = configuredType;
                    return true;
                }
            }

            foreach (EnemyType enumType in Enum.GetValues(typeof(EnemyType)))
            {
                if (NormalizeEnemyTypeName(enumType.ToString()) == normalized)
                {
                    enemyType = enumType;
                    return true;
                }
            }

            return false;
        }

        public static bool TryParseEnemySpawnCount(string raw, out int count, out string error)
        {
            count = 1;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(raw))
                return true;

            if (!int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                error = $"Enemy spawn count '{raw}' must be an integer.";
                return false;
            }

            count = Math.Max(1, parsed);
            return true;
        }

        public static bool TryParseNonNegativeFloat(string raw, string fieldName, out float value, out string error)
        {
            value = 0f;
            error = string.Empty;

            if (!float.TryParse(raw?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) || parsed < 0f)
            {
                error = $"{fieldName} must be a non-negative number.";
                return false;
            }

            value = parsed;
            return true;
        }

        public static bool TryParseNonNegativeInt(string raw, string fieldName, out int value, out string error)
        {
            value = 0;
            error = string.Empty;

            if (!int.TryParse(raw?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) || parsed < 0)
            {
                error = $"{fieldName} must be a non-negative integer.";
                return false;
            }

            value = parsed;
            return true;
        }

        public static bool TryParseAbilityId(string raw, out AbilityId abilityId)
        {
            abilityId = default;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string value = raw.Trim();
            foreach (var kv in AbilityCatalog.Definitions)
            {
                if (string.Equals(kv.Key.ToString(), value, StringComparison.OrdinalIgnoreCase))
                {
                    abilityId = kv.Key;
                    return true;
                }

                if (!string.IsNullOrWhiteSpace(kv.Value?.Name)
                    && string.Equals(kv.Value.Name.Replace(" ", ""), value, StringComparison.OrdinalIgnoreCase))
                {
                    abilityId = kv.Key;
                    return true;
                }
            }

            return false;
        }

        public static bool TryParseAbilityTier(AbilityId abilityId, string raw, out int tier, out string error)
        {
            tier = 1;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(raw))
                return true;

            if (!int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                error = $"Invalid tier '{raw}'.";
                return false;
            }

            if (!AbilityCatalog.Definitions.TryGetValue(abilityId, out var definition))
            {
                error = $"Unknown ability '{abilityId}'.";
                return false;
            }

            int maxTier = Math.Max(1, definition.MaxTier);
            if (parsed < 1 || parsed > maxTier)
            {
                error = $"Tier '{parsed}' is outside 1..{maxTier} for {abilityId}.";
                return false;
            }

            tier = parsed;
            return true;
        }

        public static bool TryGetAbilityPlan(out List<DemoAbilityPlanStep> plan, out string error)
        {
            return TryParseAbilityPlan(GetAbilityPlanRaw(), out plan, out error);
        }

        public static bool TryParseAbilityPlan(string raw, out List<DemoAbilityPlanStep> plan, out string error)
        {
            plan = new List<DemoAbilityPlanStep>();
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(raw))
                return true;

            var entries = raw.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawEntry in entries)
            {
                string entry = rawEntry.Trim();
                if (entry.Length == 0)
                    continue;

                int colonIndex = entry.IndexOf(':');
                int atIndex = entry.LastIndexOf('@');
                if (colonIndex <= 0 || atIndex <= colonIndex + 1 || atIndex >= entry.Length - 1)
                {
                    error = $"Ability plan entry '{entry}' must use AbilityId:tier@seconds.";
                    plan.Clear();
                    return false;
                }

                string abilityRaw = entry.Substring(0, colonIndex).Trim();
                string tierRaw = entry.Substring(colonIndex + 1, atIndex - colonIndex - 1).Trim();
                string secondsRaw = entry.Substring(atIndex + 1).Trim();

                if (!TryParseAbilityId(abilityRaw, out var abilityId))
                {
                    error = $"Unknown ability '{abilityRaw}' in ability plan.";
                    plan.Clear();
                    return false;
                }

                if (!TryParseAbilityTier(abilityId, tierRaw, out int tier, out error))
                {
                    error = $"{error} Entry: '{entry}'.";
                    plan.Clear();
                    return false;
                }

                if (!TryParseNonNegativeFloat(secondsRaw, "Ability plan seconds", out float atSeconds, out error))
                {
                    error = $"{error} Entry: '{entry}'.";
                    plan.Clear();
                    return false;
                }

                plan.Add(new DemoAbilityPlanStep(abilityId, tier, atSeconds));
            }

            plan.Sort((a, b) => a.AtSeconds.CompareTo(b.AtSeconds));
            return true;
        }

        private static string GetPrefixedValue(string prefix)
        {
            foreach (string arg in Args)
            {
                if (arg.StartsWith(prefix, StringComparison.Ordinal))
                    return arg.Substring(prefix.Length).Trim();
            }

            return null;
        }

        private static bool HasFlag(string flag)
        {
            foreach (string arg in Args)
            {
                if (string.Equals(arg, flag, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        private static string NormalizeEnemyTypeName(string raw)
        {
            var builder = new StringBuilder(raw.Length);
            foreach (char c in raw.Trim())
            {
                if (c == '_' || c == '-' || char.IsWhiteSpace(c))
                    continue;

                builder.Append(char.ToLowerInvariant(c));
            }

            return builder.ToString();
        }
    }
}
