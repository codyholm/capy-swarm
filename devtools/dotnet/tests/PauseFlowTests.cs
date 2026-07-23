namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using CapySwarm.UI;

    /// <summary>
    /// Engine-free truth table for pause input, including screen ownership and nested-modal
    /// priority. No scene or runtime shell is needed to verify these decisions.
    /// </summary>
    [TestFixture]
    public sealed class PauseFlowTests
    {
        // ==================== CanOpen ====================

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

        [Test]
        public void CanOpen_RoundStartGateActive_ReturnsFalse()
        {
            Assert.IsFalse(PauseFlow.CanOpen(
                isOpen: false,
                isGameOver: false,
                isChoosingAbility: false,
                isRoundStartGateActive: true));
        }

        [Test]
        public void CanOpen_RoundStartGateInactive_PreservesOpenDecision()
        {
            Assert.IsTrue(PauseFlow.CanOpen(
                isOpen: false,
                isGameOver: false,
                isChoosingAbility: false,
                isRoundStartGateActive: false));
        }

        // ==================== CanClose ====================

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

        // ==================== DecideEscapeToggle ====================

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
                PauseFlow.DecideEscapeToggle(
                    isOpen: true,
                    isGameOver: false,
                    escapePressed: true,
                    isRoundStartGateActive: false));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_NotOpen_And_RoundLive_ReturnsOpen()
        {
            Assert.AreEqual(PauseToggleAction.Open,
                PauseFlow.DecideEscapeToggle(
                    isOpen: false,
                    isGameOver: false,
                    escapePressed: true,
                    isRoundStartGateActive: false));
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

        [Test]
        public void DecideEscapeToggle_Escape_And_RoundStartGateActive_And_NotOpen_ReturnsNone()
        {
            Assert.AreEqual(PauseToggleAction.None,
                PauseFlow.DecideEscapeToggle(
                    isOpen: false,
                    isGameOver: false,
                    escapePressed: true,
                    isChoosingAbility: false,
                    isRoundStartGateActive: true));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_RoundStartGateActive_And_Open_ReturnsNone()
        {
            Assert.AreEqual(PauseToggleAction.None,
                PauseFlow.DecideEscapeToggle(
                    isOpen: true,
                    isGameOver: false,
                    escapePressed: true,
                    isChoosingAbility: false,
                    isRoundStartGateActive: true));
        }

        [Test]
        public void DecideEscapeToggle_NoEscape_And_RoundStartGateActive_ReturnsNone()
        {
            Assert.AreEqual(PauseToggleAction.None,
                PauseFlow.DecideEscapeToggle(
                    isOpen: true,
                    isGameOver: false,
                    escapePressed: false,
                    isChoosingAbility: false,
                    isRoundStartGateActive: true,
                    isNestedModalOpen: true));
        }

        // ==================== DecideEscapeToggle: nested-modal dismissal ====================

        [Test]
        public void DecideEscapeToggle_Escape_And_NestedModalOpen_ReturnsCloseNestedModal_NotClose()
        {
            // The topmost modal owns Escape and must close before gameplay can resume.
            Assert.AreEqual(PauseToggleAction.CloseNestedModal,
                PauseFlow.DecideEscapeToggle(isOpen: true, isGameOver: false, escapePressed: true, isNestedModalOpen: true));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_NestedModalOpen_TakesPriorityEvenIfNotOpen()
        {
            // Input priority follows visible modal stacking even if callers report inconsistent state.
            Assert.AreEqual(PauseToggleAction.CloseNestedModal,
                PauseFlow.DecideEscapeToggle(isOpen: false, isGameOver: false, escapePressed: true, isNestedModalOpen: true));
        }

        [Test]
        public void DecideEscapeToggle_Escape_And_NestedModalOpen_TakesPriorityOverRoundStartGate()
        {
            Assert.AreEqual(PauseToggleAction.CloseNestedModal,
                PauseFlow.DecideEscapeToggle(
                    isOpen: true,
                    isGameOver: false,
                    escapePressed: true,
                    isChoosingAbility: false,
                    isRoundStartGateActive: true,
                    isNestedModalOpen: true));
        }
    }
}
