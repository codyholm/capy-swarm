using UnityEngine;
using UnityEngine.EventSystems;

namespace CapySwarm.UI
{
    /// <summary>
    /// Presents builder-authored focus chrome and asks the owning capped panel to reveal this
    /// control whenever uGUI selection enters it.
    /// </summary>
    [AddComponentMenu("Capy Swarm/UI/Scroll Focus Target")]
    public sealed class ScrollFocusTarget : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private CappedScrollPanel _owner;
        [SerializeField] private GameObject _focusIndicator;
        [SerializeField] private GlowPanel _glowPanel;
        [SerializeField] private bool _applyGlowStyles;
        [SerializeField] private GlowStyle _restStyle;
        [SerializeField] private GlowStyle _focusedStyle;

        private bool _isSelected;

        private void OnEnable()
        {
            _isSelected = false;
            SetIndicatorActive(false);
        }

        private void OnDisable()
        {
            if (_isSelected)
                ApplyRestStyle();

            _isSelected = false;
            SetIndicatorActive(false);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!isActiveAndEnabled)
                return;

            _isSelected = true;
            SetIndicatorActive(true);
            if (_applyGlowStyles && _glowPanel != null)
                _glowPanel.ApplyStyle(_focusedStyle);

            RectTransform target = transform as RectTransform;
            if (_owner != null && _owner.isActiveAndEnabled && target != null)
                _owner.EnsureVisible(target);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isSelected = false;
            SetIndicatorActive(false);
            ApplyRestStyle();
        }

        private void ApplyRestStyle()
        {
            if (_applyGlowStyles && _glowPanel != null)
                _glowPanel.ApplyStyle(_restStyle);
        }

        private void SetIndicatorActive(bool active)
        {
            if (_focusIndicator != null && _focusIndicator.activeSelf != active)
                _focusIndicator.SetActive(active);
        }
    }
}
