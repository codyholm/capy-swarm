namespace CapySwarm.Tests
{
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class GameLogicTests
    {
        private static ArenaConfig BuildTestArenaConfig(ArenaId arenaId, float width, float height)
        {
            var baseArena = Arenas.BaseArenas[arenaId];
            return new ArenaConfig
            {
                Id = baseArena.Id,
                EnemyTypes = baseArena.EnemyTypes,
                DisplayName = baseArena.DisplayName,
                PovTemplates = baseArena.PovTemplates,
                Width = width,
                Height = height,
                BackgroundColorHex = baseArena.BackgroundColorHex,
                FoodSpawnRatePerSecond = baseArena.FoodSpawnRatePerSecond,
                MaxFoodCount = baseArena.MaxFoodCount,
                Difficulty = baseArena.Difficulty,
                RecommendedMode = baseArena.RecommendedMode,
                Tuning = baseArena.Tuning,
                UnlockThreshold = baseArena.UnlockThreshold,
                PrerequisiteArenaId = baseArena.PrerequisiteArenaId
            };
        }

        [TestCase]
        public void CreateRoundState_ArcadeMode_Has120SecondDuration()
        {
            var state = GameLogic.CreateRoundState(ArenaId.Ohio, GameMode.Arcade, BuildTestArenaConfig(ArenaId.Ohio, 1024, 800));
            AssertFloat(state.RoundDuration).IsEqual(120f);
        }

        [TestCase]
        public void CreateRoundState_EndlessMode_HasInfiniteDuration()
        {
            var state = GameLogic.CreateRoundState(ArenaId.Ohio, GameMode.Endless, BuildTestArenaConfig(ArenaId.Ohio, 1024, 800));
            AssertBool(float.IsPositiveInfinity(state.RoundDuration)).IsTrue();
        }

        [TestCase]
        public void CreateRoundState_EndlessMode_Has3Lives()
        {
            var state = GameLogic.CreateRoundState(ArenaId.Ohio, GameMode.Endless, BuildTestArenaConfig(ArenaId.Ohio, 1024, 800));
            AssertInt(state.LivesRemaining).IsEqual(3);
        }

        [TestCase]
        public void CreateRoundState_InitializesSpeedMultiplierTo1()
        {
            var state = GameLogic.CreateRoundState(ArenaId.Ohio, GameMode.Arcade, BuildTestArenaConfig(ArenaId.Ohio, 1024, 800));
            AssertFloat(state.CurrentSpeedMultiplier).IsEqual(1.0f);
        }

        [TestCase]
        public void CreateRoundState_InitializesPressureLevelTo0()
        {
            var state = GameLogic.CreateRoundState(ArenaId.Ohio, GameMode.Endless, BuildTestArenaConfig(ArenaId.Ohio, 1024, 800));
            AssertInt(state.PressureLevel).IsEqual(0);
            AssertFloat(state.LastPressureRampTime).IsEqual(0.0f);
        }

        [TestCase]
        public void CreateRoundState_InitializesEnergySpawnRateLevelTo0()
        {
            var state = GameLogic.CreateRoundState(ArenaId.Ohio, GameMode.Endless, BuildTestArenaConfig(ArenaId.Ohio, 1024, 800));
            AssertInt(state.EnergySpawnRateLevel).IsEqual(0);
            AssertFloat(state.LastEnergySpawnRateRampTime).IsEqual(0.0f);
        }
    }
}
