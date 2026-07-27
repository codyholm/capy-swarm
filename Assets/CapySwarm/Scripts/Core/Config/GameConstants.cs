using System;
using System.Collections.Generic;
using CapySwarm.Types;

public static class GameConstants
{
    // ==================== ROUND SETTINGS ====================
    public const float RoundDurationSeconds = 120f; // 120 seconds per arcade round

    // ==================== PLAYER HERD ====================
    public const int PlayerStartingSize = 1;          // Starting segments
    public const float PlayerSpeed = 220f;            // Units per second
    public const float PlayerSegmentSpacing = 20f;    // Distance between segments
    public const int PlayerPathHistoryMax = 500;      // Max positions to store

    // ==================== VISUAL SCALE (3-Layer Architecture) ====================
    //
    // Layer 1 — GameplaySize: per-animal-type visual tuning (static, per EnemyType).
    //           Player uses UniversalCharacterScale; enemies use GameplaySize dictionary.
    // Layer 2 — CategoryScale: per-role scaling (player/bot × leader/follower).
    //           Runtime values on HerdController; defaults here.
    // Layer 3 — SizeMultiplier: per-instance dynamic scaling (HerdController.SizeMultiplier).
    //
    // Final scale = GameplaySize × CategoryScale × SizeMultiplier

    // Global tuning knob — player's base visual scale factor.
    public const float UniversalCharacterScale = 1.5f;

    // Player's intended visual width in pixels (64px sprite * UniversalCharacterScale).
    public const float PlayerBaseline = 96f;

    // --- Layer 2: Category Scale (Defaults) ---
    // Baseline defaults for per-role scaling (player/bot × leader/follower).
    // Runtime values live on HerdController (LeaderCategoryScale, FollowerCategoryScale).
    // Gameplay features, abilities, and difficulty modify the runtime values, not these defaults.
    public const float DefaultPlayerLeaderScale = 1.0f;
    public const float DefaultPlayerFollowerScale = 1.0f;

    public const float DefaultBotLeaderScale = 1.0f;
    public const float DefaultBotFollowerScale = 1.0f;

    // --- Gameplay Size (Direct Scale Factors) ---
    // Direct visual scale factors tuned per character for gameplay feel.
    // Compensates for sprite dimension variance (narrow Tiger vs wide Beaver)
    public static readonly Dictionary<EnemyType, float> GameplaySize = new()
    {
        { EnemyType.Lion, 0.66f },
        { EnemyType.Bear, 0.58f },
        { EnemyType.Tiger, 0.67f },
        { EnemyType.Zebra, 0.57f },
        { EnemyType.Beaver, 0.42f },
        { EnemyType.Koala, 0.37f },
        { EnemyType.Hedgehog, 0.50f },
        { EnemyType.RedPanda, 0.57f },
        { EnemyType.Otter, 0.62f },
    };

    // Returns 1.0f (player size) if type is null or not in dictionary.
    public static float GetGameplaySize(EnemyType? type)
        => type.HasValue && GameplaySize.TryGetValue(type.Value, out var size) ? size : 1.0f;

    // --- Layer 2 Default Lookup ---
    // Returns the default category scale for a given role.
    public static float GetDefaultCategoryScale(bool isPlayer, bool isLeader)
    {
        return isLeader
            ? (isPlayer ? DefaultPlayerLeaderScale : DefaultBotLeaderScale)
            : (isPlayer ? DefaultPlayerFollowerScale : DefaultBotFollowerScale);
    }

    // --- Visual Scale Helper (Layer 1 × Layer 2) ---
    // Returns visual scale with caller-provided category scale.
    public static float GetCharacterVisualScale(
        bool isPlayer,
        EnemyType? enemyType,
        float categoryScale)
    {
        float gameplaySize = isPlayer ? UniversalCharacterScale : GetGameplaySize(enemyType);
        return gameplaySize * categoryScale;
    }

