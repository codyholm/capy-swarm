namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class DifficultyManagerTests
    {
        private static RoundState NewEndlessState() => new RoundState
        {
            Mode = GameMode.Endless,
            ArenaConfig = new ArenaConfig(),
        };

        [TestCase]
        public void Update_LargeElapsedTime_CatchesUpPressureRamp()
        {
            var state = NewEndlessState();
            state.ElapsedTime = GameConstants.EndlessPressureRampInterval * 3;
            state.CurrentSpeedMultiplier = GameConstants.EndlessMaxSpeedMultiplier;

            var manager = new DifficultyManager(
                getCurrentBotCount: () => GameConstants.EndlessMaxBotCount,
                spawnAdditionalBot: () => { },
                applyBotSpeedMultiplier: () => { });

            manager.Update(state);

            AssertInt(state.PressureLevel).IsEqual(3);
            AssertFloat(state.LastPressureRampTime).IsEqual(state.ElapsedTime);
            AssertInt(state.EnergySpawnRateLevel).IsEqual(3);
            AssertFloat(state.LastEnergySpawnRateRampTime).IsEqual(state.ElapsedTime);
        }

        [TestCase]
        public void Update_PressureAndEnergySpawnRateRamps_CatchUpIndependently()
        {
            var state = NewEndlessState();
            state.ElapsedTime = GameConstants.EndlessPressureRampInterval * 3;
            state.PressureLevel = 2;
            state.LastPressureRampTime = GameConstants.EndlessPressureRampInterval * 2;
            state.CurrentSpeedMultiplier = GameConstants.EndlessMaxSpeedMultiplier;

            var manager = new DifficultyManager(
                getCurrentBotCount: () => GameConstants.EndlessMaxBotCount,
                spawnAdditionalBot: () => { },
                applyBotSpeedMultiplier: () => { });

            manager.Update(state);

            AssertInt(state.PressureLevel).IsEqual(3);
            AssertFloat(state.LastPressureRampTime).IsEqual(state.ElapsedTime);
            AssertInt(state.EnergySpawnRateLevel).IsEqual(3);
            AssertFloat(state.LastEnergySpawnRateRampTime).IsEqual(state.ElapsedTime);
        }

        [TestCase]
        public void Update_EndlessBotSpawnIntervalOverride_UsesAuthoredCadenceForCatchUp()
        {
            int botCount = 0;
            var state = NewEndlessState();
            state.ArenaConfig.Tuning = new ArenaTuning { EndlessBotSpawnIntervalOverride = 20f };
            state.ElapsedTime = 60f;

            var manager = new DifficultyManager(
                getCurrentBotCount: () => botCount,
                spawnAdditionalBot: () => botCount++,
                applyBotSpeedMultiplier: () => { });

            manager.Update(state);

            AssertInt(botCount).IsEqual(3);
            AssertFloat(state.LastBotSpawnTime).IsEqual(60f);
        }

        [TestCase]
        public void Update_NullEndlessBotSpawnIntervalOverride_UsesGlobalCadence()
        {
            int botCount = 0;
            var state = NewEndlessState();
            state.ArenaConfig.Tuning = new ArenaTuning { EndlessBotSpawnIntervalOverride = null };
            state.ElapsedTime = GameConstants.EndlessBotSpawnInterval;

            var manager = new DifficultyManager(
                getCurrentBotCount: () => botCount,
                spawnAdditionalBot: () => botCount++,
                applyBotSpeedMultiplier: () => { });

            manager.Update(state);

            AssertInt(botCount).IsEqual(1);
            AssertFloat(state.LastBotSpawnTime).IsEqual(GameConstants.EndlessBotSpawnInterval);
        }

        [TestCase]
        public void Update_EndlessBotSpawnIntervalOverride_DoesNotMoveGlobalSpeedRampAnchor()
        {
            int botCount = 0;
            int speedApplications = 0;
            float speedStartTime = GameConstants.EndlessBotSpawnInterval + GameConstants.EndlessSpeedIncreaseOffset;
            var state = NewEndlessState();
            state.ArenaConfig.Tuning = new ArenaTuning { EndlessBotSpawnIntervalOverride = 20f };

            var manager = new DifficultyManager(
                getCurrentBotCount: () => botCount,
                spawnAdditionalBot: () => botCount++,
                applyBotSpeedMultiplier: () => speedApplications++);

            state.ElapsedTime = speedStartTime - 1f;
            manager.Update(state);
            AssertFloat(state.CurrentSpeedMultiplier).IsEqual(1f);
            AssertInt(speedApplications).IsEqual(0);

            state.ElapsedTime = speedStartTime;
            manager.Update(state);

            AssertFloat(state.CurrentSpeedMultiplier).IsEqual(1f + GameConstants.EndlessSpeedIncreasePercent);
            AssertFloat(state.LastSpeedIncreaseTime).IsEqual(speedStartTime);
            AssertInt(speedApplications).IsEqual(1);
        }

        [TestCase]
        public void Update_SpawnAndSpeedDiagnostics_PreserveExactOrderAndMessages()
        {
            int botCount = 0;
            var diagnostics = new List<string>();
            var state = NewEndlessState();
            state.ElapsedTime = GameConstants.EndlessBotSpawnInterval + GameConstants.EndlessSpeedIncreaseOffset;

            var manager = new DifficultyManager(
                getCurrentBotCount: () => botCount,
                spawnAdditionalBot: () => botCount++,
                applyBotSpeedMultiplier: () => { },
                diagnostic: diagnostics.Add);

            manager.Update(state);

            NUnit.Framework.Assert.That(diagnostics, NUnit.Framework.Is.EqualTo(new[]
            {
                "Endless: Spawned additional bot at t=90s. Total bots: 1",
                "Endless: Speed increased to 105% at t=90s"
            }));
        }

        // All four Endless ramps must now be catch-up `while`
        // loops, not just pressure/energy. Regression guard: a single big ElapsedTime jump must
        // land in the exact same RoundState as the equivalent sequence of small per-second ticks
        // — this is the property that single-step `if`-based ramps would fail (they'd silently
        // "lose" ticks on the jump path, e.g. after an app background/resume on mobile).
        [TestCase]
        public void Update_300SecondJump_MatchesState_Of300OneSecondUpdates()
        {
            int jumpBotCount = 0;
            var jumpState = NewEndlessState();
            var jumpManager = new DifficultyManager(
                getCurrentBotCount: () => jumpBotCount,
                spawnAdditionalBot: () => jumpBotCount++,
                applyBotSpeedMultiplier: () => { });

            jumpState.ElapsedTime = 300f;
            jumpManager.Update(jumpState);

            int incBotCount = 0;
            var incState = NewEndlessState();
            var incManager = new DifficultyManager(
                getCurrentBotCount: () => incBotCount,
                spawnAdditionalBot: () => incBotCount++,
                applyBotSpeedMultiplier: () => { });

            for (int t = 1; t <= 300; t++)
            {
                incState.ElapsedTime = t;
                incManager.Update(incState);
            }

            AssertInt(jumpBotCount).IsEqual(incBotCount);
            AssertFloat(jumpState.LastBotSpawnTime).IsEqual(incState.LastBotSpawnTime);
            AssertFloat(jumpState.CurrentSpeedMultiplier).IsEqual(incState.CurrentSpeedMultiplier);
            AssertFloat(jumpState.LastSpeedIncreaseTime).IsEqual(incState.LastSpeedIncreaseTime);
            AssertInt(jumpState.PressureLevel).IsEqual(incState.PressureLevel);
            AssertFloat(jumpState.LastPressureRampTime).IsEqual(incState.LastPressureRampTime);
            AssertInt(jumpState.EnergySpawnRateLevel).IsEqual(incState.EnergySpawnRateLevel);
            AssertFloat(jumpState.LastEnergySpawnRateRampTime).IsEqual(incState.LastEnergySpawnRateRampTime);

            // Sanity: the jump path actually caught up (didn't silently freeze at 0/1.0).
            AssertInt(jumpBotCount).IsGreater(0);
            AssertFloat(jumpState.CurrentSpeedMultiplier).IsGreater(1.0f);
            AssertInt(jumpState.PressureLevel).IsGreater(0);
        }
    }
}
