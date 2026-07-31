using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    /// <summary>
    /// Presents the skin catalog, purchase confirmation, equipment state, coin balance, and shop
    /// navigation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkinsShopController : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private TextMeshProUGUI _coinsLabel;
        [SerializeField] private RectTransform _skinsGrid;
        [SerializeField] private GameObject _skinCardPrefab;
        [SerializeField] private ArtCatalog _artCatalog;
        [SerializeField] private Button _backButton;
        [SerializeField] private BottomNavBar _bottomNav;
        [SerializeField] private Button _homeTabButton;
        [SerializeField] private Button _skinsTabButton;
        [SerializeField] private Button _settingsTabButton;

        [Header("Settings Modal")]
        [SerializeField] private GameObject _settingsModalPrefab;
        [SerializeField] private RectTransform _modalRoot;

        [Header("Confirm Modal")]
        [SerializeField] private GameObject _confirmModalPrefab;

        private readonly List<SkinCard> _cards = new();
        private GameObject _activeSettingsModal;
        private GameObject _activeConfirmModal;
        private string _confirmReturnSkinId;
        private Coroutine _deferredInitialSelection;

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

            if (GlobalState.Instance != null)
                GlobalState.Instance.CoinsChanged -= OnCoinsChanged;
        }

        // ==================== card generation ====================

        private void GenerateSkinCards()
        {
            if (_skinsGrid == null || _skinCardPrefab == null || GlobalState.Instance == null)
                return;

            EventSystem eventSystem = EventSystem.current;
            GameObject selectedObject = eventSystem != null
                ? eventSystem.currentSelectedGameObject
                : null;
            string selectedSkinId = GetSelectedCardSkinId(selectedObject);
            bool shouldSelectInitialCard = selectedObject == null;

            // Application.isPlaying guard (mirrors GlobalState/AudioManager/SceneTransition/
            // SettingsModal/ConfirmModal): Destroy() is deferred and only reliable in real Play Mode;
            // an EditMode test that drives a coins/purchase/equip change directly (no Play Mode)
            // needs DestroyImmediate instead.
            foreach (var card in _cards)
            {
                if (card == null) continue;
                card.EquipRequested -= OnEquipRequested;
                card.PurchaseRequested -= OnPurchaseRequested;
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
                CharacterAnimationSet animationSet = _artCatalog != null
                    ? _artCatalog.GetCharacterAnimationSet(skin.SpriteFramesPath)
                    : null;
                Sprite previewSprite = ResolvePreviewSprite(animationSet);

                card.SetData(skin, visualState, previewSprite);
                card.EquipRequested += OnEquipRequested;
                card.PurchaseRequested += OnPurchaseRequested;
                _cards.Add(card);
            }

            WireExplicitNavigation();
            if (eventSystem != null)
            {
                if (!string.IsNullOrEmpty(selectedSkinId))
                    SelectRegeneratedCard(eventSystem, selectedSkinId);
                else if (shouldSelectInitialCard)
                    SelectFirstAvailableTarget(eventSystem);
            }
        }

        private static Sprite ResolvePreviewSprite(CharacterAnimationSet animationSet)
        {
            if (animationSet == null)
                return null;

            IReadOnlyList<Sprite> rightFrames = animationSet.GetWalkFrames(AnimDirection.Right);
            if (rightFrames.Count > 0 && rightFrames[0] != null)
                return rightFrames[0];

            return animationSet.IdleFrame;
        }

        private IEnumerator ReassertInitialSelectionAfterActivation()
        {
            yield return null;
            _deferredInitialSelection = null;

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject == null)
                SelectFirstAvailableTarget(eventSystem);
        }

        private string GetSelectedCardSkinId(GameObject selectedObject)
        {
            if (selectedObject == null)
                return null;

            foreach (SkinCard card in _cards)
            {
                if (card != null && card.ActionButton != null &&
                    card.ActionButton.gameObject == selectedObject)
                {
                    return card.CurrentSkinId;
                }
            }

            return null;
        }

        private void SelectRegeneratedCard(EventSystem eventSystem, string skinId)
        {
            SkinCard matchingCard = _cards.Find(card =>
                card != null && card.CurrentSkinId == skinId && IsSelectionAvailable(card.ActionButton));
            if (matchingCard != null)
            {
                eventSystem.SetSelectedGameObject(matchingCard.ActionButton.gameObject);
                return;
            }

            SelectFirstAvailableTarget(eventSystem);
        }

        private void SelectFirstAvailableTarget(EventSystem eventSystem)
        {
            foreach (SkinCard card in _cards)
            {
                if (!IsSelectionAvailable(card != null ? card.ActionButton : null))
                    continue;

                eventSystem.SetSelectedGameObject(card.ActionButton.gameObject);
                return;
            }

            Selectable fallback = IsSelectionAvailable(_backButton)
                ? _backButton
                : IsSelectionAvailable(_homeTabButton)
                    ? _homeTabButton
                    : IsSelectionAvailable(_skinsTabButton)
                        ? _skinsTabButton
                        : IsSelectionAvailable(_settingsTabButton)
                            ? _settingsTabButton
                            : null;
            eventSystem.SetSelectedGameObject(fallback != null ? fallback.gameObject : null);
        }

        private void WireExplicitNavigation()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                Button action = _cards[i] != null ? _cards[i].ActionButton : null;
                if (action == null)
                    continue;

                SetNavigation(
                    action,
                    FindVerticalCardAction(i, -1),
                    FindDownTarget(i),
                    FindHorizontalCardAction(i, -1),
                    FindHorizontalCardAction(i, 1));
            }

            Button lastCardAction = FindLastAvailableCardAction();
            SetNavigation(_backButton, lastCardAction, FirstAvailable(_homeTabButton), null, null);
            SetNavigation(_homeTabButton, FirstAvailable(_backButton), null, null, FirstAvailable(_skinsTabButton));
            SetNavigation(_skinsTabButton, FirstAvailable(_backButton), null, FirstAvailable(_homeTabButton), FirstAvailable(_settingsTabButton));
            SetNavigation(_settingsTabButton, FirstAvailable(_backButton), null, FirstAvailable(_skinsTabButton), null);
        }

        private Selectable FindDownTarget(int cardIndex)
        {
            Button cardBelow = FindVerticalCardAction(cardIndex, 1);
            return cardBelow != null ? cardBelow : FirstAvailable(_backButton);
        }

        private Button FindHorizontalCardAction(int cardIndex, int columnStep)
        {
            int row = cardIndex / 2;
            int targetIndex = cardIndex + columnStep;
            if (targetIndex < 0 || targetIndex >= _cards.Count || targetIndex / 2 != row)
                return null;
            return FirstAvailable(_cards[targetIndex] != null ? _cards[targetIndex].ActionButton : null);
        }

        private Button FindVerticalCardAction(int cardIndex, int rowStep)
        {
            int column = cardIndex % 2;
            for (int targetRow = cardIndex / 2 + rowStep;
                 targetRow >= 0 && targetRow * 2 < _cards.Count;
                 targetRow += rowStep)
            {
                int sameColumnIndex = targetRow * 2 + column;
                Button sameColumn = CardActionAt(sameColumnIndex);
                if (IsSelectionAvailable(sameColumn))
                    return sameColumn;

                int otherColumnIndex = targetRow * 2 + (1 - column);
                Button otherColumn = CardActionAt(otherColumnIndex);
                if (IsSelectionAvailable(otherColumn))
                    return otherColumn;
            }

            return null;
        }

        private Button CardActionAt(int index)
        {
            if (index < 0 || index >= _cards.Count || _cards[index] == null)
                return null;
            return _cards[index].ActionButton;
        }

        private Button FindLastAvailableCardAction()
        {
            for (int i = _cards.Count - 1; i >= 0; i--)
            {
                Button action = _cards[i] != null ? _cards[i].ActionButton : null;
                if (IsSelectionAvailable(action))
                    return action;
            }

            return null;
        }

        private static Button FirstAvailable(Button button)
        {
            return IsSelectionAvailable(button) ? button : null;
        }

        private static bool IsSelectionAvailable(Selectable selectable)
        {
            return selectable != null && selectable.isActiveAndEnabled && selectable.IsInteractable();
        }

        private static void SetNavigation(
            Selectable selectable,
            Selectable up,
            Selectable down,
            Selectable left,
            Selectable right)
        {
            if (selectable == null)
                return;

            Navigation navigation = selectable.navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnUp = up;
            navigation.selectOnDown = down;
            navigation.selectOnLeft = left;
            navigation.selectOnRight = right;
            selectable.navigation = navigation;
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

            _confirmReturnSkinId = skinId;
            modal.Setup("Confirm Purchase", $"Buy {skin.Name} for {skin.Price} coins?", "Buy", "Cancel");
            modal.Confirmed += () => CompletePurchase(skinId);
            modal.Confirmed += ClearActiveConfirmModal;
            modal.Cancelled += ClearActiveConfirmModal;
            modal.SelectDefaultAction();
        }

        private void ClearActiveConfirmModal()
        {
            _activeConfirmModal = null;
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && !string.IsNullOrEmpty(_confirmReturnSkinId))
                SelectRegeneratedCard(eventSystem, _confirmReturnSkinId);
            _confirmReturnSkinId = null;
        }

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
