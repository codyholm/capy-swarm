using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using CapySwarm.Game;
using CapySwarm.Services;

namespace CapySwarm.UI
{
    /// <summary>Coordinates pause state, nested settings, resume, and return-to-menu navigation.</summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenu : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private GameController _controller;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;

        [Header("Settings Modal")]
        [SerializeField] private GameObject _settingsModalPrefab;

        public bool IsOpen { get; private set; }

        private GameObject _activeSettingsModal;

        private void Awake()
        {
            if (_resumeButton != null) _resumeButton.onClick.AddListener(OnResumeButtonPressed);
            if (_settingsButton != null) _settingsButton.onClick.AddListener(OnSettingsButtonPressed);
            if (_quitButton != null) _quitButton.onClick.AddListener(OnQuitPressed);
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_resumeButton != null) _resumeButton.onClick.RemoveListener(OnResumeButtonPressed);
            if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OnSettingsButtonPressed);
            if (_quitButton != null) _quitButton.onClick.RemoveListener(OnQuitPressed);
        }

        private void Update()
        {
            // While a scene transition is in flight (e.g. mid quit-fade), Escape
            // must not re-toggle the pause menu. OnQuitPressed never flips IsOpen false (Quit isn't
            // Close()), so an Escape press landing during the fade would call Open() again — which
            // re-asserts Time.timeScale=0 right as MainMenu is about to load, leaving the FRESHLY
            // LOADED MainMenu frozen at timeScale=0 with nothing there to ever reset it back.
            if (SceneTransition.Instance != null && SceneTransition.Instance.IsTransitioning)
                return;

            // The shell only translates the engine-free decision into panel and pause side effects.
            switch (PauseFlow.DecideEscapeToggle(
                isOpen: IsOpen,
                isGameOver: IsRoundOver(),
                escapePressed: EscapePressedThisFrame(),
                isChoosingAbility: IsChoosingAbility(),
                isRoundStartGateActive: IsRoundStartGateActive(),
                isNestedModalOpen: _activeSettingsModal != null))
            {
                case PauseToggleAction.Open: Open(); break;
                case PauseToggleAction.Close: Close(); break;
                case PauseToggleAction.CloseNestedModal: CloseActiveSettingsModal(); break;
            }
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            // Open is shared by Escape and the HUD button, so all screen owners are checked here.
            if (!PauseFlow.CanOpen(
                isOpen: IsOpen,
                isGameOver: IsRoundOver(),
                isChoosingAbility: IsChoosingAbility(),
                isRoundStartGateActive: IsRoundStartGateActive()))
                return;

            IsOpen = true;
            if (_panelRoot != null) _panelRoot.SetActive(true);
            _controller?.SetPaused(true);
        }

        public void Close()
        {
            // Close() is public and directly callable (e.g. from
            // the Resume button, or the shell's own Escape routing above) — a nested Settings modal
            // must be dismissed first rather than letting this fall through and resume gameplay while
            // the modal is still open on top of it. Mirrors DecideEscapeToggle's own priority ordering.
            if (_activeSettingsModal != null)
            {
                CloseActiveSettingsModal();
                return;
            }

            if (!PauseFlow.CanClose(IsOpen))
                return;

            IsOpen = false;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            _controller?.SetPaused(false);
        }

        /// <summary>Hides pause without resuming gameplay when another overlay takes ownership of
        /// the existing freeze. The new owner is responsible for its own eventual release.</summary>
        public void HideForOverlay()
        {
            if (!IsOpen)
                return;

            IsOpen = false;
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }

        private void OnResumeButtonPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            Close();
        }

        private void OnSettingsButtonPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);

            if (_activeSettingsModal != null || _settingsModalPrefab == null)
                return;

            // Instantiate under the root Canvas (appended last, per
            // MainMenuController/ArenaSelectController's _modalRoot convention — see class doc's
            // "SETTINGS" note) so the modal draws/raycasts on top of every HUD sibling, not just those
            // nested under this component's own transform. Falls back to this transform if no Canvas
            // ancestor exists (e.g. an EditMode test host with no scene/Canvas).
            Canvas canvas = GetComponentInParent<Canvas>();
            Transform modalParent = canvas != null ? canvas.transform : transform;

            _activeSettingsModal = Instantiate(_settingsModalPrefab, modalParent, false);
            var modal = _activeSettingsModal.GetComponent<SettingsModal>();
            if (modal != null)
                modal.Closed += OnSettingsModalClosed;
        }

        private void OnSettingsModalClosed()
        {
            _activeSettingsModal = null;
        }

        /// <summary>Dismisses the TOPMOST nested overlay — a <see cref="SettingsModal"/>-owned
        /// <see cref="TutorialOverlay"/> if one is open, otherwise Settings itself — one layer per
        /// call, without touching pause/timeScale. The shared side effect behind both
        /// <see cref="Close"/>'s modal-aware guard and <see cref="Update"/>'s
        /// <see cref="PauseToggleAction.CloseNestedModal"/> case. The same bug those two guards exist
        /// for recurs one level deeper once TutorialOverlay can stack on top of
        /// Settings: reaching straight for <c>modal.RequestClose()</c> while its own nested Tutorial
        /// is still open would destroy Settings out from under it, orphaning the Tutorial as a
        /// SIBLING that nothing is left to ever dismiss — see <see cref="SettingsModal.HasActiveNestedOverlay"/>'s
        /// doc for the full chain.</summary>
        private void CloseActiveSettingsModal()
        {
            if (_activeSettingsModal == null)
                return;

            var modal = _activeSettingsModal.GetComponent<SettingsModal>();
            if (modal != null)
            {
                if (modal.HasActiveNestedOverlay)
                {
                    // Peel the Tutorial off first — Settings itself stays open, untouched, on this call.
                    modal.CloseActiveNestedOverlay();
                    return;
                }

                // Routes through the modal's own close path so its Closed event still fires —
                // OnSettingsModalClosed clears _activeSettingsModal from that callback, exactly like
                // every other dismissal path (close button, background tap).
                modal.RequestClose();
            }
            else
            {
                // Defensive: no SettingsModal component to route a close request through — destroy
                // directly so the modal doesn't linger as an orphaned, still-interactive object.
                if (Application.isPlaying) Destroy(_activeSettingsModal);
                else DestroyImmediate(_activeSettingsModal);
                _activeSettingsModal = null;
            }
        }

        private void OnQuitPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);

            if (AudioManager.Instance != null) AudioManager.Instance.StopBackgroundMusic();

            // Real navigation to MainMenu.unity through SceneTransition's fade, matching
            // ResultsOverlay.OnHomePressed.
            //
            // Time.timeScale MUST stay 0 through the ENTIRE fade-out, not just up to
            // this call — HerdView.FixedUpdate has no paused guard of its own (it relies entirely on
            // timeScale=0 halting FixedUpdate's delta), so resetting to 1 here (before the fade even
            // starts) would let the herd/physics keep simulating live, visible or not, underneath a
            // fade the player thinks has already frozen the game. Reset happens INSIDE the load
            // callback, strictly AFTER the scene switch — the frozen game stays frozen for the whole
            // 0.2s fade-out, and only unfreezes once MainMenu is already the active scene.
            SceneTransition.EnsureInstance().TransitionTo(() =>
            {
                SceneManager.LoadScene(SceneNames.MainMenu);
                Time.timeScale = 1f;
            });
        }

        private bool IsRoundOver() => _controller?.Context?.State?.IsGameOver ?? false;

        /// <summary>The ability choice overlay owns the screen while a choice is open.</summary>
        private bool IsChoosingAbility() => _controller?.Abilities?.IsChoosingAbility ?? false;

        private bool IsRoundStartGateActive() => _controller?.IsRoundStartGateActive ?? false;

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
