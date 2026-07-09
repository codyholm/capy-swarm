using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.UI
{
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
        public bool IsShown => _panelRoot != null && _panelRoot.activeSelf;

        private void Awake()
        {
            if (_tip1Label != null) _tip1Label.text = "Eat green -> grow";
            if (_tip2Label != null) _tip2Label.text = "Bigger herd wins fights";
            if (_tip3Label != null) _tip3Label.text = "Avoid obstacles + bigger herds";

            if (_gotItButton != null) _gotItButton.onClick.AddListener(Dismiss);

            if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);

                // Defensive fallback alongside the GameSceneBuilder-authored
                // scene property: force this even if a future scene regen reintroduces the default.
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
            if (!IsShown) return;

            _shownElapsedSeconds += Time.unscaledDeltaTime;
            if (OnboardingFlow.ShouldAutoDismiss(_shownElapsedSeconds, AutoDismissSeconds))
                Dismiss();
        }

        public void Show()
        {
            _shownElapsedSeconds = 0f;
            if (_panelRoot != null) _panelRoot.SetActive(true);
        }

        public void Dismiss()
        {
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }
    }
}
