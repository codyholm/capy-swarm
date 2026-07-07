namespace CapySwarm.Tests
{
    using CapySwarm.Types;
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class DemoLabVisibilityTests
    {
        [TestCase]
        public void NormalEndlessArena_DoesNotShowDemoLab()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                ArenaId = ArenaId.Mall,
            };

            AssertThat(DemoLabVisibility.ShouldShow(state, demoModeEnabled: false, demoHideUi: false)).IsFalse();
        }

        [TestCase]
        public void SpriteShowcaseEndless_ShowsDemoLab()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                ArenaId = ArenaId.SpriteShowcase,
            };

            AssertThat(DemoLabVisibility.ShouldShow(state, demoModeEnabled: false, demoHideUi: false)).IsTrue();
        }

        [TestCase]
        public void DemoModeEndless_ShowsDemoLab()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                ArenaId = ArenaId.Mall,
            };

            AssertThat(DemoLabVisibility.ShouldShow(state, demoModeEnabled: true, demoHideUi: false)).IsTrue();
        }

        [TestCase]
        public void DemoHideUi_HidesDemoLab()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                ArenaId = ArenaId.SpriteShowcase,
            };

            AssertThat(DemoLabVisibility.ShouldShow(state, demoModeEnabled: true, demoHideUi: true)).IsFalse();
        }

        [TestCase]
        public void ArcadeMode_DoesNotShowDemoLab()
        {
            var state = new RoundState
            {
                Mode = GameMode.Arcade,
                ArenaId = ArenaId.SpriteShowcase,
            };

            AssertThat(DemoLabVisibility.ShouldShow(state, demoModeEnabled: true, demoHideUi: false)).IsFalse();
        }
    }
}