    // Convenience overload using default category scale (for tests/simple callers).
    public static float GetCharacterVisualScale(
        bool isPlayer,
        bool isLeader,
        EnemyType? enemyType)
    {
        return GetCharacterVisualScale(isPlayer, enemyType, GetDefaultCategoryScale(isPlayer, isLeader));
    }

    // --- Collision Scale Helper (Layer 1 × Layer 2) ---
    // Returns collision scale with caller-provided category scale.
    public static float GetCollisionScale(
        bool isPlayer,
        EnemyType? enemyType,
        float categoryScale)
    {
        float gameplaySize = isPlayer ? 1.0f : GetGameplaySize(enemyType);
        return gameplaySize * categoryScale;
    }

    // Convenience overload using default category scale (for tests/simple callers).
    public static float GetCollisionScale(
        bool isPlayer,
        bool isLeader,
        EnemyType? enemyType)
    {
        return GetCollisionScale(isPlayer, enemyType, GetDefaultCategoryScale(isPlayer, isLeader));
    }


    // Pickup icon scale (world pickups)
    public const float PickupIconScale = 1.05f;        // ~5% larger for visibility

    // ==================== COLLISION RADII ====================

    public const float SegmentRadius = 12f;           // Player/bot segment collision radius

    // ==================== DERIVED SIZE CONSTANTS ====================
    // Derived from collision/pickup radii so size tuning stays centralized.
    // Used as the leader's base radius for pickup/battle detection calculations.
    public const float LeaderDetectionRadius = 16f;

    // Extra clearance when spawning a shield pickup near the leader.
    public const float ShieldSpawnClearance = ShieldPickupCollisionRadius + 6f;  // 18f

    public const float FoodRadius = 8f;               // Food collision radius
    public const float CoinRadius = 10f;              // Coin collision radius

    // ==================== PICKUP DETECTION RADII ====================
    // These are added to the leader's base radius (16f) for pickup detection

    /// <summary>Additional radius for food pickup detection.</summary>
    public const float FoodCollisionRadius = 8f;

    /// <summary>Additional radius for coin pickup detection.</summary>
    public const float CoinCollisionRadius = 10f;

    /// <summary>Additional radius for energy pickup detection.</summary>
    public const float EnergyCollisionRadius = 10f;

    /// <summary>Additional radius for shield pickup detection.</summary>
    public const float ShieldPickupCollisionRadius = 12f;

    /// <summary>Cooldown between bot battle resolutions (seconds).</summary>
    /// Also serves as the "get away" grace period after battle damage.
    public const float BotBattleCooldown = 1.0f;

    /// <summary>Knockback distance applied to the player on bot battle contact.</summary>
    public const float BotBattleKnockback = 50f;

    // ==================== COMBAT JUICE ====================

    /// <summary>Peak scale multiplier for the player's PulseLeader "hop" specifically on a full herd
    /// defeat (bigger than the routine per-exchange win pulse). Placeholder tuning value.</summary>
    public const float DefeatCelebrationPulseScale = 1.45f;

    // ==================== HERD PHYSICS ====================
    // (An orphaned `FormationRowSpacingIndex` constant used to live here but was wired to nothing —
    // real row spacing is HerdState.GetRowSpacingPx via FormationProfile, already tested. Removed
    // alongside the dead self-validating block in ScalingArchitectureTests.)

    // Lateral spacing multiplier (fraction of rendered footprint between column centers).
    // The rendered footprint is derived from measured SpriteFrames footprint; fallback is
    // PlayerBaseline * _collisionScale.
    // 0.40 = 40% of rendered width, calibrated from the player capybara formation.
    public const float LateralSpacingMultiplier = 0.40f;

    // Interim widening applied to BOTH formation-spacing axes (row and lateral) in HerdState so the
    // herd keeps a readable visual gap after the frame-canvas contract trimmed dead padding and
    // shrank measured footprints (capybara rendered 96 -> ~69 px). Restores the gap the padded
    // canvases used to provide implicitly; value ~= the capybara's old/new rendered-width ratio
    // (96/69), rounded down because some overlap is desirable under Y-depth sorting. Interim: removed
    // by the per-segment separation/collision herd-structure rework. Deliberately NOT applied to the
    // separation-nudge radii, which stay honest. Do not fold this into art or formation profiles.
    public const float InterimFormationSpacingFactor = 1.35f;

