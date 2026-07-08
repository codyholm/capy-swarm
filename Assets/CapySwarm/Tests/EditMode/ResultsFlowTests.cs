namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using CapySwarm.UI;

    /// <summary>
    /// <see cref="ResultsOverlay"/>. Mirrors the <see cref="VirtualJoystickMathTests"/> precedent: no
    /// Canvas/Button/GameController is needed to verify the Play Again → restart + hide and the
    /// round-ended → show + score decisions (mapping 04 §3 "Results/Play Again"). The actual
    /// decision it delegates to is locked here.
    /// </summary>
    [TestFixture]
    public sealed class ResultsFlowTests
    {
        // ==================== OnPlayAgain (the restart-action decision) ====================

        [Test]
        public void OnPlayAgain_HidesPanel()
        {
            var action = ResultsFlow.OnPlayAgain();
            Assert.IsTrue(action.HidePanel, "Play Again must hide the results panel so the fresh round shows.");
        }

        [Test]
        public void OnPlayAgain_RequestsRestart()
        {
            var action = ResultsFlow.OnPlayAgain();
            Assert.IsTrue(action.RequestRestart,
                "Play Again must request GameController.RestartRound().");
        }

        // ==================== OnRoundEnded (the show-with-score decision) ====================

        [Test]
        public void OnRoundEnded_ShowsPanel()
        {
            var action = ResultsFlow.OnRoundEnded(finalScore: 1234);
            Assert.IsTrue(action.ShowPanel, "A round-ended signal must show the results panel.");
        }

        [Test]
        public void OnRoundEnded_ScoreIsPassedThrough()
        {
            var action = ResultsFlow.OnRoundEnded(finalScore: 1234);
            Assert.AreEqual(1234, action.Score);
        }

        [Test]
        public void OnRoundEnded_ZeroScore_IsPreserved()
        {
            var action = ResultsFlow.OnRoundEnded(finalScore: 0);
            Assert.AreEqual(0, action.Score);
        }

        [Test]
        public void OnRoundEnded_NegativeScore_IsPreserved()
        {
            var action = ResultsFlow.OnRoundEnded(finalScore: -50);
            Assert.AreEqual(-50, action.Score);
        }
    }
}
