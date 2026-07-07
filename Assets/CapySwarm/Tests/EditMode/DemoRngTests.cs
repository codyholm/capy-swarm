namespace CapySwarm.Tests
{
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using Before = NUnit.Framework.SetUpAttribute;
    using After = NUnit.Framework.TearDownAttribute;

    [TestSuite]
    public class DemoRngTests
    {
        [Before]
        public void Setup()
        {
            // Replace Unity calls with no-ops to avoid Unity runtime dependency
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.Reset();
        }

        [After]
        public void Teardown()
        {
            DemoRng.Reset();
            DemoRng.ResetDelegates();
        }

        [TestCase]
        public void Initialize_WithSeed_SetsIsInitializedTrue()
        {
            AssertBool(DemoRng.IsInitialized).IsFalse();

            DemoRng.Initialize(42);
            AssertBool(DemoRng.IsInitialized).IsTrue();
        }

        [TestCase]
        public void Initialize_SameSeed_ProducesSameFirstValue()
        {
            DemoRng.Initialize(12345);
            int first = DemoRng.Shared.Next(1000);

            DemoRng.Reset();
            DemoRng.Initialize(12345);
            int second = DemoRng.Shared.Next(1000);

            AssertInt(first).IsEqual(second);
        }

        [TestCase]
        public void Initialize_DifferentSeeds_ProduceDifferentValues()
        {
            DemoRng.Initialize(11111);
            int first = DemoRng.Shared.Next(10000);

            DemoRng.Reset();
            DemoRng.Initialize(99999);
            int second = DemoRng.Shared.Next(10000);

            AssertInt(first).IsNotEqual(second);
        }

        [TestCase]
        public void Initialize_NullSeed_UsesTimeBased()
        {
            DemoRng.Initialize(null);
            AssertBool(DemoRng.IsInitialized).IsTrue();
            // Just verify it doesn't throw and produces values
            int value = DemoRng.Shared.Next(1000);
            AssertInt(value).IsBetween(0, 999);
        }

        [TestCase]
        public void Initialize_CalledTwice_SetsWasReinitialized()
        {
            // Ensure clean state - Reset() clears _wasReinitialized
            DemoRng.Reset();

            DemoRng.Initialize(100);
            AssertBool(DemoRng.WasReinitialized).IsFalse();

            DemoRng.Initialize(200);
            AssertBool(DemoRng.WasReinitialized).IsTrue();
        }

        [TestCase]
        public void Shared_ProducesConsistentSequence()
        {
            DemoRng.Initialize(42);

            // Generate a sequence
            int[] sequence = new int[5];
            for (int i = 0; i < 5; i++)
                sequence[i] = DemoRng.Shared.Next(100);

            // Reset and regenerate
            DemoRng.Reset();
            DemoRng.Initialize(42);

            for (int i = 0; i < 5; i++)
            {
                int value = DemoRng.Shared.Next(100);
                AssertInt(value).IsEqual(sequence[i]);
            }
        }
    }
}
