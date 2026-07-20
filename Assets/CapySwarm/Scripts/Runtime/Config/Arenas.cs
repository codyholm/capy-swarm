using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Game;
using CapySwarm.Types;

/// <summary>
/// Arena configurations for Capy Swarm
/// Base configuration owns arena content and tuning; arena prefabs supply bounds and obstacles.
/// </summary>
namespace CapySwarm.Config
{
    public static class Arenas
    {
        /// <summary>
        /// All arena base configurations; prefab loading supplies each arena's geometry.
        /// </summary>
        public static readonly Dictionary<ArenaId, ArenaConfigBase> BaseArenas = new()
        {
            [ArenaId.Mall] = new ArenaConfigBase
            {
                Id = ArenaId.Mall,
                EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala },
                DisplayName = "Mall Mayhem",
                Difficulty = ArenaDifficulty.Easy,
                RecommendedMode = ArenaRecommendedMode.Both,
                BackgroundColor = ColorHex.Parse("E8E8E8"),
                FoodSpawnRatePerSecond = 4f,
                MaxFoodCount = 60,
                PovTemplates = new[]
                {
                    "POV: you're a capybara at the mall",
                    "POV: your capy squad just spawned in the food court",
                    "POV: you're late to capy shopping",
                    "POV: the mall security cant stop the capy herd",
                    "POV: when the capybaras take over the shopping center"
                },
                Tuning = new ArenaTuning { },
                PrerequisiteArenaId = null,
                UnlockThreshold = null
            },

            [ArenaId.Ohio] = new ArenaConfigBase
            {
                Id = ArenaId.Ohio,
                EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver },
                DisplayName = "Ohio Streets",
                Difficulty = ArenaDifficulty.Normal,
                RecommendedMode = ArenaRecommendedMode.Both,
                BackgroundColor = ColorHex.Parse("4A4A4A"),
                FoodSpawnRatePerSecond = 4f,
                MaxFoodCount = 60,
                PovTemplates = new[]
                {
                    "POV: you're a capybara in Ohio",
                    "POV: your capy squad got lost in Ohio",
                    "POV: only 1% survive these Ohio streets",
                    "POV: the capybaras escaped to Ohio",
                    "POV: when the Ohio capybaras form a gang"
                },
                Tuning = new ArenaTuning { },
                PrerequisiteArenaId = ArenaId.Mall,
                UnlockThreshold = 200
            },