    // ==================== HERD SEPARATION ====================
    // Sprite-proportional separation with clamped nudge.
    //
    // Radius derivation (computed at runtime in HerdController.ComputeSeparationNudge):
    //   renderedHalfFootprint = (RenderedFootprintPx / 2)
    //   followerRadius = renderedHalfFootprint * FollowerSeparationMultiplier
    //   heroRadius = renderedHalfFootprint * HeroSeparationMultiplier
    //   (fallback when footprint is unknown: RenderedFootprintPx = PlayerBaseline * _collisionScale)
    //
    // The max nudge cap prevents compound neighbor nudges (hero + 2-8 grid neighbors)
    // from exceeding safe displacement per frame. Without the cap, nudges can reach
    // 500+ px/frame during sharp turns with multiple overlapping neighbors.

    /// <summary>Follower separation radius as fraction of rendered half-width.</summary>
    public const float FollowerSeparationMultiplier = 0.85f;

    /// <summary>Hero separation radius as fraction of rendered half-width. Larger than follower.</summary>
    public const float HeroSeparationMultiplier = 1.1f;

    /// <summary>Nudge strength per physics frame. Higher = faster correction.</summary>
    public const float SeparationNudgeStrength = 2.0f;

    /// <summary>Max nudge displacement per frame (pixels). Prevents compound neighbor blowout.</summary>
    public const float SeparationMaxNudge = 4f;

    // ==================== OBSTACLE SYSTEM ====================
    public const int ObstacleCollisionPenalty = 3;    // Segments lost on obstacle hit
    public const float ObstacleCollisionBounce = 60f; // Bounce distance after collision
    public const float ObstacleHitCooldown = 1.0f;    // Grace period between damage (seconds)
    public const float DamageFlickerDuration = 1.0f;   // Visual feedback duration (seconds)

    // ==================== BOT AI ====================
    public const int BotCount = 4;                    // Number of bot herds per round
    public const int ArcadeBotCount = BotCount;       // Default bots for Arcade mode (per-arena overrides available)
    public const int EndlessInitialBotCount = 3;      // Starting bots for Endless mode
    public const int BotStartingSizeMin = 3;
    public const int BotStartingSizeMax = 7;
    public const float BotSpeed = 180f;               // Units per second (slower than player)
    public const float BaseEnemySpeedMultiplier = 0.95f;
    public const float BotRespawnDelaySeconds = 3f;
    public const float EnemyActivationProtectionSeconds = 0.5f;

    // ==================== ARCADE SCALING ====================
    public const int ArcadeBaseBotCount = 3;
    public const int ArcadeBotIncrement = 1;
    public const float ArcadeSpeedIncrementPercent = 0.05f;

    // Bot AI Detection Ranges
    public const float BotFleePlayerRange = 250f;
    public const float BotFleeDistance = BotFleePlayerRange; // Alias for BotAIHelper
    public const float BotHuntBotRange = 300f;
    public const float BotFleeBotRange = 250f;
    public const float BotFoodSeekRange = 300f;

    // Bot AI Size Ratios
    public const float BotHuntSizeRatio = 1.3f;       // Hunt if target is 1.3x smaller
    public const float BotFleeSizeRatio = 1.5f;       // Flee if target is 1.5x larger

    // Bot AI Wander (in seconds)
    public const float BotWanderTimeMin = 3f;
    public const float BotWanderTimeMax = 7f;

    // ==================== FOOD SYSTEM ====================
    public const float FoodSpawnRatePerSecond = 4f;   // Food spawns per second

    // ==================== SPAWN / AMBIENT DISTRIBUTION TUNING ====================
    /// <summary>Minimum pickup age before distant ambient supply may be replaced.</summary>
    public const float AmbientReplacementMinimumAgeSeconds = 15f;
    public const float AmbientReplacementProtectedRangePx = 1400f;

