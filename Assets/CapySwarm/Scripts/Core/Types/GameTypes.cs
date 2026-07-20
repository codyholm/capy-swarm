using UnityEngine;
using System;
using System.Collections.Generic;

namespace CapySwarm.Types
{
    // ==================== ENUMS ====================

    public enum GameMode
    {
        Arcade,
        Endless
    }

    // Battle abilities. Battle mode is represented as GameMode.Endless internally.
    public enum AbilityId
    {
        SnackToss,
        MudPuddle,
        ThunderLash,
        PicnicPatch,
        BubbleGuard,
        HerdRoar,
    }

    public enum ArenaId
    {
        Mall,
        Ohio,
        PoolParty,
        Backrooms,
        NightMarket,
        VolcanoValley,
        SpriteShowcase  // Dev/test arena with all 9 enemy types
    }

    public enum EnemyType
    {
        Hedgehog,
        Koala,
        Beaver,
        Otter,
        Bear,
        RedPanda,
        Lion,
        Tiger,
        Zebra
    }

    public enum ArenaDifficulty
    {
        Easy,
        Normal,
        Hard
    }

    public enum ArenaRecommendedMode
    {
        Arcade,
        Endless,
        Both
    }

    public enum ObstacleType
    {
        Plant,
        Bench,
        Fountain,
        Car,
        Pothole,
        Cone,
        Barrier,
        Dumpster,
        Gate,
        Stall,
        Cart,
        CookingStation,
        Crate,
        Barrel,
        // TikiBar/Lounger(+Alt)/Umbrella/FlamingoFloat+DuckFloat/BeachBall*/PoolLadder/DivingBoard/
        // Cooler obstacle props.
        TikiBar,
        Lounger,
        Umbrella,
        Float,
        BeachBall,
        Ladder,
        DivingBoard,
        Cooler,
        Volcano,
        LavaPool,
        LavaRiver,
        Rock,
        DeadTree,
        Desk,
        OfficeChair,
        FilingCabinet,
        Monitor,
        PaperStack,
        DeskLamp,
        BoxPile,
        Table,
        VendingMachine,
        WaterCooler
    }

    /// <summary>
    /// (Pickup_Food/Pickup_Coin/Pickup_Shield/Pickup_Energy), each a differently-configured
    /// instance of the same pickup composition (shadow + glow ring + icon sprite).
    /// </summary>
    public enum PickupType
    {
        Food,
        Coin,
        Shield,
        Energy
    }

    public enum PickupSource
    {
        Ambient,
        BattleReward
    }

    public enum PickupStreamId
    {
        Food,
        AmbientCoin,
        Shield,
        Energy
    }

    // ==================== ARENA CONFIGURATION ====================

    public class ArenaTuning
    {
        private float? _endlessBotSpawnIntervalOverride;

        public float FoodSpawnRateMultiplier { get; set; } = 1f;
        public float BotSpeedMultiplier { get; set; } = 1f;
        public int? ArcadeBotCountOverride { get; set; }
        public int? EndlessMaxBotCountOverride { get; set; }

        /// <summary>Optional endless bot-spawn cadence in seconds; null uses the global interval.
        /// Authored values must be finite and positive.</summary>
        public float? EndlessBotSpawnIntervalOverride
        {
            get => _endlessBotSpawnIntervalOverride;
            set
            {
                if (value.HasValue && (!(value.Value > 0f) || float.IsInfinity(value.Value)))
                    throw new System.ArgumentOutOfRangeException(nameof(value), "Endless bot spawn interval override must be finite and positive.");

                _endlessBotSpawnIntervalOverride = value;
            }
        }
    }

    public enum FormationTemplateId
    {
        // Matches current behavior: 3 columns, hero reserves (row 0, col 1),
        // and the first two followers flank left/right of the hero.
        Legacy3Flank,

        // 3 columns, but no followers in row 0; everyone starts behind the leader.
        Trailing3,

        // 1 column, trailing.
        SingleFile,

        // 5 columns, trailing.
        Wide5Trailing,

        // Triangular fill order, trailing (still uses trail-local offsets).
        WedgeTrailing,
    }

    /// <summary>
    /// Parameterized formation profile expressed in rendered-footprint-relative units.
    /// Multipliers scale with runtime size changes (e.g., gameplay effects) because the rendered
    /// footprint already includes GameplaySize x CategoryScale x SizeMultiplier.
    /// </summary>
    public class FormationProfile
    {
        public FormationTemplateId TemplateId { get; init; } = FormationTemplateId.Legacy3Flank;

        /// <summary>
        /// Optional explicit column override. Prefer leaving this null and letting the
        /// template choose its natural column count.
        /// </summary>
        public int? ColumnsOverride { get; init; }

        /// <summary>
        /// Trailing distance per row = followerRenderedWidthPx * RowSpacingMult.
        /// </summary>
        public float RowSpacingMult { get; init; } = 0.34f;

        /// <summary>
        /// Lateral distance per column = followerRenderedWidthPx * (baseLateralMult * LateralSpacingMult).
        /// Base lateral multiplier lives in GameConstants.LateralSpacingMultiplier.
        /// </summary>
        public float LateralSpacingMult { get; init; } = 1.0f;

        public static FormationProfile DefaultPlayer { get; } = new()
        {
            TemplateId = FormationTemplateId.Legacy3Flank,
            RowSpacingMult = 0.34f,
            LateralSpacingMult = 1.0f,
        };

        public static FormationProfile DefaultEnemy { get; } = new()
        {
            TemplateId = FormationTemplateId.Legacy3Flank,
            RowSpacingMult = 0.34f,
            LateralSpacingMult = 1.0f,
        };
    }

