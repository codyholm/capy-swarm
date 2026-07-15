using System;
using UnityEngine;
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

        private void Awake()
        {
            if (_prevButton != null) _prevButton.onClick.AddListener(OnPrevPressed);
            if (_nextButton != null) _nextButton.onClick.AddListener(OnNextPressed);
            if (_closeButton != null) _closeButton.onClick.AddListener(OnClosePressed);

            UpdatePageVisibility();
        }

        private void OnDestroy()
        {
            if (_prevButton != null) _prevButton.onClick.RemoveListener(OnPrevPressed);
            if (_nextButton != null) _nextButton.onClick.RemoveListener(OnNextPressed);
            if (_closeButton != null) _closeButton.onClick.RemoveListener(OnClosePressed);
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

            if (_dots != null)
            {
                for (int i = 0; i < _dots.Length; i++)
                {
                    if (_dots[i] != null)
                        _dots[i].color = i == _currentPage ? ActiveDotColor : InactiveDotColor;
                }
            }
        }

        /// <summary>Public dismissal entry point for hosts that need to close this overlay from
        /// OUTSIDE its own Close-button handler — mirrors <see cref="SettingsModal.RequestClose"/>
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
