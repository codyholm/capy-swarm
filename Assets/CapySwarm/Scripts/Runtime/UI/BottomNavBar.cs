using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Services;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class BottomNavBar : MonoBehaviour
    {
        public const int HomeTabIndex = 0;
        public const int SkinsTabIndex = 1;
        public const int SettingsTabIndex = 2;

        private static readonly Color TextActiveColor = new Color(0f, 0.83f, 0.83f, 1f);
        private static readonly Color TextInactiveColor = new Color(1f, 1f, 1f, 0.75f);

        [Header("Tab Buttons")]
        [SerializeField] private Button _homeButton;
        [SerializeField] private Button _skinsButton;
        [SerializeField] private Button _settingsButton;

        [Header("Tab Glow Panels (active-tab styling)")]
        [SerializeField] private GlowPanel _homePanel;
        [SerializeField] private GlowPanel _skinsPanel;
        [SerializeField] private GlowPanel _settingsPanel;

        [Header("Tab Labels (active/inactive font color)")]
        [SerializeField] private TextMeshProUGUI _homeLabel;
        [SerializeField] private TextMeshProUGUI _skinsLabel;
        [SerializeField] private TextMeshProUGUI _settingsLabel;

        public event Action<int> TabSelected;

        public int ActiveTabIndex { get; private set; } = -1;

        private void Awake()
        {
            if (_homeButton != null) _homeButton.onClick.AddListener(OnHomeButtonClicked);
            if (_skinsButton != null) _skinsButton.onClick.AddListener(OnSkinsButtonClicked);
            if (_settingsButton != null) _settingsButton.onClick.AddListener(OnSettingsButtonClicked);
        }

        private void OnDestroy()
        {
            if (_homeButton != null) _homeButton.onClick.RemoveListener(OnHomeButtonClicked);
            if (_skinsButton != null) _skinsButton.onClick.RemoveListener(OnSkinsButtonClicked);
            if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OnSettingsButtonClicked);
        }

        private void OnHomeButtonClicked() => OnTabPressed(HomeTabIndex);
        private void OnSkinsButtonClicked() => OnTabPressed(SkinsTabIndex);
        private void OnSettingsButtonClicked() => OnTabPressed(SettingsTabIndex);

        private void OnTabPressed(int tabIndex)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            SetActiveTab(tabIndex);
            TabSelected?.Invoke(tabIndex);
        }

        public void SetActiveTab(int index)
        {
            ActiveTabIndex = index;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            ApplyTabStyle(_homePanel, _homeLabel, HomeTabIndex);
            ApplyTabStyle(_skinsPanel, _skinsLabel, SkinsTabIndex);
            ApplyTabStyle(_settingsPanel, _settingsLabel, SettingsTabIndex);
        }

        private void ApplyTabStyle(GlowPanel panel, TextMeshProUGUI label, int index)
        {
            bool isActive = index == ActiveTabIndex;

            if (panel != null)
                panel.ApplyStyle(isActive ? StyleFactory.BottomNav() : GlowStyle.None);

            if (label != null)
                label.color = isActive ? TextActiveColor : TextInactiveColor;
        }
    }
}
