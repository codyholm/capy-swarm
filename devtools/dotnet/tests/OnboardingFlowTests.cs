namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using CapySwarm.UI;

    /// <summary>
    /// <see cref="ResultsFlowTests"/>/<see cref="VirtualJoystickMathTests"/> precedent: no
    /// Canvas/Button/GameController needed to verify the show/skip decision.
    /// </summary>
    [TestFixture]
    public sealed class OnboardingFlowTests
    {
        [Test]
        public void ShouldShow_NothingBlocking_ReturnsTrue()
        {
            Assert.IsTrue(OnboardingFlow.ShouldShow(demoModeEnabled: false, demoHideUi: false, hasSeenOnboarding: false));
        }

        [Test]
        public void ShouldShow_DemoModeEnabled_ReturnsFalse()
        {
            Assert.IsFalse(OnboardingFlow.ShouldShow(demoModeEnabled: true, demoHideUi: false, hasSeenOnboarding: false));
        }

        [Test]
        public void ShouldShow_DemoHideUi_ReturnsFalse()
        {
            Assert.IsFalse(OnboardingFlow.ShouldShow(demoModeEnabled: false, demoHideUi: true, hasSeenOnboarding: false));
        }

        [Test]
        public void ShouldShow_AlreadySeen_ReturnsFalse()
        {
            Assert.IsFalse(OnboardingFlow.ShouldShow(demoModeEnabled: false, demoHideUi: false, hasSeenOnboarding: true));
        }

        [Test]
        public void ShouldShow_AllBlockersActive_ReturnsFalse()
        {
            Assert.IsFalse(OnboardingFlow.ShouldShow(demoModeEnabled: true, demoHideUi: true, hasSeenOnboarding: true));
        }


        [Test]
        public void ShouldAutoDismiss_BeforeDuration_ReturnsFalse()
        {
            Assert.IsFalse(OnboardingFlow.ShouldAutoDismiss(elapsedSeconds: 9.9f, durationSeconds: 10f));
        }

        [Test]
        public void ShouldAutoDismiss_AtDuration_ReturnsTrue()
        {
            Assert.IsTrue(OnboardingFlow.ShouldAutoDismiss(elapsedSeconds: 10f, durationSeconds: 10f));
        }

        [Test]
        public void ShouldAutoDismiss_PastDuration_ReturnsTrue()
        {
            Assert.IsTrue(OnboardingFlow.ShouldAutoDismiss(elapsedSeconds: 15f, durationSeconds: 10f));
        }

        [Test]
        public void ShouldAutoDismiss_AtStart_ReturnsFalse()
        {
            Assert.IsFalse(OnboardingFlow.ShouldAutoDismiss(elapsedSeconds: 0f, durationSeconds: 10f));
        }
    }
}
