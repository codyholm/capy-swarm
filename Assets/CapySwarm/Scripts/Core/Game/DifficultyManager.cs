using CapySwarm.Types;

namespace CapySwarm.Game
{
    public sealed class DifficultyManager
    {
        private readonly System.Func<int> _getCurrentBotCount;
        private readonly System.Action _spawnAdditionalBot;
        private readonly System.Action _applyBotSpeedMultiplier;
        private readonly System.Action<string> _diagnostic;

        public DifficultyManager(
            System.Func<int> getCurrentBotCount,
            System.Action spawnAdditionalBot,
            System.Action applyBotSpeedMultiplier,
            System.Action<string> diagnostic = null)
        {
            _getCurrentBotCount = getCurrentBotCount;
            _spawnAdditionalBot = spawnAdditionalBot;
            _applyBotSpeedMultiplier = applyBotSpeedMultiplier;
            _diagnostic = diagnostic ?? (_ => { });
        }

        public void Update(RoundState state)
        {
            if (state == null) return;
            if (state.Mode != GameMode.Endless) return;

            float elapsed = state.ElapsedTime;
            int maxBots = state.ArenaConfig.Tuning?.EndlessMaxBotCountOverride ?? GameConstants.EndlessMaxBotCount;
            float botSpawnInterval = state.ArenaConfig.Tuning?.EndlessBotSpawnIntervalOverride
                ?? GameConstants.EndlessBotSpawnInterval;

            // Bot spawning uses the arena cadence. If already at the cap, preserve the pending tick
            // so a later freed-up slot can consume it instead of losing the spawn opportunity.
            while (elapsed - state.LastBotSpawnTime >= botSpawnInterval)
            {
                if (_getCurrentBotCount() >= maxBots) break;

                _spawnAdditionalBot();
                state.LastBotSpawnTime += botSpawnInterval;
                _diagnostic($"Endless: Spawned additional bot at t={elapsed:F0}s. Total bots: {_getCurrentBotCount()}");
            }

            // Speed increase: first increase at t=90 (60 + 30s offset from bot spawn), then every
            // 60s thereafter. Catch-up while loop — each iteration recomputes its own next
            // threshold since the first gap (90s) differs from the steady-state interval (60s).
            float speedStartTime = GameConstants.EndlessBotSpawnInterval + GameConstants.EndlessSpeedIncreaseOffset; // 60 + 30 = 90
            while (state.CurrentSpeedMultiplier < GameConstants.EndlessMaxSpeedMultiplier)
            {
                float nextThreshold = state.LastSpeedIncreaseTime <= 0f
                    ? speedStartTime
                    : state.LastSpeedIncreaseTime + GameConstants.EndlessSpeedIncreaseInterval;

                if (elapsed < nextThreshold) break;

                state.CurrentSpeedMultiplier = System.MathF.Min(
                    state.CurrentSpeedMultiplier + GameConstants.EndlessSpeedIncreasePercent,
                    GameConstants.EndlessMaxSpeedMultiplier);
                state.LastSpeedIncreaseTime = nextThreshold;
                _applyBotSpeedMultiplier();
                _diagnostic(System.FormattableString.Invariant(
                    $"Endless: Speed increased to {state.CurrentSpeedMultiplier * 100f:F0}% at t={elapsed:F0}s"));
            }

            while (elapsed - state.LastPressureRampTime >= GameConstants.EndlessPressureRampInterval)
            {
                state.PressureLevel++;
                state.LastPressureRampTime += GameConstants.EndlessPressureRampInterval;
            }

            while (elapsed - state.LastEnergySpawnRateRampTime >= GameConstants.EndlessEnergySpawnRateRampInterval)
            {
                state.EnergySpawnRateLevel++;
                state.LastEnergySpawnRateRampTime += GameConstants.EndlessEnergySpawnRateRampInterval;
            }
        }
    }
}