    /// <summary>
    /// Per-enemy-type configuration. Enables adding new enemies without touching game logic.
    /// </summary>
    public class EnemyTypeConfig
    {
        public EnemyType Type { get; init; }
        public bool SideFacesRight { get; init; } = false;

        public FormationProfile Formation { get; init; } = null;
    }

    public class ObstacleConfig
    {
        public string Id { get; set; }
        public ObstacleType Type { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Radius { get; set; }

        public Vector2 Position => new Vector2(X, Y);
    }

    public class ArenaConfig
    {
        public ArenaId Id { get; set; }
        public EnemyType[] EnemyTypes { get; set; } = Array.Empty<EnemyType>();
        public string DisplayName { get; set; }
        public string[] PovTemplates { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }
        public Color BackgroundColor { get; set; }
        public List<ObstacleConfig> ObstacleConfigs { get; set; } = new();
        public float FoodSpawnRatePerSecond { get; set; }
        public int MaxFoodCount { get; set; }
        public ArenaDifficulty Difficulty { get; set; } = ArenaDifficulty.Normal;
        public ArenaRecommendedMode RecommendedMode { get; set; } = ArenaRecommendedMode.Both;
        public ArenaTuning Tuning { get; set; }
        public int? UnlockThreshold { get; set; }
        public ArenaId? PrerequisiteArenaId { get; set; }

        public Vector2 Size => new Vector2(Width, Height);
    }

    // ==================== ROUND STATE ====================

    public class RoundState
    {
        // Arena
        public ArenaId ArenaId { get; set; }
        public ArenaConfig ArenaConfig { get; set; }

        // Timing (in seconds)
        public float ElapsedTime { get; set; }
        public float RoundDuration { get; set; }

        // Game state
        public bool IsGameOver { get; set; }
        public int? FinalScore { get; set; }
        public int MaxHerdSize { get; set; }
        public int BotsDefeated { get; set; }
        public int CoinPickupsCollected { get; set; }
        public int CoinsCollected { get; set; }

        // Mode
        public GameMode Mode { get; set; }
        public int LivesRemaining { get; set; }

        // Endless pressure drives AI aggression.
        public int PressureLevel { get; set; }
        public float LastPressureRampTime { get; set; }

        // Endless energy spawn rate drives pickup relief cadence.
        public int EnergySpawnRateLevel { get; set; }
        public float LastEnergySpawnRateRampTime { get; set; }
        public float LastEnergySpawnTime { get; set; }

        // Endless scaling dials
        public float LastBotSpawnTime { get; set; }
        public float LastSpeedIncreaseTime { get; set; }
        public float CurrentSpeedMultiplier { get; set; } = 1.0f;

        // Shield
        public bool HasActiveShield { get; set; }
        public float ShieldExpiresAt { get; set; }

        // Obstacle cooldown
        public float LastObstacleHitTime { get; set; }

        // Bot battle cooldown (prevents repeated battle resolution while overlapping)
        public float LastBotBattleTime { get; set; }

        // Battle abilities (Endless mode)
        public int NextAbilityScoreThreshold { get; set; }
        public int AbilitiesChosen { get; set; }
        public Dictionary<AbilityId, int> AbilityTiers { get; set; } = new();
    }

    public class RoundResultSummary
    {
        public ArenaId ArenaId { get; set; }
        public GameMode Mode { get; set; }
        public int FinalScore { get; set; }

        // Top-3 messaging is per-arena, per-mode.
        public bool IsNewArenaBest { get; set; }
        public bool IsTop3 { get; set; }

        // Global best across all runs/modes (legacy best score display).
        public bool IsNewGlobalBest { get; set; }

        // Post-run unlock diffs (derived from Arcade progression).
        public List<ArenaId> NewlyUnlockedArcadeArenas { get; set; } = new();
        public List<ArenaId> NewlyUnlockedEndlessArenas { get; set; } = new();

        // Updated top scores for this arena/mode (sorted desc, max 3).
        public List<int> UpdatedTopScores { get; set; } = new();
    }


    // ==================== PERSISTENT STATE ====================

    public class CapySkin
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int Price { get; set; }
        public bool Unlocked { get; set; }
        public Color Color { get; set; }
        public string Emoji { get; set; }
        public string SpriteFramesPath { get; set; }

        public bool SideFacesRight { get; set; } = true;
    }

    public class GamePersistentState
    {
        public int Coins { get; set; }
        public int BestScore { get; set; }
        public string SelectedSkinId { get; set; } = "default";
        public List<CapySkin> Skins { get; set; } = new();
        public List<ArenaId> UnlockedArenaIds { get; set; } = new() { ArenaId.Mall };
        public Dictionary<ArenaId, int> ArenaHighScores { get; set; } = new();

        // Top 3 scores per arena per mode (sorted desc).
        // ArcadeBestScores is the source of truth for progression/unlocks.
        public Dictionary<ArenaId, List<int>> ArcadeBestScores { get; set; } = new();
        public Dictionary<ArenaId, List<int>> EndlessBestScores { get; set; } = new();

        // Settings
        public bool MusicEnabled { get; set; } = true;
        public bool SoundEnabled { get; set; } = true;
        public bool HapticsEnabled { get; set; } = true;
        public float JoystickSize { get; set; } = 1.0f;
        public int JoystickMode { get; set; } = 1; // 0=Fixed, 1=Dynamic, 2=Following

        // Accessibility
        public bool HighContrastMode { get; set; } = false;
        public bool ReducedMotionMode { get; set; } = false;

        // Onboarding
        public bool HasSeenInGameOnboarding { get; set; } = false;
    }
}
