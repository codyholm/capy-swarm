namespace CapySwarm.Tests
{
    using System.Collections.Generic;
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

        [TestCase]
        public void ConfigureRuntimeDefaults_AfterFallbackUse_InstallsCallbacksAndResetClearsThem()
        {
            DemoRng.ResetDelegates();
            DemoRng.SeedAction(1);
            DemoRng.PrintAction("fallback");
            DemoRng.WarnAction("fallback");

            var prints = new List<string>();
            var warnings = new List<string>();
            DemoRng.ConfigureRuntimeDefaults(prints.Add, warnings.Add);

            DemoRng.Initialize(42);
            DemoRng.Initialize(43);

            AssertInt(prints.Count).IsEqual(2);
            AssertString(prints[0]).IsEqual("[DemoRng] Initialized with seed 42");
            AssertString(prints[1]).IsEqual("[DemoRng] Initialized with seed 43");
            AssertInt(warnings.Count).IsEqual(1);
            AssertString(warnings[0]).IsEqual(
                "[DemoRng] Re-initialized without Reset() - previous RNG state discarded");

            DemoRng.Reset();
            DemoRng.ResetDelegates();
            DemoRng.Initialize(44);
            AssertInt(prints.Count).IsEqual(2);
            AssertInt(warnings.Count).IsEqual(1);
        }

        [TestCase]
        public void ConfigureRuntimeDefaults_DoesNotOverwriteExplicitCallbacks()
        {
            DemoRng.ResetDelegates();
            var explicitPrints = new List<string>();
            var explicitWarnings = new List<string>();
            var defaultPrints = new List<string>();
            var defaultWarnings = new List<string>();
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = explicitPrints.Add;
            DemoRng.WarnAction = explicitWarnings.Add;

            DemoRng.ConfigureRuntimeDefaults(defaultPrints.Add, defaultWarnings.Add);
            DemoRng.Initialize(100);
            DemoRng.Initialize(200);

            AssertInt(explicitPrints.Count).IsEqual(2);
            AssertInt(explicitWarnings.Count).IsEqual(1);
            AssertInt(defaultPrints.Count).IsEqual(0);
            AssertInt(defaultWarnings.Count).IsEqual(0);
        }
    }
}
