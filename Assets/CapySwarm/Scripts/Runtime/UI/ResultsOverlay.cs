using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class ResultsOverlay : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private GameController _controller;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private TextMeshProUGUI _scoreText;
        [SerializeField] private Button _playAgainButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private TextMeshProUGUI _quitStatusText;

        private void Awake()
        {
            if (_playAgainButton != null) _playAgainButton.onClick.AddListener(OnPlayAgainPressed);
            if (_quitButton != null) _quitButton.onClick.AddListener(OnQuitPressed);
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (_controller != null)
                _controller.RoundEnded += OnRoundEnded;
        }

        private void OnDisable()
        {
            if (_controller != null)
                _controller.RoundEnded -= OnRoundEnded;
        }

        private void OnDestroy()
        {
            if (_playAgainButton != null) _playAgainButton.onClick.RemoveListener(OnPlayAgainPressed);
            if (_quitButton != null) _quitButton.onClick.RemoveListener(OnQuitPressed);
        }

        private void OnRoundEnded(RoundState state)
        {
            // The "show panel + display score" decision is pure (ResultsFlow.OnRoundEnded) so it is
            // EditMode-testable without a live TMP_Text/panel — see ResultsFlowTests.
            var action = ResultsFlow.OnRoundEnded(state?.FinalScore ?? 0);
            if (!action.ShowPanel)
                return;

            if (_scoreText != null)
                _scoreText.text = $"Score: {action.Score}";

            if (_panelRoot != null)
                _panelRoot.SetActive(true);
        }

        private void OnPlayAgainPressed()
        {
            // The "hide panel + request restart" decision is pure (ResultsFlow.OnPlayAgain) so the
            // restart-action contract is EditMode-testable without a live Button/GameController — see
            // ResultsFlowTests. The shell only translates it into the side effects (panel + RestartRound).
            var action = ResultsFlow.OnPlayAgain();
            if (action.HidePanel && _panelRoot != null)
                _panelRoot.SetActive(false);

            if (action.RequestRestart)
                _controller?.RestartRound();
        }

        private void OnQuitPressed()
        {
            Debug.Log("[ResultsOverlay] Quit → Main Menu is not wired until the earlier menu screens land (stub).");
            if (_quitStatusText != null)
                _quitStatusText.text = "Quit is not available in this build yet.";
        }
    }
}