            [ArenaId.PoolParty] = new ArenaConfigBase
            {
                Id = ArenaId.PoolParty,
                EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver, EnemyType.Otter },
                DisplayName = "Pool Party Panic",
                Difficulty = ArenaDifficulty.Normal,
                RecommendedMode = ArenaRecommendedMode.Arcade,
                UnlockThreshold = 300,
                BackgroundColor = ColorHex.Parse("35b6ff"),
                FoodSpawnRatePerSecond = 4f,
                MaxFoodCount = 60,
                PovTemplates = new[]
                {
                    "POV: You crashed the neighborhood pool party",
                    "POV: These capys own the deep end now",
                    "POV: The pool noodles cannot stop the herd",
                    "POV: When capybara cannonballs take over",
                    "POV: Summer ended but the capy party rages on"
                },
                Tuning = new ArenaTuning { FoodSpawnRateMultiplier = 1.2f },
                PrerequisiteArenaId = ArenaId.Ohio
            },

            [ArenaId.Backrooms] = new ArenaConfigBase
            {
                Id = ArenaId.Backrooms,
                EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver, EnemyType.Otter, EnemyType.Bear },
                DisplayName = "Backrooms Buffet",
                Difficulty = ArenaDifficulty.Hard,
                RecommendedMode = ArenaRecommendedMode.Endless,
                UnlockThreshold = 400,
                BackgroundColor = ColorHex.Parse("e2d46b"),
                FoodSpawnRatePerSecond = 4f,
                MaxFoodCount = 60,
                PovTemplates = new[]
                {
                    "POV: You no-clipped into an all-you-can-eat buffet",
                    "POV: The fluorescent hum says stay. The capys say run.",
                    "POV: You can smell the mustiness and despair",
                    "POV: The backrooms have never seen capybaras",
                    "POV: This is not a happy place, but the buffet is endless"
                },
                Tuning = new ArenaTuning { FoodSpawnRateMultiplier = 0.9f, BotSpeedMultiplier = 1.1f },
                PrerequisiteArenaId = ArenaId.PoolParty
            },

            [ArenaId.NightMarket] = new ArenaConfigBase
            {
                Id = ArenaId.NightMarket,
                EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver, EnemyType.Otter, EnemyType.Bear, EnemyType.RedPanda },
                DisplayName = "Night Market Dash",
                Difficulty = ArenaDifficulty.Normal,
                RecommendedMode = ArenaRecommendedMode.Arcade,
                UnlockThreshold = 500,
                BackgroundColor = ColorHex.Parse("1a1a2e"),
                FoodSpawnRatePerSecond = 4f,
                MaxFoodCount = 60,
                PovTemplates = new[]
                {
                    "POV: You just turned the night market into a capybara buffet",
                    "POV: Lanterns, stalls, and total capy chaos",
                    "POV: The night market was not prepared for this",
                    "POV: When capybaras discover street food",
                    "POV: A peaceful evening turned into a capy convention"
                },
                Tuning = new ArenaTuning { FoodSpawnRateMultiplier = 1.1f },
                PrerequisiteArenaId = ArenaId.Backrooms
            },

            [ArenaId.VolcanoValley] = new ArenaConfigBase
            {
                Id = ArenaId.VolcanoValley,
                EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver, EnemyType.Otter, EnemyType.Bear, EnemyType.RedPanda, EnemyType.Lion, EnemyType.Tiger, EnemyType.Zebra },
                DisplayName = "Volcano Valley",
                Difficulty = ArenaDifficulty.Hard,
                RecommendedMode = ArenaRecommendedMode.Endless,
                UnlockThreshold = 600,
                BackgroundColor = ColorHex.Parse("3d2817"),
                FoodSpawnRatePerSecond = 4f,
                MaxFoodCount = 60,
                PovTemplates = new[]
                {
                    "POV: The floor is lava, but the buffet is endless",
                    "POV: You shouldn't be this chill near an active volcano",
                    "POV: The heat is intense, but the food is hotter",
                    "POV: Capybaras fear nothing, especially not volcanoes",
                    "POV: Welcome to the most dangerous capy dinner party"
                },
                Tuning = new ArenaTuning { FoodSpawnRateMultiplier = 0.9f, BotSpeedMultiplier = 1.1f },
                PrerequisiteArenaId = ArenaId.NightMarket
            },

            [ArenaId.SpriteShowcase] = new ArenaConfigBase
            {
                Id = ArenaId.SpriteShowcase,
                EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver, EnemyType.Otter, EnemyType.Bear, EnemyType.RedPanda, EnemyType.Lion, EnemyType.Tiger, EnemyType.Zebra },
                DisplayName = "Sprite/Demo Showcase",
                Difficulty = ArenaDifficulty.Easy,
                RecommendedMode = ArenaRecommendedMode.Both,
                UnlockThreshold = null,
                BackgroundColor = ColorHex.Parse("C0C0C0"),  // Light grey
                FoodSpawnRatePerSecond = 2f,
                MaxFoodCount = 20,
                PovTemplates = new[]
                {
                    "POV: Testing all the sprites",
                    "POV: Dev mode activated",
                    "POV: Sprite showcase time"
                },
                Tuning = new ArenaTuning
                {
                    BotSpeedMultiplier = 0.8f,
                    ArcadeBotCountOverride = 0,
                    EndlessMaxBotCountOverride = 0,
                }, // Default bots stay disabled for an uncluttered sprite inspection arena.
                PrerequisiteArenaId = null  // Always available (dev arena)
            }
        };

        /// <summary>
        /// Gets a deterministic random POV caption. RangeInclusive keeps the final template eligible.
        /// </summary>
        public static string GetRandomPovCaption(ArenaId arenaId)
        {
            var templates = BaseArenas[arenaId].PovTemplates;
            return templates[GameRng.RangeInclusive(0, templates.Length - 1)];
        }
    }

    /// <summary>
    /// Base arena content and tuning. Runtime prefab loading supplies geometry-derived fields.
    /// </summary>
    public class ArenaConfigBase
    {
        public ArenaId Id { get; set; }
        public EnemyType[] EnemyTypes { get; set; } = Array.Empty<EnemyType>();
        public string DisplayName { get; set; }
        public string[] PovTemplates { get; set; }
        public Color BackgroundColor { get; set; }
        public float FoodSpawnRatePerSecond { get; set; }
        public int MaxFoodCount { get; set; }
        public ArenaDifficulty Difficulty { get; set; }
        public ArenaRecommendedMode RecommendedMode { get; set; }
        public ArenaTuning Tuning { get; set; }
        public int? UnlockThreshold { get; set; }
        public ArenaId? PrerequisiteArenaId { get; set; }
    }
}
