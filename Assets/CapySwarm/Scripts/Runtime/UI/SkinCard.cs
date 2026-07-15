using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class SkinCard : MonoBehaviour
    {
        private static readonly Color AccentCyan = new Color(0f, 0.83f, 0.83f, 1f);

        private static readonly Color UnaffordableTextColor = new Color(0.7f, 0.7f, 0.7f, 1f);

        [Header("Wiring")]
        [SerializeField] private GlowPanel _framePanel;
        [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] private GlowPanel _actionButtonPanel;
        [SerializeField] private Button _actionButton;
        [SerializeField] private TextMeshProUGUI _actionButtonText;

        public event Action<string> EquipRequested;

        public event Action<string> PurchaseRequested;

        public string CurrentSkinId { get; private set; }

        private StyleFactory.SkinVisualState _currentState;

        private void Awake()
        {
            if (_actionButton != null)
                _actionButton.onClick.AddListener(OnActionClicked);
        }

        private void OnDestroy()
        {
            if (_actionButton != null)
                _actionButton.onClick.RemoveListener(OnActionClicked);
        }

        public void SetData(CapySkin skin, StyleFactory.SkinVisualState state)
        {
            if (skin == null)
                return;

            CurrentSkinId = skin.Id;
            _currentState = state;

            if (_nameText != null)
            {
                EmojiTextUtil.Apply(_nameText, $"{skin.Emoji} {skin.Name.ToUpperInvariant()}");
                _nameText.color = state == StyleFactory.SkinVisualState.Equipped ? AccentCyan : Color.white;
            }

            if (_framePanel != null)
                _framePanel.ApplyStyle(StyleFactory.SkinStyle(state));

            ApplyActionButton(skin, state);
        }

        private void ApplyActionButton(CapySkin skin, StyleFactory.SkinVisualState state)
        {
            if (_actionButtonPanel != null)
                _actionButtonPanel.ApplyStyle(StyleFactory.SkinButtonStyle(state));

            if (_actionButton != null)
                _actionButton.interactable = state == StyleFactory.SkinVisualState.Unlocked
                    || state == StyleFactory.SkinVisualState.Purchasable;

            if (_actionButtonText == null)
                return;

            switch (state)
            {
                case StyleFactory.SkinVisualState.Equipped:
                    _actionButtonText.text = "EQUIPPED";
                    _actionButtonText.color = AccentCyan;
                    break;
                case StyleFactory.SkinVisualState.Unlocked:
                    _actionButtonText.text = "EQUIP";
                    _actionButtonText.color = ThemePalette.Load().ButtonFontColor;
                    break;
                case StyleFactory.SkinVisualState.Purchasable:
                    EmojiTextUtil.Apply(_actionButtonText, $"BUY {skin.Price} 💰");
                    _actionButtonText.color = ThemePalette.Load().ButtonFontColor;
                    break;
                default: // Locked (unaffordable)
                    EmojiTextUtil.Apply(_actionButtonText, $"BUY {skin.Price} 💰");
                    _actionButtonText.color = UnaffordableTextColor;
                    break;
            }
        }

        private void OnActionClicked()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            switch (_currentState)
            {
                case StyleFactory.SkinVisualState.Unlocked:
                    EquipRequested?.Invoke(CurrentSkinId);
                    break;
                case StyleFactory.SkinVisualState.Purchasable:
                    PurchaseRequested?.Invoke(CurrentSkinId);
                    break;
            }
        }
    }
}
