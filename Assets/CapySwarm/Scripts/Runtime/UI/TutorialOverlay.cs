using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CapySwarm.Services;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class TutorialOverlay : MonoBehaviour
    {
        private static readonly Color ActiveDotColor = Color.white;
        private static readonly Color InactiveDotColor = new Color(1f, 1f, 1f, 0.35f);

        [Header("Wiring")]
        [SerializeField] private GameObject[] _pages;
        [SerializeField] private Image[] _dots;
        [SerializeField] private Button _prevButton;
        [SerializeField] private Button _nextButton;
        [SerializeField] private Button _closeButton;

        public event Action Closed;

        public int CurrentPage => _currentPage;
        public int PageCount => _pages?.Length ?? 0;

        private int _currentPage;
        private GameObject _priorSelection;
        private Coroutine _deferredInitialSelection;

        private void Awake()
        {
            if (_prevButton != null) _prevButton.onClick.AddListener(OnPrevPressed);
            if (_nextButton != null) _nextButton.onClick.AddListener(OnNextPressed);
            if (_closeButton != null) _closeButton.onClick.AddListener(OnClosePressed);

            UpdatePageVisibility();
        }

        private void OnEnable()
        {
            EventSystem eventSystem = EventSystem.current;
            _priorSelection = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            SelectPreferredControl(eventSystem, replaceUnavailableOwnedSelection: true);

            // The click that instantiated this sibling overlay can finish selection processing
            // after OnEnable. Reassert once on the next frame without polling or recapturing focus.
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

        private void OnDestroy()
        {
            if (_prevButton != null) _prevButton.onClick.RemoveListener(OnPrevPressed);
            if (_nextButton != null) _nextButton.onClick.RemoveListener(OnNextPressed);
            if (_closeButton != null) _closeButton.onClick.RemoveListener(OnClosePressed);
        }

        private IEnumerator ReassertInitialSelectionAfterActivation()
        {
            yield return null;
            _deferredInitialSelection = null;

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
                yield break;

            GameObject selected = eventSystem.currentSelectedGameObject;
            if (selected == null || selected == _priorSelection || OwnsSelection(selected))
                SelectPreferredControl(eventSystem, replaceUnavailableOwnedSelection: true);
        }

        private void OnPrevPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            ChangePage(-1);
        }

        private void OnNextPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            ChangePage(1);
        }

        private void OnClosePressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            Close();
        }

        private void ChangePage(int delta)
        {
            if (_pages == null || _pages.Length == 0)
                return;

            _currentPage = Mathf.Clamp(_currentPage + delta, 0, _pages.Length - 1);
            UpdatePageVisibility();
        }

        private void UpdatePageVisibility()
        {
            EventSystem eventSystem = EventSystem.current;
            bool ownedSelectionBeforeUpdate = eventSystem != null &&
                OwnsSelection(eventSystem.currentSelectedGameObject);

            if (_pages != null)
            {
                for (int i = 0; i < _pages.Length; i++)
                {
                    if (_pages[i] != null)
                        _pages[i].SetActive(i == _currentPage);
                }
            }

            if (_prevButton != null)
                _prevButton.interactable = _currentPage != 0;
            if (_nextButton != null)
                _nextButton.interactable = _pages != null && _pages.Length > 0 && _currentPage != _pages.Length - 1;

            WireExplicitNavigation();
            SelectPreferredControl(
                eventSystem,
                replaceUnavailableOwnedSelection: ownedSelectionBeforeUpdate);

            if (_dots != null)
            {
                for (int i = 0; i < _dots.Length; i++)
                {
                    if (_dots[i] != null)
                        _dots[i].color = i == _currentPage ? ActiveDotColor : InactiveDotColor;
                }
            }
        }

        private void WireExplicitNavigation()
        {
            Button[] available = GetAvailableControls();
            foreach (Button button in new[] { _prevButton, _nextButton, _closeButton })
            {
                if (button == null)
                    continue;

                Navigation navigation = button.navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = null;
                navigation.selectOnDown = null;
                navigation.selectOnLeft = null;
                navigation.selectOnRight = null;
                button.navigation = navigation;
            }

            for (int i = 0; i < available.Length; i++)
            {
                Button button = available[i];
                Navigation navigation = button.navigation;
                navigation.selectOnUp = i > 0 ? available[i - 1] : null;
                navigation.selectOnDown = i + 1 < available.Length ? available[i + 1] : null;

                if (button == _prevButton && IsSelectionAvailable(_nextButton))
                    navigation.selectOnRight = _nextButton;
                else if (button == _nextButton && IsSelectionAvailable(_prevButton))
                    navigation.selectOnLeft = _prevButton;

                button.navigation = navigation;
            }
        }

        private Button[] GetAvailableControls()
        {
            var available = new System.Collections.Generic.List<Button>(3);
            if (IsSelectionAvailable(_prevButton)) available.Add(_prevButton);
            if (IsSelectionAvailable(_nextButton)) available.Add(_nextButton);
            if (IsSelectionAvailable(_closeButton)) available.Add(_closeButton);
            return available.ToArray();
        }

        private void SelectPreferredControl(
            EventSystem eventSystem,
            bool replaceUnavailableOwnedSelection)
        {
            if (eventSystem == null)
                return;

            GameObject selected = eventSystem.currentSelectedGameObject;
            bool selectedIsAvailable = IsSelectedControlAvailable(selected);
            if (selectedIsAvailable)
                return;
            if (!replaceUnavailableOwnedSelection && !OwnsSelection(selected))
                return;

            Button preferred = IsSelectionAvailable(_nextButton)
                ? _nextButton
                : IsSelectionAvailable(_closeButton)
                    ? _closeButton
                    : IsSelectionAvailable(_prevButton)
                        ? _prevButton
                        : null;
            eventSystem.SetSelectedGameObject(preferred != null ? preferred.gameObject : null);
        }

        private bool IsSelectedControlAvailable(GameObject selected)
        {
            if (selected == null)
                return false;
            return IsSelectionAvailable(_prevButton) && selected == _prevButton.gameObject
                || IsSelectionAvailable(_nextButton) && selected == _nextButton.gameObject
                || IsSelectionAvailable(_closeButton) && selected == _closeButton.gameObject;
        }

        private bool OwnsSelection(GameObject selected)
        {
            if (selected == null)
                return false;
            Transform selectedTransform = selected.transform;
            return selectedTransform == transform || selectedTransform.IsChildOf(transform);
        }

        private static bool IsSelectionAvailable(Selectable selectable)
        {
            return selectable != null && selectable.isActiveAndEnabled && selectable.IsInteractable();
        }

        private static bool IsGameObjectActive(GameObject gameObject)
        {
            return gameObject != null && gameObject.activeInHierarchy;
        }

        /// <summary>Public dismissal entry point for hosts that need to close this overlay from
        /// OUTSIDE its own Close-button handler — mirrors <see cref="SettingsModal.RequestClose"/>
        /// (<see cref="SettingsModal"/>
        /// routes its own cascade-dismissal of a nested Tutorial through this, so the same
        /// <see cref="Closed"/> event and destroy path fire as any other dismissal).</summary>
        public void RequestClose() => Close();

        private void Close()
        {
            Closed?.Invoke();

            // Application.isPlaying guard (mirrors GlobalState/AudioManager/SceneTransition/
            // SettingsModal/ConfirmModal): Destroy() is deferred and only reliable in real Play Mode;
            // an EditMode test that instantiates this overlay directly (no scene load) needs
            // DestroyImmediate instead.
            if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }
    }
}
