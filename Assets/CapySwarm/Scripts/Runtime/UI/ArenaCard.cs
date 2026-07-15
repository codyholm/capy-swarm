using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Config;
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class ArenaCard : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private GlowPanel _framePanel;
        [SerializeField] private BackgroundGradient _cardBackground;
        [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] private TextMeshProUGUI _difficultyText;
        [SerializeField] private TextMeshProUGUI _bestScoreText;
        [SerializeField] private GameObject _lockOverlay;
        [SerializeField] private TextMeshProUGUI _lockText;
        [SerializeField] private Button _playButton;

        public event Action<ArenaId> PlayRequested;

        public ArenaId CurrentArenaId { get; private set; }

        private void Awake()
        {
            if (_playButton != null)
                _playButton.onClick.AddListener(OnPlayClicked);
        }

        private void OnDestroy()
        {
            if (_playButton != null)
                _playButton.onClick.RemoveListener(OnPlayClicked);
        }

        public void SetData(ArenaConfigBase config, bool isUnlocked, string lockRequirementText, int bestScore, ThemePalette palette)
        {
            if (config == null)
                return;

            CurrentArenaId = config.Id;

            if (_nameText != null)
                _nameText.text = config.DisplayName?.ToUpperInvariant();

            if (_difficultyText != null)
                _difficultyText.text = ArenaSelectFlow.GetDifficultyText(config.Difficulty);

            if (_bestScoreText != null)
                _bestScoreText.text = $"BEST: {bestScore}";

            if (_framePanel != null)
                _framePanel.ApplyStyle(StyleFactory.ArenaCardForArena(config.Id, locked: !isUnlocked));

            if (_cardBackground != null && palette != null)
            {
                var accent = palette.GetArenaAccent(config.Id);
                Color top = Color.Lerp(palette.DarkSurface, accent.Primary, isUnlocked ? 0.18f : 0.05f);
                Color bottom = palette.DarkBg;
                _cardBackground.Apply(top, bottom);
            }

            if (_lockOverlay != null)
                _lockOverlay.SetActive(!isUnlocked);

            if (_lockText != null)
                EmojiTextUtil.Apply(_lockText, lockRequirementText ?? string.Empty);

            if (_playButton != null)
                _playButton.interactable = isUnlocked;
        }

        private void OnPlayClicked()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            PlayRequested?.Invoke(CurrentArenaId);
        }
    }
}
