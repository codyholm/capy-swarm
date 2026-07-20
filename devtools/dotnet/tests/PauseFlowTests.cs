namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using CapySwarm.UI;

    [TestFixture]
    public sealed class PauseFlowTests
    {
        // ==================== CanOpen (the "not over results" + idempotency guard) ====================

        [Test]
        public void CanOpen_NotOpen_And_RoundLive_ReturnsTrue()
        {
            Assert.IsTrue(PauseFlow.CanOpen(isOpen: false, isGameOver: false));
        }

        [Test]
        public void CanOpen_AlreadyOpen_ReturnsFalse()
        {
            Assert.IsFalse(PauseFlow.CanOpen(isOpen: true, isGameOver: false));
        }

        [Test]
        public void CanOpen_RoundOver_ReturnsFalse()
        {
            // Pause must not open over the results screen — results owns the screen at game over.
            Assert.IsFalse(PauseFlow.CanOpen(isOpen: false, isGameOver: true));
        }

        [Test]
        public void CanOpen_AlreadyOpen_And_RoundOver_ReturnsFalse()
        {
            Assert.IsFalse(PauseFlow.CanOpen(isOpen: true, isGameOver: true));
        }

        [Test]
        public void CanOpen_ChoosingAbility_ReturnsFalse()
        {
            Assert.IsFalse(PauseFlow.CanOpen(isOpen: false, isGameOver: false, isChoosingAbility: true));
        }

        [Test]
        public void CanOpen_NotChoosingAbility_ReturnsTrue()
        {
            Assert.IsTrue(PauseFlow.CanOpen(isOpen: false, isGameOver: false, isChoosingAbility: false));
        }

        // ==================== CanClose (Resume is unconditional while open) ====================

        [Test]
        public void CanClose_IsOpen_ReturnsTrue()
        {
            Assert.IsTrue(PauseFlow.CanClose(isOpen: true));
        }

        [Test]
        public void CanClose_NotOpen_ReturnsFalse()
        {
            Assert.IsFalse(PauseFlow.CanClose(isOpen: false));
        }

        // ==================== DecideEscapeToggle (the Escape-key feel) ====================

        [Test]
        public void DecideEscapeToggle_NoEscapePress_ReturnsNone()
        {
            Assert.AreEqual(PauseToggleAction.None,
                PauseFlow.DecideEscapeToggle(isOpen: false, isGameOver: false, escapePressed: false));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_Open_ReturnsClose()
        {
            Assert.AreEqual(PauseToggleAction.Close,
                PauseFlow.DecideEscapeToggle(isOpen: true, isGameOver: false, escapePressed: true));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_NotOpen_And_RoundLive_ReturnsOpen()
        {
            Assert.AreEqual(PauseToggleAction.Open,
                PauseFlow.DecideEscapeToggle(isOpen: false, isGameOver: false, escapePressed: true));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_NotOpen_And_RoundOver_ReturnsNone()
        {
            // Escape must NOT open pause over the results screen — suppressed at game over.
            Assert.AreEqual(PauseToggleAction.None,
                PauseFlow.DecideEscapeToggle(isOpen: false, isGameOver: true, escapePressed: true));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_Open_And_RoundOver_ReturnsClose()
        {
            // Escape-while-open always closes (Resume), even if the round ended — defensive: a paused
            // round cannot end (FixedUpdate early-returns while paused), but the contract is defined.
            Assert.AreEqual(PauseToggleAction.Close,
                PauseFlow.DecideEscapeToggle(isOpen: true, isGameOver: true, escapePressed: true));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_ChoosingAbility_ReturnsNone()
        {
            Assert.AreEqual(PauseToggleAction.None,
                PauseFlow.DecideEscapeToggle(isOpen: false, isGameOver: false, escapePressed: true, isChoosingAbility: true));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_NotChoosingAbility_ReturnsOpen()
        {
            Assert.AreEqual(PauseToggleAction.Open,
                PauseFlow.DecideEscapeToggle(isOpen: false, isGameOver: false, escapePressed: true, isChoosingAbility: false));
        }

        // ==================== DecideEscapeToggle: nested-modal dismissal ====================

        [Test]
        public void DecideEscapeToggle_Escape_And_NestedModalOpen_ReturnsCloseNestedModal_NotClose()
        {
            // The bug this pins: Escape while the Settings modal is open on top of pause must dismiss
            // the modal first, never fall through to Close (which would resume gameplay behind a
            // still-open, still-interactive modal).
            Assert.AreEqual(PauseToggleAction.CloseNestedModal,
                PauseFlow.DecideEscapeToggle(isOpen: true, isGameOver: false, escapePressed: true, isNestedModalOpen: true));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_NestedModalOpen_TakesPriorityEvenIfNotOpen()
        {
            // Structurally unreachable in practice (a nested modal cannot exist while pause itself is
            // closed) but the priority ordering is defined for safety, mirroring this class's existing
            // "unreachable but defined" convention (see the RoundOver case above).
            Assert.AreEqual(PauseToggleAction.CloseNestedModal,
                PauseFlow.DecideEscapeToggle(isOpen: false, isGameOver: false, escapePressed: true, isNestedModalOpen: true));
        }
    }
}
