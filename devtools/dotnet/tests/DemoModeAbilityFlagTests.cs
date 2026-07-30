namespace CapySwarm.Tests
{
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class DemoModeAbilityFlagTests
    {
        [TestCase]
        public void GetSkinRaw_ReturnsRequestedSkinId()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_skin=frog_suit");
            try
            {
                AssertString(DemoMode.GetSkinRaw()).IsEqual("frog_suit");
            }
            finally
            {
                DemoMode.ArgsProvider = null;
            }
        }

        [TestCase]
        public void TryParseAbilityId_AcceptsCatalogAbilityIds()
        {
            bool parsed = DemoMode.TryParseAbilityId("SnackToss", out var abilityId);

            AssertThat(parsed).IsTrue();
            AssertThat(abilityId).IsEqual(AbilityId.SnackToss);
        }

        [TestCase]
        public void TryParseAbilityPlan_ParsesAbilityTierSchedule()
        {
            bool parsed = DemoMode.TryParseAbilityPlan(
                "SnackToss:1@0.5,MudPuddle:5@4",
                out var plan,
                out var error);

            AssertThat(parsed).IsTrue();
            AssertString(error).IsEmpty();
            AssertInt(plan.Count).IsEqual(2);
            AssertThat(plan[0].AbilityId).IsEqual(AbilityId.SnackToss);
            AssertInt(plan[0].Tier).IsEqual(1);
            AssertFloat(plan[0].AtSeconds).IsEqual(0.5f);
            AssertThat(plan[1].AbilityId).IsEqual(AbilityId.MudPuddle);
            AssertInt(plan[1].Tier).IsEqual(5);
            AssertFloat(plan[1].AtSeconds).IsEqual(4f);
        }

        [TestCase]
        public void TryParseAbilityPlan_RejectsUnknownAbility()
        {
            bool parsed = DemoMode.TryParseAbilityPlan(
                "NotReal:1@0",
                out var plan,
                out var error);

            AssertThat(parsed).IsFalse();
            AssertInt(plan.Count).IsEqual(0);
            AssertString(error).Contains("NotReal");
        }

        [TestCase]
        public void TryParseEnemyType_AcceptsSnakeCaseSpecies()
        {
            bool parsed = DemoMode.TryParseEnemyType("red_panda", out var enemyType);

            AssertThat(parsed).IsTrue();
            AssertThat(enemyType).IsEqual(EnemyType.RedPanda);
        }

        [TestCase]
        public void TryParseEnemyType_AcceptsEnumStyleSpecies()
        {
            bool parsed = DemoMode.TryParseEnemyType("RedPanda", out var enemyType);

            AssertThat(parsed).IsTrue();
            AssertThat(enemyType).IsEqual(EnemyType.RedPanda);
        }

        [TestCase]
        public void TryParseEnemyType_AcceptsKebabCaseSpecies()
        {
            bool parsed = DemoMode.TryParseEnemyType("red-panda", out var enemyType);

            AssertThat(parsed).IsTrue();
            AssertThat(enemyType).IsEqual(EnemyType.RedPanda);
        }

        [TestCase]
        public void TryParseEnemyType_AcceptsSpacedSpecies()
        {
            bool parsed = DemoMode.TryParseEnemyType("red panda", out var enemyType);

            AssertThat(parsed).IsTrue();
            AssertThat(enemyType).IsEqual(EnemyType.RedPanda);
        }

        [TestCase]
        public void TryParseEnemyType_RejectsUnknownSpecies()
        {
            bool parsed = DemoMode.TryParseEnemyType("not_real", out _);

            AssertThat(parsed).IsFalse();
        }

        [TestCase]
        public void TryParseEnemySpawnCount_ClampsToAtLeastOne()
        {
            bool parsed = DemoMode.TryParseEnemySpawnCount("0", out int count, out string error);

            AssertThat(parsed).IsTrue();
            AssertInt(count).IsEqual(1);
            AssertString(error).IsEmpty();
        }
    }
}
