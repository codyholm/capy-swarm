namespace CapySwarm.Tests
{
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using After = NUnit.Framework.TearDownAttribute;

    [TestSuite]
    public class CapyDemoArgsProviderTests
    {
        [After]
        public void Teardown()
        {
            DemoMode.ArgsProvider = null;
        }

        [TestCase]
        public void GetArgs_WithUnsetEnv_ReturnsEmptyArray()
        {
            var provider = new CapyDemoArgsProvider(() => null);

            string[] args = provider.GetArgs();

            AssertInt(args.Length).IsEqual(0);
        }

        [TestCase]
        public void GetArgs_SplitsCapyDemoArgsOnSingleSpaces()
        {
            var provider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_report_path=/tmp/capy/report.json");

            string[] args = provider.GetArgs();

            AssertInt(args.Length).IsEqual(3);
            AssertString(args[0]).IsEqual("--demo");
            AssertString(args[1]).IsEqual("--demo_seed=42");
            AssertString(args[2]).IsEqual("--demo_report_path=/tmp/capy/report.json");
        }

        [TestCase]
        public void GetArgs_DoesNotInterpretQuotesOrEscapes()
        {
            var provider = new CapyDemoArgsProvider(() => "--demo_report_path=\"/tmp/with space/report.json\"");

            string[] args = provider.GetArgs();

            AssertInt(args.Length).IsEqual(2);
            AssertString(args[0]).IsEqual("--demo_report_path=\"/tmp/with");
            AssertString(args[1]).IsEqual("space/report.json\"");
        }

        [TestCase]
        public void DemoMode_CanReadFlagsFromCapyDemoArgsProvider()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => "--demo --demo_seed=123 --demo_run_seconds=7");

            AssertBool(DemoMode.IsEnabled()).IsTrue();
            AssertInt(DemoMode.GetSeed().Value).IsEqual(123);
            AssertInt(DemoMode.GetRunSeconds()).IsEqual(7);
        }
    }
}