    /// <summary>Design-viewport half-size multiplier for the pickup spawn and respawn halo.</summary>
    public const float PickupSpawnSpreadFactor = 0.9f;

    /// <summary>Design-viewport half-size multiplier for bot spawn and respawn placement.</summary>
    public const float BotSpawnSpreadFactor = 0.9f;

    public const int InitialFoodCount = 20;           // Food spawned at round start

    // ==================== FOOD COLLECTION / GROWTH ====================
    public const int FoodGrowthAmount = 1;            // Segments added per food collected
    public const int FoodPerSegment = 1;              // Food required to grow 1 segment

    // ==================== COIN SYSTEM ====================
    public const int CoinSpawnBase = 1;               // Base coins per bot defeated
    public const float CoinSpawnRatio = 0.5f;         // Multiply bot size by this ratio
    public const int AmbientCoinMaxCount = 100;
    public const float AmbientCoinSpawnIntervalSeconds = 4f;
    public const int AmbientCoinRequestCount = 2;

    public const float RewardCoinExpiryMinimumAgeSeconds = 60f;
    public const float RewardCoinExpiryProtectedRangePx = 1400f;
    public const int RewardCoinHardCap = 200;

    // ==================== ENERGY SYSTEM ====================
    public const int EnergyMaxCount = 8;              // Max energy pickups on ground at once

    // ==================== BATTLE MECHANICS ====================
    public const float BattleVictoryGrowthRatio = 0.75f; // Absorb 75% of defeated bot's size
    public const float BattleDefeatLossRatio = 0.5f;     // Lose 50% of size when defeated
    public const int HerdMinimumSize = 1;                // Cannot go below 1 segment

    // ==================== SCORING ====================
    public const int ScoreHerdSizeMultiplier = 10;    // Points per max size reached
    public const int ScoreBotDefeatedMultiplier = 20; // Points per bot defeated

    // ==================== BATTLE ABILITIES (ENDLESS) ====================
    // Battle mode is represented as GameMode.Endless internally.
    // Abilities are triggered when the Battle score crosses a threshold.
    // We use an explicit early-game curve for faster "juice" up front, then a steady step.
    // Index is "abilities already chosen" (0 => first ability).
    public static readonly int[] BattleAbilityScoreThresholdCurve =
    {
        // Targets (approx): first ability ~12.5s (deterministic mall endless seed=42), then a steady early cadence.
        // Score = (maxHerdSize*10) + (botsDefeated*20).
        // NOTE: tuned against deterministic Endless run (mall seed=42) so first pick lands earlier.
        60,   // 1st ability
        110,  // 2nd
        170,  // 3rd
        240,  // 4th
        320,  // 5th
        410,  // 6th
        510,  // 7th
        620,  // 8th
        740,  // 9th
        870,  // 10th
    };

    // After the curve, thresholds continue increasing at a steady rate.
    public const int BattleAbilityScoreThresholdStepAfterCurve = 200;

    public const int BattleAbilityChoicesCount = 3;
    public const float BattleAbilityAutoPickSeconds = 20f;

    public static int GetBattleAbilityScoreThreshold(int abilitiesChosen)
    {
        if (abilitiesChosen < 0) abilitiesChosen = 0;

        if (abilitiesChosen < BattleAbilityScoreThresholdCurve.Length)
            return BattleAbilityScoreThresholdCurve[abilitiesChosen];

        int last = BattleAbilityScoreThresholdCurve[^1];
        int extraPicks = abilitiesChosen - (BattleAbilityScoreThresholdCurve.Length - 1);
        return last + (extraPicks * BattleAbilityScoreThresholdStepAfterCurve);
    }

    // ==================== UI CONSTANTS ====================
    public const float HudHeight = 80f;               // Height of top HUD banner
    public const float HudBackgroundOpacity = 0.5f;   // Background transparency

