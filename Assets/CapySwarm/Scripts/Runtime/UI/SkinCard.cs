using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    /// <summary>
    /// Presents one shop skin as a static preview that prefers a right-facing frame and can fall
    /// back to idle art, plus a plain name, state frame, and action chip. Owned skins show full-color
    /// art; unowned skins share one alpha-preserving silhouette treatment. Frame and action paint
    /// remain separate from the preview so equipped chrome never tints the character art.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkinCard : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private GlowPanel _framePanel;
        [SerializeField] private Image _previewBacking;
        [SerializeField] private Image _previewImage;
        [SerializeField] private TextMeshProUGUI _previewFallbackText;
        [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] private GlowPanel _actionButtonPanel;
        [SerializeField] private Button _actionButton;
        [SerializeField] private TextMeshProUGUI _actionButtonText;

        public event Action<string> EquipRequested;

        public event Action<string> PurchaseRequested;

        public string CurrentSkinId { get; private set; }
        public Button ActionButton => _actionButton;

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

        /// <summary>Applies one skin's complete display state. Safe to call repeatedly because the
        /// shop refreshes cards after purchase, equip, and coin changes.</summary>
        public void SetData(CapySkin skin, StyleFactory.SkinVisualState state, Sprite previewSprite)
        {
            if (skin == null)
                return;

            CurrentSkinId = skin.Id;
            _currentState = state;

            ThemePalette palette = ThemePalette.Load();
            Color identityColor = GetIdentityColor(state, palette);

            ApplyPreview(previewSprite, state, palette);

            if (_nameText != null)
            {
                _nameText.text = skin.Name.ToUpperInvariant();
                _nameText.color = identityColor;
            }

            if (_framePanel != null)
                _framePanel.ApplyStyle(StyleFactory.SkinStyle(state));

            ApplyActionButton(skin, state, palette);
        }

        private void ApplyPreview(
            Sprite previewSprite,
            StyleFactory.SkinVisualState state,
            ThemePalette palette)
        {
            bool isOwned = state == StyleFactory.SkinVisualState.Equipped
                || state == StyleFactory.SkinVisualState.Unlocked;
            Color lockedBacking = palette.NeonCyanMuted;

            if (_previewBacking != null)
                _previewBacking.color = isOwned && previewSprite != null
                    ? Color.clear
                    : lockedBacking;

            if (_previewImage != null)
            {
                _previewImage.sprite = previewSprite;
                _previewImage.color = isOwned ? Color.white : Color.black;
                _previewImage.enabled = previewSprite != null;
            }

            if (_previewFallbackText != null)
            {
                _previewFallbackText.color = Color.white;
                _previewFallbackText.enabled = previewSprite == null;
            }
        }

        private static Color GetIdentityColor(StyleFactory.SkinVisualState state, ThemePalette palette)
        {
            if (state == StyleFactory.SkinVisualState.Equipped)
                return palette.NeonCyan;
            if (state == StyleFactory.SkinVisualState.Locked)
                return palette.LockedGray;
            return Color.white;
        }

        private void ApplyActionButton(
            CapySkin skin,
            StyleFactory.SkinVisualState state,
            ThemePalette palette)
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
                    _actionButtonText.color = palette.NeonCyan;
                    break;
                case StyleFactory.SkinVisualState.Unlocked:
                    _actionButtonText.text = "EQUIP";
                    _actionButtonText.color = palette.ButtonFontColor;
                    break;
                case StyleFactory.SkinVisualState.Purchasable:
                    EmojiTextUtil.Apply(_actionButtonText, $"BUY {skin.Price} 💰");
                    _actionButtonText.color = palette.ButtonFontColor;
                    break;
                default: // Locked (unaffordable)
                    EmojiTextUtil.Apply(_actionButtonText, $"BUY {skin.Price} 💰");
                    _actionButtonText.color = palette.LockedGray;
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
