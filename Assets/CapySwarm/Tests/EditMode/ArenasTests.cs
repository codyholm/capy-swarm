namespace CapySwarm.Tests
{
    using CapySwarm.Config;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    // (OhioAndMall_AreRetargetedToAuthoredContentScenes) asserted ArenaConfigBase.ScenePath —
    // instead of a string scene path). That test is DROPPED, not adapted — there is no ScenePath
    // left to assert. Replaced with a data-integrity check on the retained fields (roster
    // completeness + the unlock-threshold/prerequisite chain), which is exactly the kind of
    // regression a future edit to BaseArenas could otherwise silently break.
    [TestSuite]
    public class ArenasTests
    {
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
    }
}
