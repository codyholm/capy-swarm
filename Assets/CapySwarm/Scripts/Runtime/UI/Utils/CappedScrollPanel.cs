using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CapySwarm.UI
{
    /// <summary>
    /// Sizes a glow-backed menu panel inside its safe region and owns keyboard/gamepad selection
    /// while that panel is active. Layout and focus corrections run only in response to lifecycle,
    /// dimension, and selection events.
    /// </summary>
    [AddComponentMenu("Capy Swarm/UI/Capped Scroll Panel")]
    public sealed class CappedScrollPanel : MonoBehaviour
    {
        [SerializeField] private RectTransform _safeRegion;
        [SerializeField] private GlowPanel _panel;
        [SerializeField] private RectTransform _panelContent;
        [SerializeField] private ScrollRect _scrollRect;
        [SerializeField] private RectTransform _scrollContent;
        [SerializeField] private LayoutElement _viewportLayout;
        [SerializeField] private Selectable _initialSelection;
        [SerializeField] private Graphic _overflowHint;
        [SerializeField] private float _surfaceMaxWidth = MenuSurfaceLayout.SettingsMaxWidth;

        private bool _isRefreshing;
        private bool _hasAppliedLayout;
        private bool _isOverflowing;
        private GameObject _priorSelection;
        private Coroutine _deferredInitialSelection;

        internal readonly struct LayoutMetrics
        {
            internal LayoutMetrics(float panelWidth, float panelHeight, float viewportHeight, bool overflows)
            {
                PanelWidth = panelWidth;
                PanelHeight = panelHeight;
                ViewportHeight = viewportHeight;
                Overflows = overflows;
            }

            internal float PanelWidth { get; }
            internal float PanelHeight { get; }
            internal float ViewportHeight { get; }
            internal bool Overflows { get; }
        }

        private void OnEnable()
        {
            EventSystem eventSystem = EventSystem.current;
            _priorSelection = eventSystem != null ? eventSystem.currentSelectedGameObject : null;

            RefreshLayout();

            if (eventSystem != null && IsSelectionAvailable(_initialSelection))
                eventSystem.SetSelectedGameObject(_initialSelection.gameObject);

            // Prefab activation and the originating click can finish selection processing after
            // OnEnable. Reassert once on the next frame without polling or recapturing prior focus.
            if (Application.isPlaying)
                _deferredInitialSelection = StartCoroutine(ReassertInitialSelectionAfterActivation());
        }

        private void OnDisable()
        {
            if (_deferredInitialSelection != null)
            {
                StopCoroutine(_deferredInitialSelection);
                _deferredInitialSelection = null;
            }

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && OwnsSelection(eventSystem.currentSelectedGameObject))
            {
                eventSystem.SetSelectedGameObject(IsGameObjectActive(_priorSelection)
                    ? _priorSelection
                    : null);
            }

            _priorSelection = null;
        }

        private IEnumerator ReassertInitialSelectionAfterActivation()
        {
            yield return null;
            _deferredInitialSelection = null;

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null || !IsSelectionAvailable(_initialSelection))
                yield break;

            GameObject selected = eventSystem.currentSelectedGameObject;
            if (selected == null || selected == _priorSelection || selected == _initialSelection.gameObject)
                eventSystem.SetSelectedGameObject(_initialSelection.gameObject);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!isActiveAndEnabled || _isRefreshing)
                return;

            RefreshLayout();

            // Responsive reflow preserves the normalized position, but a changed viewport can clip
            // the selected edge item at that same position. Reapply the focus visibility contract.
            EventSystem eventSystem = EventSystem.current;
            GameObject selectedObject = eventSystem != null
                ? eventSystem.currentSelectedGameObject
                : null;
            RectTransform selected = selectedObject != null
                ? selectedObject.transform as RectTransform
                : null;
            if (selected != null && _scrollContent != null &&
                selected != _scrollContent && selected.IsChildOf(_scrollContent))
            {
                EnsureVisible(selected);
            }
        }

        /// <summary>Keeps a selected descendant of this panel's scroll content inside the viewport.</summary>
        public void EnsureVisible(RectTransform target)
        {
            if (target == null || _scrollContent == null ||
                target == _scrollContent || !target.IsChildOf(_scrollContent))
            {
                return;
            }

            RefreshLayout();
            if (!_isOverflowing || _scrollRect == null)
                return;

            RectTransform viewport = GetViewport();
            if (viewport == null)
                return;

            LayoutRebuilder.ForceRebuildLayoutImmediate(_scrollContent);
            Bounds targetBounds = CalculateOwnRectBounds(viewport, target);
            Bounds viewportBounds = CalculateOwnRectBounds(viewport, viewport);
            Bounds contentBounds = CalculateOwnRectBounds(viewport, _scrollContent);

            if (TryCalculateNormalizedPosition(
                    targetBounds,
                    viewportBounds,
                    contentBounds.size.y,
                    MenuSurfaceLayout.FocusRevealMargin,
                    _scrollRect.verticalNormalizedPosition,
                    out float position))
            {
                _scrollRect.verticalNormalizedPosition = position;
            }
        }

        /// <summary>Returns only <paramref name="target"/>'s authored rect, excluding child focus
        /// chrome whose outward extent is already covered by <see cref="MenuSurfaceLayout.FocusRevealMargin"/>.</summary>
        internal static Bounds CalculateOwnRectBounds(RectTransform relativeTo, RectTransform target)
        {
            if (relativeTo == null || target == null)
                return default;

            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Bounds bounds = new Bounds(relativeTo.InverseTransformPoint(corners[0]), Vector3.zero);
            for (int i = 1; i < corners.Length; i++)
                bounds.Encapsulate(relativeTo.InverseTransformPoint(corners[i]));
            return bounds;
        }

        internal static LayoutMetrics CalculateLayout(
            float safeWidth,
            float safeHeight,
            float surfaceMaxWidth,
            float preferredScrollHeight,
            float fixedChromeHeight,
            Vector2 glowBleed,
            float edgeMargin,
            float minimumViewportHeight)
        {
            safeWidth = NonNegativeFinite(safeWidth);
            safeHeight = NonNegativeFinite(safeHeight);
            surfaceMaxWidth = NonNegativeFinite(surfaceMaxWidth);
            preferredScrollHeight = NonNegativeFinite(preferredScrollHeight);
            fixedChromeHeight = NonNegativeFinite(fixedChromeHeight);
            float bleedHeight = NonNegativeFinite(glowBleed.y) * 2f;
            edgeMargin = NonNegativeFinite(edgeMargin);
            minimumViewportHeight = NonNegativeFinite(minimumViewportHeight);

            float availableWidth = Mathf.Max(0f, safeWidth - edgeMargin * 2f);
            float availableHeight = Mathf.Max(0f, safeHeight - edgeMargin * 2f);
            float desiredHeight = preferredScrollHeight + fixedChromeHeight + bleedHeight;
            float panelWidth = Mathf.Min(surfaceMaxWidth, availableWidth);
            float panelHeight = Mathf.Min(desiredHeight, availableHeight);
            float remainingViewportHeight = Mathf.Max(0f, panelHeight - fixedChromeHeight - bleedHeight);
            float viewportHeight = Mathf.Max(minimumViewportHeight, remainingViewportHeight);
            bool overflows = preferredScrollHeight > viewportHeight;

            return new LayoutMetrics(panelWidth, panelHeight, viewportHeight, overflows);
        }

        internal static bool TryCalculateNormalizedPosition(
            Bounds targetBounds,
            Bounds viewportBounds,
            float contentHeight,
            float revealMargin,
            float currentPosition,
            out float newPosition)
        {
            newPosition = Mathf.Clamp01(FiniteOrZero(currentPosition));
            contentHeight = NonNegativeFinite(contentHeight);
            revealMargin = NonNegativeFinite(revealMargin);
            float viewportHeight = NonNegativeFinite(viewportBounds.size.y);
            float overflowHeight = contentHeight - viewportHeight;

            if (overflowHeight <= 0f || viewportHeight <= 0f ||
                !IsFinite(targetBounds.min.y) || !IsFinite(targetBounds.max.y) ||
                !IsFinite(viewportBounds.min.y) || !IsFinite(viewportBounds.max.y))
            {
                return false;
            }

            float visibleTop = viewportBounds.max.y - revealMargin;
            float visibleBottom = viewportBounds.min.y + revealMargin;

            if (targetBounds.max.y > visibleTop)
            {
                float hiddenHeight = targetBounds.max.y - visibleTop;
                float adjusted = Mathf.Clamp01(newPosition + hiddenHeight / overflowHeight);
                if (!Mathf.Approximately(adjusted, newPosition))
                {
                    newPosition = adjusted;
                    return true;
                }
            }
            else if (targetBounds.min.y < visibleBottom)
            {
                float hiddenHeight = visibleBottom - targetBounds.min.y;
                float adjusted = Mathf.Clamp01(newPosition - hiddenHeight / overflowHeight);
                if (!Mathf.Approximately(adjusted, newPosition))
                {
                    newPosition = adjusted;
                    return true;
                }
            }

            return false;
        }

        private void RefreshLayout()
        {
            if (_isRefreshing || !HasLayoutReferences())
                return;

            _isRefreshing = true;
            try
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_scrollContent);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_panelContent);

                RectTransform viewport = GetViewport();
                float preferredScrollHeight = LayoutUtility.GetPreferredHeight(_scrollContent);
                float viewportContribution = LayoutUtility.GetPreferredHeight(viewport);
                float fixedChromeHeight = Mathf.Max(
                    0f,
                    LayoutUtility.GetPreferredHeight(_panelContent) - viewportContribution);
                Vector2 glowBleed = GlowPanel.ComputeBleedPadding(_panel.CurrentStyle);
                ThemePalette palette = ThemePalette.Load();
                if (palette == null)
                    return;

                LayoutMetrics metrics = CalculateLayout(
                    _safeRegion.rect.width,
                    _safeRegion.rect.height,
                    _surfaceMaxWidth,
                    preferredScrollHeight,
                    fixedChromeHeight,
                    glowBleed,
                    MenuSurfaceLayout.SafeEdgeMargin,
                    palette.MinTouchTargetPx);

                float previousScrollPosition = _scrollRect.verticalNormalizedPosition;
                bool preserveScrollPosition = _hasAppliedLayout && _isOverflowing && metrics.Overflows;
                RectTransform panelRect = (RectTransform)_panel.transform;
                SetRectSize(panelRect, RectTransform.Axis.Horizontal, metrics.PanelWidth);
                SetRectSize(panelRect, RectTransform.Axis.Vertical, metrics.PanelHeight);
                SetLayoutHeight(_viewportLayout, metrics.ViewportHeight);

                if (_scrollRect.vertical != metrics.Overflows)
                    _scrollRect.vertical = metrics.Overflows;
                // Toggling the component instead of its GameObject leaves the hint row's height
                // reserved in either state, so revealing it cannot invalidate the fixedChromeHeight
                // this same pass already measured to decide Overflows.
                if (_overflowHint != null && _overflowHint.enabled != metrics.Overflows)
                    _overflowHint.enabled = metrics.Overflows;
                LayoutRebuilder.ForceRebuildLayoutImmediate(_panelContent);
                if (preserveScrollPosition)
                {
                    SetScrollPosition(_scrollRect, previousScrollPosition);
                }
                else if (!metrics.Overflows && (!_hasAppliedLayout || _isOverflowing))
                {
                    SetScrollPosition(_scrollRect, 1f);
                }

                _isOverflowing = metrics.Overflows;
                _hasAppliedLayout = true;
            }
            finally
            {
                _isRefreshing = false;
            }
        }

        private bool HasLayoutReferences()
        {
            return _safeRegion != null && _panel != null && _panelContent != null &&
                   _scrollRect != null && _scrollContent != null && _viewportLayout != null &&
                   GetViewport() != null;
        }

        private RectTransform GetViewport()
        {
            if (_scrollRect != null && _scrollRect.viewport != null)
                return _scrollRect.viewport;
            return _viewportLayout != null ? _viewportLayout.transform as RectTransform : null;
        }

        private bool OwnsSelection(GameObject selected)
        {
            if (selected == null || _panel == null)
                return false;
            Transform panelTransform = _panel.transform;
            return selected.transform == panelTransform || selected.transform.IsChildOf(panelTransform);
        }

        private static bool IsSelectionAvailable(Selectable selectable)
        {
            return selectable != null && selectable.isActiveAndEnabled && selectable.IsInteractable();
        }

        private static bool IsGameObjectActive(GameObject gameObject)
        {
            return gameObject != null && gameObject.activeInHierarchy;
        }

        private static void SetRectSize(RectTransform rectTransform, RectTransform.Axis axis, float value)
        {
            float current = axis == RectTransform.Axis.Horizontal
                ? rectTransform.rect.width
                : rectTransform.rect.height;
            if (!Mathf.Approximately(current, value))
                rectTransform.SetSizeWithCurrentAnchors(axis, value);
        }

        private static void SetLayoutHeight(LayoutElement layoutElement, float value)
        {
            if (!Mathf.Approximately(layoutElement.minHeight, value))
                layoutElement.minHeight = value;
            if (!Mathf.Approximately(layoutElement.preferredHeight, value))
                layoutElement.preferredHeight = value;
            if (!Mathf.Approximately(layoutElement.flexibleHeight, 0f))
                layoutElement.flexibleHeight = 0f;
        }

        private static void SetScrollPosition(ScrollRect scrollRect, float value)
        {
            value = Mathf.Clamp01(FiniteOrZero(value));
            if (!Mathf.Approximately(scrollRect.verticalNormalizedPosition, value))
                scrollRect.verticalNormalizedPosition = value;
        }

        private static float NonNegativeFinite(float value)
        {
            return Mathf.Max(0f, FiniteOrZero(value));
        }

        private static float FiniteOrZero(float value)
        {
            return IsFinite(value) ? value : 0f;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
