using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class SkinsShopController : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private TextMeshProUGUI _coinsLabel;
        [SerializeField] private RectTransform _skinsGrid;
        [SerializeField] private GameObject _skinCardPrefab;
        [SerializeField] private Button _backButton;
        [SerializeField] private BottomNavBar _bottomNav;

        [Header("Settings Modal")]
        [SerializeField] private GameObject _settingsModalPrefab;
        [SerializeField] private RectTransform _modalRoot;

        [Header("Confirm Modal")]
        [SerializeField] private GameObject _confirmModalPrefab;

        private readonly List<SkinCard> _cards = new();
        private GameObject _activeSettingsModal;
        private GameObject _activeConfirmModal;

        private void Awake()
        {
            if (_backButton != null) _backButton.onClick.AddListener(OnBackPressed);
            if (_bottomNav != null) _bottomNav.TabSelected += OnBottomNavTabSelected;
        }

        private void OnDestroy()
        {
            if (_backButton != null) _backButton.onClick.RemoveListener(OnBackPressed);
            if (_bottomNav != null) _bottomNav.TabSelected -= OnBottomNavTabSelected;
        }

        private void OnEnable()
        {
            if (_bottomNav != null)
                _bottomNav.SetActiveTab(BottomNavBar.SkinsTabIndex);

            if (GlobalState.Instance != null)
                GlobalState.Instance.CoinsChanged += OnCoinsChanged;

            UpdateCoinsDisplay();
            GenerateSkinCards();
        }

        private void OnDisable()
        {
            if (GlobalState.Instance != null)
                GlobalState.Instance.CoinsChanged -= OnCoinsChanged;
        }

        // ==================== card generation ====================

        private void GenerateSkinCards()
        {
            if (_skinsGrid == null || _skinCardPrefab == null || GlobalState.Instance == null)
                return;

            // Application.isPlaying guard (mirrors GlobalState/AudioManager/SceneTransition/
            // SettingsModal/ConfirmModal): Destroy() is deferred and only reliable in real Play Mode;
            // an EditMode test that drives a coins/purchase/equip change directly (no Play Mode)
            // needs DestroyImmediate instead.
            foreach (var card in _cards)
            {
                if (card == null) continue;
                if (Application.isPlaying) Destroy(card.gameObject);
                else DestroyImmediate(card.gameObject);
            }
            _cards.Clear();

            GamePersistentState state = GlobalState.Instance.State;
            foreach (var skin in state.Skins)
            {
                var cardGo = Instantiate(_skinCardPrefab, _skinsGrid, false);
                var card = cardGo.GetComponent<SkinCard>();
                if (card == null) continue;

                bool isEquipped = skin.Id == state.SelectedSkinId;
                bool canAfford = state.Coins >= skin.Price;
                var visualState = StyleFactory.GetSkinVisualState(isEquipped, skin.Unlocked, canAfford);

                card.SetData(skin, visualState);
                card.EquipRequested += OnEquipRequested;
                card.PurchaseRequested += OnPurchaseRequested;
                _cards.Add(card);
            }
        }

        private void RefreshCards() => GenerateSkinCards();

        // ==================== actions ====================

        private void OnEquipRequested(string skinId)
        {
            if (GlobalState.Instance != null && GlobalState.Instance.SelectSkin(skinId))
                RefreshCards();
        }

        private void OnPurchaseRequested(string skinId)
        {
            if (_activeConfirmModal != null || _confirmModalPrefab == null || _modalRoot == null || GlobalState.Instance == null)
                return;

            var skin = GlobalState.Instance.State.Skins.Find(s => s.Id == skinId);
            if (skin == null) return;

            _activeConfirmModal = Instantiate(_confirmModalPrefab, _modalRoot, false);
            var modal = _activeConfirmModal.GetComponent<ConfirmModal>();
            if (modal == null) return;

            modal.Setup("Confirm Purchase", $"Buy {skin.Name} for {skin.Price} coins?", "Buy", "Cancel");
            modal.Confirmed += () => CompletePurchase(skinId);
            modal.Confirmed += ClearActiveConfirmModal;
            modal.Cancelled += ClearActiveConfirmModal;
        }

        private void ClearActiveConfirmModal() => _activeConfirmModal = null;

        private void CompletePurchase(string skinId)
        {
            if (GlobalState.Instance == null) return;

            if (GlobalState.Instance.PurchaseSkin(skinId))
            {
                GlobalState.Instance.SelectSkin(skinId);
                RefreshCards();
            }
        }

        // ==================== coins display ====================

        private void UpdateCoinsDisplay()
        {
            if (_coinsLabel == null || GlobalState.Instance == null) return;
            EmojiTextUtil.Apply(_coinsLabel, $"💰 {GlobalState.Instance.State.Coins}");
        }

        private void OnCoinsChanged(int coins)
        {
            UpdateCoinsDisplay();
            RefreshCards(); // affordability may have changed for every still-locked card.
        }

        // ==================== bottom nav / navigation ====================

        /// <summary>BottomNavBar plays its own ButtonClick SFX on every press (see BottomNavBar's own
        /// doc for why this handler does not replay it).</summary>
        private void OnBottomNavTabSelected(int tabIndex)
        {
            switch (tabIndex)
            {
                case BottomNavBar.HomeTabIndex:
                    SceneTransition.EnsureInstance().TransitionTo(SceneNames.MainMenu);
                    break;
                case BottomNavBar.SkinsTabIndex:
                    // Already here — genuine no-op, matches MainMenu's own Home case.
                    break;
                case BottomNavBar.SettingsTabIndex:
                    OpenSettingsModal();
                    if (_bottomNav != null)
                        _bottomNav.SetActiveTab(BottomNavBar.SkinsTabIndex);
                    break;
            }
        }

        private void OnBackPressed()
        {
            SceneTransition.EnsureInstance().TransitionTo(SceneNames.MainMenu);
        }

        /// <summary>Instantiates <see cref="SettingsModal"/> as the last child of <see cref="_modalRoot"/>
        /// — same guard/Closed-driven-reset pattern as <see cref="MainMenuController.OpenSettingsModal"/>/
        /// <see cref="ArenaSelectController.OpenSettingsModal"/>.</summary>
        private void OpenSettingsModal()
        {
            if (_activeSettingsModal != null || _settingsModalPrefab == null || _modalRoot == null)
                return;

            _activeSettingsModal = Instantiate(_settingsModalPrefab, _modalRoot, false);
            var modal = _activeSettingsModal.GetComponent<SettingsModal>();
            if (modal != null)
                modal.Closed += OnSettingsModalClosed;
        }

        private void OnSettingsModalClosed()
        {
            _activeSettingsModal = null;
        }
    }
}
