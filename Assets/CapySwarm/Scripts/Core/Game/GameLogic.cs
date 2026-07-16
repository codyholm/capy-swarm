using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public static class GameLogic
    {
        // ==================== ROUND INITIALIZATION ====================

        /// <summary>
        /// Create a new pure-data round state for the given, already-resolved arena config.
        /// </summary>
        public static RoundState CreateRoundState(ArenaId arenaId, GameMode mode, ArenaConfig arenaConfig)
        {
            return new RoundState
            {
                ArenaId = arenaId,
                ArenaConfig = arenaConfig,
                ElapsedTime = 0,
                RoundDuration = mode == GameMode.Endless ? float.PositiveInfinity : GameConstants.RoundDurationSeconds,
                IsGameOver = false,
                FinalScore = null,
                MaxHerdSize = GameConstants.PlayerStartingSize,
                BotsDefeated = 0,
                CoinPickupsCollected = 0,
                CoinsCollected = 0,
                Mode = mode,
                LivesRemaining = mode == GameMode.Endless ? GameConstants.EndlessMaxLives : 0,
                PressureLevel = 0,
                LastPressureRampTime = 0,
                EnergySpawnRateLevel = 0,
                LastEnergySpawnRateRampTime = 0,
                LastEnergySpawnTime = 0,
                LastBotSpawnTime = 0,
                LastSpeedIncreaseTime = 0,
                CurrentSpeedMultiplier = 1.0f,
                LastObstacleHitTime = 0,
                LastBotBattleTime = 0,
                HasActiveShield = false,
                ShieldExpiresAt = 0
            };
        }
    }
}
