namespace CapySwarm.Tests
{
    using System;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using NUnit.Framework;

    [TestFixture]
    public sealed class MediumBalanceCandidateTests
    {
        private static readonly ArenaId[] ProductionArenas =
        {
            ArenaId.Mall,
            ArenaId.Ohio,
            ArenaId.PoolParty,
            ArenaId.Backrooms,
            ArenaId.NightMarket,
            ArenaId.VolcanoValley,
        };

        [Test]
        public void DifficultyManager_ProductionRowsCatchUpThrough240Seconds()
        {
            foreach (ArenaId arenaId in ProductionArenas)
            {
                var tuning = Arenas.BaseArenas[arenaId].Tuning;
                var state = NewEndlessState(tuning);
                int botCount = GameConstants.EndlessInitialBotCount;
                int spawnCallbacks = 0;
                int speedCallbacks = 0;

                var manager = new DifficultyManager(
                    getCurrentBotCount: () => botCount,
                    spawnAdditionalBot: () =>
                    {
                        botCount++;
                        spawnCallbacks++;
                    },
                    applyBotSpeedMultiplier: () => speedCallbacks++);

                state.ElapsedTime = 240f;
                manager.Update(state);

                int expectedSpawns = Math.Min(
                    tuning.EndlessMaxBotCountOverride.Value - GameConstants.EndlessInitialBotCount,
                    (int)(state.ElapsedTime / tuning.EndlessBotSpawnIntervalOverride.Value));
                Assert.AreEqual(GameConstants.EndlessInitialBotCount + expectedSpawns, botCount, arenaId.ToString());
                Assert.AreEqual(expectedSpawns, spawnCallbacks, arenaId.ToString());
                Assert.AreEqual(expectedSpawns * tuning.EndlessBotSpawnIntervalOverride.Value,
                    state.LastBotSpawnTime, 0.001f, arenaId.ToString());

                Assert.AreEqual(8, state.PressureLevel, arenaId.ToString());
                Assert.AreEqual(8, state.EnergySpawnRateLevel, arenaId.ToString());
                Assert.AreEqual(1.15f, state.CurrentSpeedMultiplier, 0.001f, arenaId.ToString());
                Assert.AreEqual(3, speedCallbacks, arenaId.ToString());
                Assert.AreEqual(210f, state.LastSpeedIncreaseTime, 0.001f, arenaId.ToString());
            }
        }

        [Test]
        public void DifficultyManager_CheckpointsExposeIndependentPressureEnergyAndSpeedBeats()
        {
            var state = NewEndlessState(Arenas.BaseArenas[ArenaId.Mall].Tuning);
            int botCount = GameConstants.EndlessInitialBotCount;
            var manager = new DifficultyManager(
                getCurrentBotCount: () => botCount,
                spawnAdditionalBot: () => botCount++,
                applyBotSpeedMultiplier: () => { });

            foreach (float checkpoint in new[] { 30f, 50f, 55f, 60f, 65f, 75f, 90f, 120f, 180f, 240f })
            {
                state.ElapsedTime = checkpoint;
                manager.Update(state);

                Assert.AreEqual((int)(checkpoint / GameConstants.EndlessPressureRampInterval),
                    state.PressureLevel, $"pressure at {checkpoint}s");
                Assert.AreEqual((int)(checkpoint / GameConstants.EndlessEnergySpawnRateRampInterval),
                    state.EnergySpawnRateLevel, $"energy at {checkpoint}s");
                Assert.AreEqual(ExpectedSpeedAt(checkpoint), state.CurrentSpeedMultiplier, 0.001f,
                    $"speed at {checkpoint}s");
                Assert.AreEqual(GameConstants.GetEndlessEnergySpawnInterval(state.EnergySpawnRateLevel),
                    GameConstants.GetEndlessEnergySpawnInterval((int)(checkpoint / 30f)), 0.001f,
                    $"energy interval at {checkpoint}s");
            }
        }

        [Test]
        public void DifficultyManager_UsesConfiguredCadenceAndCapAtEveryCheckpoint()
        {
            foreach (ArenaId arenaId in ProductionArenas)
            {
                var tuning = Arenas.BaseArenas[arenaId].Tuning;
                var state = NewEndlessState(tuning);
                int botCount = GameConstants.EndlessInitialBotCount;
                var manager = new DifficultyManager(
                    getCurrentBotCount: () => botCount,
                    spawnAdditionalBot: () => botCount++,
                    applyBotSpeedMultiplier: () => { });

                foreach (float checkpoint in new[] { 30f, 50f, 55f, 60f, 65f, 75f, 90f, 120f, 180f, 240f })
                {
                    state.ElapsedTime = checkpoint;
                    manager.Update(state);

                    int expected = Math.Min(
                        tuning.EndlessMaxBotCountOverride.Value,
                        GameConstants.EndlessInitialBotCount +
                        (int)(checkpoint / tuning.EndlessBotSpawnIntervalOverride.Value));
                    Assert.AreEqual(expected, botCount, $"{arenaId} bot cap/cadence at {checkpoint}s");
                }
            }
        }

        [Test]
        public void BattleAbilityThresholds_MatchCandidateHerdSizesAndTail()
        {
            var expectedThresholds = new[] { 100, 280, 520, 750, 1010, 1300, 1620, 1970, 2350, 2760 };
            var expectedHerdSizes = new[] { 10, 28, 52, 75, 101, 130, 162, 197, 235, 276 };

            for (int i = 0; i < expectedThresholds.Length; i++)
            {
                Assert.AreEqual(expectedThresholds[i], GameConstants.GetBattleAbilityScoreThreshold(i));
                Assert.AreEqual(expectedThresholds[i], GameConstants.CalculateScore(expectedHerdSizes[i], 0));
                if (i > 0)
                    Assert.Greater(expectedThresholds[i], expectedThresholds[i - 1]);
            }

            Assert.AreEqual(3210, GameConstants.GetBattleAbilityScoreThreshold(expectedThresholds.Length));
            Assert.AreEqual(450, GameConstants.BattleAbilityScoreThresholdStepAfterCurve);
        }

        private static RoundState NewEndlessState(ArenaTuning tuning)
        {
            return new RoundState
            {
                Mode = GameMode.Endless,
                ArenaConfig = new ArenaConfig { Tuning = tuning },
                CurrentSpeedMultiplier = 1f,
            };
        }

        private static float ExpectedSpeedAt(float elapsed)
        {
            if (elapsed < 90f)
                return 1f;

            int increments = 1 + (int)((elapsed - 90f) / GameConstants.EndlessSpeedIncreaseInterval);
            return Math.Min(
                GameConstants.EndlessMaxSpeedMultiplier,
                1f + (increments * GameConstants.EndlessSpeedIncreasePercent));
        }
    }
}
