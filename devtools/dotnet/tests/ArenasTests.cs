namespace CapySwarm.Tests
{
    using CapySwarm.Config;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class ArenasTests
    {
        [TestCase]
        public void BaseArenas_ProductionTuningMatchesMediumCandidate()
        {
            AssertTuning(ArenaId.Mall, 1.00f, 1.00f, 1.10f, 0.95f, 75f, 8, 2, 5);
            AssertTuning(ArenaId.Ohio, 1.00f, 1.00f, 1.00f, 1.00f, 65f, 9, 3, 6);
            AssertTuning(ArenaId.PoolParty, 1.20f, 1.00f, 1.10f, 1.00f, 60f, 9, 3, 7);
            AssertTuning(ArenaId.Backrooms, 0.90f, 1.10f, 0.95f, 1.05f, 55f, 10, 4, 8);
            AssertTuning(ArenaId.NightMarket, 1.10f, 1.00f, 1.05f, 1.05f, 55f, 10, 4, 8);
            AssertTuning(ArenaId.VolcanoValley, 0.90f, 1.10f, 0.90f, 1.10f, 50f, 10, 5, 9);
        }

        [TestCase]
        public void ArenaTuning_UsesGenericValuesForArcadeAndOverridesForEndless()
        {
            var tuning = new ArenaTuning
            {
                FoodSpawnRateMultiplier = 0.9f,
                BotSpeedMultiplier = 1.1f,
                EndlessFoodSpawnRateMultiplierOverride = 1.2f,
                EndlessBotSpeedMultiplierOverride = 0.8f,
            };

            AssertFloat(tuning.ResolveFoodSpawnRateMultiplier(GameMode.Arcade)).IsEqual(0.9f);
            AssertFloat(tuning.ResolveBotSpeedMultiplier(GameMode.Arcade)).IsEqual(1.1f);
            AssertFloat(tuning.ResolveFoodSpawnRateMultiplier(GameMode.Endless)).IsEqual(1.2f);
            AssertFloat(tuning.ResolveBotSpeedMultiplier(GameMode.Endless)).IsEqual(0.8f);
        }

        [TestCase]
        public void SpriteShowcaseTuning_RemainsDevFallback()
        {
            var tuning = Arenas.BaseArenas[ArenaId.SpriteShowcase].Tuning;

            AssertFloat(tuning.FoodSpawnRateMultiplier).IsEqual(1.0f);
            AssertFloat(tuning.BotSpeedMultiplier).IsEqual(0.8f);
            AssertThat(tuning.EndlessFoodSpawnRateMultiplierOverride).IsNull();
            AssertThat(tuning.EndlessBotSpeedMultiplierOverride).IsNull();
            AssertThat(tuning.ArcadeBotCountOverride).IsEqual(0);
            AssertThat(tuning.EndlessMaxBotCountOverride).IsEqual(0);
            AssertThat(tuning.EndlessBotStartingSizeMinOverride).IsNull();
            AssertThat(tuning.EndlessBotStartingSizeMaxOverride).IsNull();
        }

        [TestCase]
        public void BaseArenas_ContainsAllSevenArenasWithExpectedUnlockChain()
        {
            AssertInt(Arenas.BaseArenas.Count).IsEqual(7);

            AssertThat(Arenas.BaseArenas[ArenaId.Mall].UnlockThreshold).IsNull();
            AssertThat(Arenas.BaseArenas[ArenaId.Mall].PrerequisiteArenaId).IsNull();

            AssertInt(Arenas.BaseArenas[ArenaId.Ohio].UnlockThreshold.Value).IsEqual(200);
            AssertThat(Arenas.BaseArenas[ArenaId.Ohio].PrerequisiteArenaId.Value).IsEqual(ArenaId.Mall);

            AssertInt(Arenas.BaseArenas[ArenaId.PoolParty].UnlockThreshold.Value).IsEqual(300);
            AssertThat(Arenas.BaseArenas[ArenaId.PoolParty].PrerequisiteArenaId.Value).IsEqual(ArenaId.Ohio);

            AssertInt(Arenas.BaseArenas[ArenaId.Backrooms].UnlockThreshold.Value).IsEqual(400);
            AssertThat(Arenas.BaseArenas[ArenaId.Backrooms].PrerequisiteArenaId.Value).IsEqual(ArenaId.PoolParty);

            AssertInt(Arenas.BaseArenas[ArenaId.NightMarket].UnlockThreshold.Value).IsEqual(500);
            AssertThat(Arenas.BaseArenas[ArenaId.NightMarket].PrerequisiteArenaId.Value).IsEqual(ArenaId.Backrooms);

            AssertInt(Arenas.BaseArenas[ArenaId.VolcanoValley].UnlockThreshold.Value).IsEqual(600);
            AssertThat(Arenas.BaseArenas[ArenaId.VolcanoValley].PrerequisiteArenaId.Value).IsEqual(ArenaId.NightMarket);

            // Dev-only arena: always available, no prerequisite.
            AssertThat(Arenas.BaseArenas[ArenaId.SpriteShowcase].UnlockThreshold).IsNull();
            AssertThat(Arenas.BaseArenas[ArenaId.SpriteShowcase].PrerequisiteArenaId).IsNull();
        }

        private static void AssertTuning(
            ArenaId arenaId,
            float arcadeFoodMultiplier,
            float arcadeSpeedMultiplier,
            float endlessFoodMultiplier,
            float endlessSpeedMultiplier,
            float spawnInterval,
            int maxBots,
            int startingSizeMin,
            int startingSizeMax)
        {
            var tuning = Arenas.BaseArenas[arenaId].Tuning;
            AssertFloat(Arenas.BaseArenas[arenaId].FoodSpawnRatePerSecond).IsEqual(GameConstants.FoodSpawnRatePerSecond);
            AssertFloat(tuning.FoodSpawnRateMultiplier).IsEqual(arcadeFoodMultiplier);
            AssertFloat(tuning.BotSpeedMultiplier).IsEqual(arcadeSpeedMultiplier);
            AssertFloat(tuning.ResolveFoodSpawnRateMultiplier(GameMode.Arcade)).IsEqual(arcadeFoodMultiplier);
            AssertFloat(tuning.ResolveBotSpeedMultiplier(GameMode.Arcade)).IsEqual(arcadeSpeedMultiplier);
            AssertFloat(tuning.ResolveFoodSpawnRateMultiplier(GameMode.Endless)).IsEqual(endlessFoodMultiplier);
            AssertFloat(tuning.ResolveBotSpeedMultiplier(GameMode.Endless)).IsEqual(endlessSpeedMultiplier);
            AssertFloat(tuning.EndlessBotSpawnIntervalOverride.Value).IsEqual(spawnInterval);
            AssertThat(tuning.EndlessMaxBotCountOverride).IsEqual(maxBots);
            AssertThat(tuning.EndlessBotStartingSizeMinOverride).IsEqual(startingSizeMin);
            AssertThat(tuning.EndlessBotStartingSizeMaxOverride).IsEqual(startingSizeMax);

            var range = tuning.ResolveEndlessBotStartingSizeRange(GameConstants.BotStartingSizeMin, GameConstants.BotStartingSizeMax);
            AssertInt(range.Min).IsEqual(startingSizeMin);
            AssertInt(range.Max).IsEqual(startingSizeMax);
        }
    }
}
