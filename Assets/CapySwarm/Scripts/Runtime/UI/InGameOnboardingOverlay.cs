using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.UI
{
    /// <summary>
    /// Presentation shell for the in-game onboarding tips. Eligibility and round-start ownership
    /// belong to <c>GameController</c>; manual callers may show this panel without claiming
    /// the gameplay gate. The panel decoration does not intercept touches, while the Got It button
    /// remains clickable and the unscaled deadline can dismiss guidance during a gameplay freeze.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InGameOnboardingOverlay : MonoBehaviour
    {
        private const float AutoDismissSeconds = 10f;

        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private TextMeshProUGUI _tip1Label;
        [SerializeField] private TextMeshProUGUI _tip2Label;
        [SerializeField] private TextMeshProUGUI _tip3Label;
        [SerializeField] private Button _gotItButton;

        private float _shownElapsedSeconds;

        /// <summary>Exposed for tests/glue: whether the panel is currently visible.</summary>
        public bool IsShown => _panelRoot != null && _panelRoot.activeInHierarchy;

        /// <summary>Raised once when a visible presentation is dismissed.</summary>
        public event System.Action Dismissed;

        private void Awake()
        {
            // The project's TMP atlas does not contain the corresponding emoji glyphs, so the tips
            // use text that renders consistently on every supported presentation path.
            if (_tip1Label != null) _tip1Label.text = "Eat green -> grow";
            if (_tip2Label != null) _tip2Label.text = "Bigger herd wins fights";
            if (_tip3Label != null) _tip3Label.text = "Avoid obstacles + bigger herds";

            if (_gotItButton != null) _gotItButton.onClick.AddListener(Dismiss);

            if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);

                // The full-screen decoration stays non-interactive; the button owns dismissal input.
                var panelImage = _panelRoot.GetComponent<Image>();
                if (panelImage != null) panelImage.raycastTarget = false;
            }
        }

        private void OnDestroy()
        {
            if (_gotItButton != null) _gotItButton.onClick.RemoveListener(Dismiss);
        }

        private void Update()
        {
            TickUnscaled(Time.unscaledDeltaTime);
        }

        public void TickUnscaled(float unscaledDeltaTime)
        {
            if (!IsShown)
                return;

            _shownElapsedSeconds += unscaledDeltaTime;
            if (OnboardingFlow.ShouldAutoDismiss(_shownElapsedSeconds, AutoDismissSeconds))
                Dismiss();
        }

        public bool Show()
        {
            if (!isActiveAndEnabled)
            {
                if (_panelRoot != null)
                    _panelRoot.SetActive(false);
                return false;
            }

            if (_panelRoot == null)
                return false;

            _shownElapsedSeconds = 0f;
            _panelRoot.SetActive(true);
            if (_panelRoot.activeInHierarchy)
                return true;

            _panelRoot.SetActive(false);
            return false;
        }

        public void Dismiss()
        {
            bool wasShown = IsShown;
            if (_panelRoot != null)
                _panelRoot.SetActive(false);
            if (wasShown)
                Dismissed?.Invoke();
        }
    }
}
