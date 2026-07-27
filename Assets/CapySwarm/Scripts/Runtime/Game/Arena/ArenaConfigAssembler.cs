using System;
using CapySwarm.Types;
using CapySwarm.Config;

namespace CapySwarm.Game
{
    /// <summary>
    /// Pure merge of the two arena data sources into the single <see cref="ArenaConfig"/> that
    /// <c>GameLogic.CreateRoundState(ArenaId, GameMode, ArenaConfig)</c> consumes (assembling that
    /// config is the caller's responsibility, not GameLogic's).
    ///
    /// Sources:
    ///   • <see cref="LoadedArena"/> — prefab GEOMETRY (bounds → Width/Height; scanned obstacles),
    ///     already converted to gameplay pixels by <see cref="ArenaLoader"/>.
    ///   • <see cref="ArenaConfigBase"/> (from <c>Arenas.BaseArenas[id]</c>) — DATA-ONLY tuning/roster:
    ///     id, name, difficulty, recommended mode, EnemyTypes, food-spawn fields, PovTemplates,
    ///     BackgroundColor, ArenaTuning, unlock/prerequisite.
    ///
    /// This helper is pure so it is fully EditMode-testable. The round bootstrap
    /// (RoundFlowOrchestrator / GameController.StartRound) only WIRES it in; the merge does NOT
    /// belong in ArenaLoader (which owns geometry) nor in GameLogic (which owns round state).
    /// </summary>
    public static class ArenaConfigAssembler
    {
        public static ArenaConfig Merge(LoadedArena loaded, ArenaConfigBase baseConfig)
        {
            if (loaded == null)
                throw new ArgumentNullException(nameof(loaded));
            if (baseConfig == null)
                throw new ArgumentNullException(nameof(baseConfig));
            if (loaded.Id != baseConfig.Id)
                throw new InvalidOperationException(
                    $"Arena id mismatch: prefab is '{loaded.Id}' but BaseArenas entry is '{baseConfig.Id}'.");

            return new ArenaConfig
            {
                // --- from BaseArenas (data-only tuning/roster) ---
                Id = baseConfig.Id,
                EnemyTypes = baseConfig.EnemyTypes,
                DisplayName = baseConfig.DisplayName,
                PovTemplates = baseConfig.PovTemplates,
                BackgroundColorHex = baseConfig.BackgroundColorHex,
                FoodSpawnRatePerSecond = baseConfig.FoodSpawnRatePerSecond,
                MaxFoodCount = baseConfig.MaxFoodCount,
                Difficulty = baseConfig.Difficulty,
                RecommendedMode = baseConfig.RecommendedMode,
                Tuning = baseConfig.Tuning,
                UnlockThreshold = baseConfig.UnlockThreshold,
                PrerequisiteArenaId = baseConfig.PrerequisiteArenaId,

                // --- from the prefab (geometry, already in gameplay pixels) ---
                Width = loaded.WidthPx,
                Height = loaded.HeightPx,
                ObstacleConfigs = loaded.Obstacles,
            };
        }
    }
}
