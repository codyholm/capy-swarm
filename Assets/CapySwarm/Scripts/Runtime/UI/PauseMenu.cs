using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using CapySwarm.Game;
using CapySwarm.Services;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class PauseMenu : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private GameController _controller;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private TextMeshProUGUI _quitStatusText;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            if (_resumeButton != null) _resumeButton.onClick.AddListener(OnResumeButtonPressed);
            if (_quitButton != null) _quitButton.onClick.AddListener(OnQuitPressed);
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_resumeButton != null) _resumeButton.onClick.RemoveListener(OnResumeButtonPressed);
            if (_quitButton != null) _quitButton.onClick.RemoveListener(OnQuitPressed);
        }

        private void Update()
        {
            // The Escape decision is pure (PauseFlow.DecideEscapeToggle) so it is EditMode-testable
            // without a Keyboard.current — see PauseFlowTests. The shell only translates the decision
            // into the Open/Close side effects (panel + Time.timeScale).
            switch (PauseFlow.DecideEscapeToggle(IsOpen, IsRoundOver(), EscapePressedThisFrame(), IsChoosingAbility()))
            {
                case PauseToggleAction.Open: Open(); break;
                case PauseToggleAction.Close: Close(); break;
            }
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (!PauseFlow.CanOpen(IsOpen, IsRoundOver(), IsChoosingAbility()))
                return;

            IsOpen = true;
            if (_panelRoot != null) _panelRoot.SetActive(true);
            _controller?.SetPaused(true);
        }

        public void Close()
        {
            if (!PauseFlow.CanClose(IsOpen))
                return;

            IsOpen = false;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            _controller?.SetPaused(false);
        }

        public void HideForOverlay()
        {
            if (!IsOpen)
                return;

            IsOpen = false;
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }

        private void OnResumeButtonPressed()
        {
            AudioManager.Instance?.PlaySFX(SFX.ButtonClick);
            Close();
        }

        private void OnQuitPressed()
        {
            AudioManager.Instance?.PlaySFX(SFX.ButtonClick);

            AudioManager.Instance?.StopBackgroundMusic();

            Debug.Log("[PauseMenu] Quit → Main Menu is not wired until the earlier menu screens land (stub).");
            if (_quitStatusText != null)
                _quitStatusText.text = "Quit is not available in this build yet.";
        }

        private bool IsRoundOver() => _controller?.Context?.State?.IsGameOver ?? false;

        private bool IsChoosingAbility() => _controller?.Abilities?.IsChoosingAbility ?? false;

        private static bool EscapePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
#else
            return false;
#endif
        }
    }
}
