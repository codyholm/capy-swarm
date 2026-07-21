using NUnit.Framework;
using CapySwarm.UI;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Pure decision coverage for <see cref="AbilityChoiceFlow"/>, the engine-free seam
    /// behind <see cref="AbilityChoiceOverlayController"/>'s entrance stagger and auto-pick countdown
    /// (mirrors the PauseFlow/ResultsFlow precedent: EditMode-testable without a Canvas/Button).
    /// </summary>
    [TestFixture]
    public sealed class AbilityChoiceFlowTests
    {
        [Test]
        public void AutoPickIndex_IsAlwaysZero_DeterministicForSeededHarnessRuns()
        {
            Assert.AreEqual(0, AbilityChoiceFlow.AutoPickIndex);
        }

        [TestCase(0f, 20f, false)]
        [TestCase(19.99f, 20f, false)]
        [TestCase(20f, 20f, true)]
        [TestCase(25f, 20f, true)]
        public void ShouldAutoPick_FiresAtOrPastTheUnscaledDeadline(float elapsedUnscaledSeconds, float autoPickSeconds, bool expected)
        {
            Assert.AreEqual(expected, AbilityChoiceFlow.ShouldAutoPick(elapsedUnscaledSeconds, autoPickSeconds));
        }

        [TestCase(0, 0f, 0.05f, true)]    // the first card always reveals immediately
        [TestCase(1, 0.04f, 0.05f, false)]
        [TestCase(1, 0.05f, 0.05f, true)]
        [TestCase(2, 0.09f, 0.05f, false)]
        [TestCase(2, 0.10f, 0.05f, true)]
        public void IsCardRevealed_MatchesTheStaggerSchedule(int cardIndex, float elapsedUnscaledSeconds, float staggerSeconds, bool expected)
        {
            Assert.AreEqual(expected, AbilityChoiceFlow.IsCardRevealed(cardIndex, elapsedUnscaledSeconds, staggerSeconds));
        }

        // ==================== demo/headless fast auto-pick ====================

        [Test]
        public void GetAutoPickSeconds_DemoMode_ThresholdOpened_IsZero()
        {
            Assert.AreEqual(AbilityChoiceFlow.DemoAutoPickSeconds,
                AbilityChoiceFlow.GetAutoPickSeconds(isDemoMode: true, openedInteractively: false, interactiveAutoPickSeconds: 20f));
        }

        [Test]
        public void GetAutoPickSeconds_InteractiveMode_ReturnsTheRealDeadlineUnchanged()
        {
            Assert.AreEqual(20f,
                AbilityChoiceFlow.GetAutoPickSeconds(isDemoMode: false, openedInteractively: false, interactiveAutoPickSeconds: 20f));
        }

        [Test]
        public void GetAutoPickSeconds_DemoMode_ThresholdOpened_FiresOnTheVeryNextTick()
        {
            // "Immediate/1-frame", not a real 20-second wait: with a 0-second deadline, ShouldAutoPick
            // is already true at elapsed=0 — but AutoPick only ever gets a chance to fire from
            // AbilityChoiceOverlayController.TickUnscaled, which is driven by Update() and always adds
            // AT LEAST one frame's unscaled delta before checking (ShowChoices resets _elapsedUnscaled to
            // 0 but does not itself call TickUnscaled) — so in practice this resolves on the very NEXT
            // Update() tick after the overlay opens, not synchronously within ShowChoices, while still
            // being satisfied mathematically at elapsed=0 (a 0-second deadline has no "too early" window).
            float autoPickSeconds = AbilityChoiceFlow.GetAutoPickSeconds(isDemoMode: true, openedInteractively: false, interactiveAutoPickSeconds: 20f);
            Assert.IsTrue(AbilityChoiceFlow.ShouldAutoPick(elapsedUnscaledSeconds: 0f, autoPickSeconds),
                "a 0-second demo deadline is satisfied even at elapsed=0 — there is no 'too early' window.");
            Assert.IsTrue(AbilityChoiceFlow.ShouldAutoPick(elapsedUnscaledSeconds: 0.0001f, autoPickSeconds),
                "must also fire once any unscaled time has elapsed.");
        }

        // ==================== adversarial-review SHOULD-FIX 5: DemoLab-opened overlay exemption ====================

        [Test]
        public void GetAutoPickSeconds_DemoMode_OpenedInteractively_UsesTheRealDeadline()
        {
            Assert.AreEqual(20f,
                AbilityChoiceFlow.GetAutoPickSeconds(isDemoMode: true, openedInteractively: true, interactiveAutoPickSeconds: 20f));
        }

        [Test]
        public void GetAutoPickSeconds_InteractiveMode_OpenedInteractively_UsesTheRealDeadlineToo()
        {
            // Outside demo mode, openedInteractively is a no-op either way — both paths already use
            // the real deadline.
            Assert.AreEqual(20f,
                AbilityChoiceFlow.GetAutoPickSeconds(isDemoMode: false, openedInteractively: true, interactiveAutoPickSeconds: 20f));
        }

        [Test]
        public void GetAutoPickSeconds_DemoMode_OpenedInteractively_DoesNotFireOnTheFirstTick()
        {
            float autoPickSeconds = AbilityChoiceFlow.GetAutoPickSeconds(isDemoMode: true, openedInteractively: true, interactiveAutoPickSeconds: 20f);
            Assert.IsFalse(AbilityChoiceFlow.ShouldAutoPick(elapsedUnscaledSeconds: 0.1f, autoPickSeconds),
                "a DemoLab-opened overlay must give the dev the full interactive window, not the demo fast-path.");
        }
    }
}