    // ==================== ARENA SCALING ====================
    // Target: arenas feel much bigger (~5× current area). Since area scales with multiplier^2,
    // bumping 4 → 9 yields ~5.06× area (9^2 / 4^2).
    public const int ArenaScaleMultiplier = 9;        // World size = screen size * this

    // ==================== ANIMATION TIMINGS (seconds) ====================
    public const float ScreenShakeDuration = 0.05f;
    public const float CollectionEffectDuration = 0.3f;
    public const float BattleEffectDuration = 0.4f;
    public const float LeaderBounceCycle = 0.4f;
    public const float FollowerPulseCycle = 0.6f;

    // ==================== SWARM FORMATION ====================
    public const float FollowerSpreadRadius = 40f;
    public const float FollowerOffsetVariation = 0.3f;

    // ==================== ENDLESS MODE SETTINGS ====================
    public const int EndlessMaxLives = 3;
    public const float EndlessPressureRampInterval = 30f;     // Pressure increase every 30s
    public const float EndlessEnergySpawnRateRampInterval = 30f; // Energy spawn rate increase every 30s
    public const int EndlessMaxBotCount = 20;
    public const float EndlessEnergySpawnIntervalBase = 8f;   // Initial spawn interval
    public const float EndlessEnergySpawnIntervalMin = 3f;    // Minimum spawn interval
    public const float EndlessEnergySpawnIntervalReductionPerLevel = 0.5f;
    public const int EndlessEnergyLifeRestore = 1;
    public const float EnergyRadius = 8f;

    // Endless Mode Scaling
    public const int EndlessBotSpawnInterval = 60;            // Seconds between bot spawns
    public const int EndlessSpeedIncreaseInterval = 60;       // Seconds between speed increases
    public const float EndlessSpeedIncreaseOffset = 30f;      // Stagger from bot spawn
    public const float EndlessSpeedIncreasePercent = 0.05f;   // 5% per level
    public const float EndlessMaxSpeedMultiplier = 1.5f;      // Cap at 150% speed

    // ==================== SHIELD PICKUP SETTINGS ====================
    public const float ShieldDuration = 10f;          // 10 seconds of immunity
    public const int ShieldMaxCount = 3;
    public const float ShieldSpawnInterval = 20f;     // Try to spawn every 20s
    public const float ShieldCollisionRadius = 30f;

    // ==================== HELPER METHODS ====================

    /// <summary>
    /// Calculate coin spawn amount for a defeated bot
    /// </summary>
    public static int CalculateCoinsSpawned(int botSize)
    {
        return (int)(botSize * CoinSpawnRatio) + CoinSpawnBase;
    }

    /// <summary>
    /// Calculate growth amount when defeating a bot
    /// </summary>
    public static int CalculateBattleGrowth(int botSize)
    {
        return (int)(botSize * BattleVictoryGrowthRatio);
    }

    /// <summary>
    /// Calculate loss amount when defeated
    /// </summary>
    public static int CalculateBattleLoss(int playerSize)
    {
        return (int)(playerSize * BattleDefeatLossRatio);
    }

    /// <summary>
    /// Calculate final score for a round
    /// </summary>
    public static int CalculateScore(int maxHerdSize, int botsDefeated)
    {
        return (maxHerdSize * ScoreHerdSizeMultiplier) + (botsDefeated * ScoreBotDefeatedMultiplier);
    }

    public static float GetEndlessEnergySpawnInterval(int energySpawnRateLevel)
    {
        int level = Math.Max(0, energySpawnRateLevel);
        float interval = EndlessEnergySpawnIntervalBase - (level * EndlessEnergySpawnIntervalReductionPerLevel);
        return MathF.Max(interval, EndlessEnergySpawnIntervalMin);
    }

    public static int CalculatePlayerBattleDamageByHerdSize(int playerHerdSize)
    {
        if (playerHerdSize > 50)
            return (int)MathF.Ceiling(playerHerdSize * 0.5f);
        if (playerHerdSize > 20)
            return (int)MathF.Ceiling(playerHerdSize * 0.25f);
        if (playerHerdSize <= 10)
            return 5;
        return 10;
    }
}
