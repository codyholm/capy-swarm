using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Config;
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    /// <summary>
    /// unlock gating (<see cref="ArenaSelectFlow.IsArenaUnlocked"/>), the Play → Game handoff, and
    /// bottom-nav wiring (Home is real navigation back to MainMenu here — unlike MainMenu's own Home
    /// tab, which is a no-op, ArenaSelect genuinely isn't Home).
    ///
    /// CAROUSEL SHAPE (this is not a divergence, despite an earlier doc apologizing for one):
    /// current design OWN <c>ArenaSelectController</c>/<c>ArenaCard</c> already reconfigure a
    /// SINGLE recycled card in place on every Prev/Next press (<c>ArenaCard.Configure</c> re-applies
    /// full display state; there is no current design-side multi-card scroll view either) — this implementation's ONE
    /// <see cref="ArenaCard"/> instance, re-applied via <c>ArenaCard.SetData</c>'s idempotent full-
    /// refresh, MATCHES that shape exactly. Arrow presses and horizontal swipes both reuse the same
    /// guarded navigation methods so wrapping, audio, and card refresh behavior stay identical.
    ///
    /// ModeToggle stays HIDDEN — Battle/Endless is force-set here regardless of whether that component
    /// is even present in the scene (mapping 04 §2/§7). A mode switch (reachable
    /// only via the future dev menu today) re-evaluates the visible card immediately via
    /// <see cref="ModeToggle.ModeChanged"/> → <see cref="OnModeChanged"/> rather
    /// than leaving stale unlock/Play state under the previous mode's progression rules.
    ///
    /// DEAD FLAG (a settled decision, not an oversight): current design surfaces a
    /// bonus <c>SpriteShowcase</c> entry in its arena list when the dev-only
    /// <c>GlobalState.ShowSpriteShowcase</c> flag is on; this implementation's carousel iterates
    /// <see cref="ProgressionHelper.ArenaOrder"/> only (SpriteShowcase is absent from that array by
    /// design — see its own doc), so the flag has no effect on THIS screen. Decision: SpriteShowcase
    /// stays a DemoLab-only entry point — it must never enter the player-facing ArenaSelect carousel
    /// (see <c>SpriteShowcaseArenaPrefabBuilder</c>'s class doc and
    /// <c>SpriteShowcaseArenaAuthoringTests.SpriteShowcase_IsExcludedFromProgressionHelperArenaOrder</c>
    /// for the guard). This flag remains unwired here deliberately, not as an oversight.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArenaSelectController : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private ArenaCard _arenaCard;
        [SerializeField] private Button _prevButton;
        [SerializeField] private Button _nextButton;
        [SerializeField] private TextMeshProUGUI _indexText;
        [SerializeField] private TextMeshProUGUI _statusText;
        [SerializeField] private TextMeshProUGUI _coinsLabel;
        [SerializeField] private TextMeshProUGUI _rankLabel;
        [SerializeField] private BottomNavBar _bottomNav;
        [SerializeField] private ModeToggle _modeToggle;

        [Header("Settings Modal")]
        [SerializeField] private GameObject _settingsModalPrefab;
        [SerializeField] private RectTransform _modalRoot;

        private int _currentIndex;
        private GameObject _activeSettingsModal;
        private bool _transitionLocked;

        private void Awake()
        {
            if (_prevButton != null) _prevButton.onClick.AddListener(OnPrevClicked);
            if (_nextButton != null) _nextButton.onClick.AddListener(OnNextClicked);
            if (_arenaCard != null) _arenaCard.PlayRequested += OnPlayRequested;
            if (_bottomNav != null) _bottomNav.TabSelected += OnBottomNavTabSelected;
            // Without this, switching mode via the (dev-menu-reachable, currently
            // hidden) ModeToggle left the visible card's unlock/Play state stale under the PREVIOUS
            // mode's progression rules until the next prev/next press happened to refresh it.
            if (_modeToggle != null) _modeToggle.ModeChanged += OnModeChanged;
        }

        private void OnDestroy()
        {
            if (_prevButton != null) _prevButton.onClick.RemoveListener(OnPrevClicked);
            if (_nextButton != null) _nextButton.onClick.RemoveListener(OnNextClicked);
            if (_arenaCard != null) _arenaCard.PlayRequested -= OnPlayRequested;
            if (_bottomNav != null) _bottomNav.TabSelected -= OnBottomNavTabSelected;
            if (_modeToggle != null) _modeToggle.ModeChanged -= OnModeChanged;
        }

        private void OnEnable()
        {
            _transitionLocked = false;

            if (GlobalState.Instance != null)
            {
                GlobalState.Instance.SelectedMode = GameMode.Endless;
                GlobalState.Instance.CoinsChanged += OnProgressionChanged;
                GlobalState.Instance.BestScoreChanged += OnProgressionChanged;
            }

            if (_modeToggle != null)
                _modeToggle.SetMode(GameMode.Endless);

            _currentIndex = ResolveInitialIndex();
            RefreshCard();
            RefreshHeader();

            // Explicit != null, not ?. (established convention — see MainMenuController's identical
            // note): the null-conditional operator does not route through UnityEngine.Object's
            // overloaded ==/fake-null check.
            //
            // No SetActiveTab call here: ArenaSelect is not itself one of BottomNavBar's three "current
            // page" destinations (Home/Skins/Settings) — it's reached via MainMenu's tap-to-start, not
            // a nav tab — so no tab should read as active while here (ActiveTabIndex stays at its
            // default, none-selected state).
        }

        private void OnDisable()
        {
            if (GlobalState.Instance != null)
            {
                GlobalState.Instance.CoinsChanged -= OnProgressionChanged;
                GlobalState.Instance.BestScoreChanged -= OnProgressionChanged;
            }
        }

        private int ResolveInitialIndex()
        {
            if (GlobalState.Instance != null)
                return ArenaSelectFlow.IndexOfArena(GlobalState.Instance.SelectedArenaId);
            return 0;
        }

        private void OnPrevClicked()
        {
            if (_transitionLocked)
                return;

            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            _currentIndex = ArenaSelectFlow.PreviousIndex(_currentIndex, ProgressionHelper.ArenaOrder.Length);
            RefreshCard();
        }

        private void OnNextClicked()
        {
            if (_transitionLocked)
                return;

            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            _currentIndex = ArenaSelectFlow.NextIndex(_currentIndex, ProgressionHelper.ArenaOrder.Length);
            RefreshCard();
        }

        public void HandleSwipe(Vector2 delta)
        {
            switch (ArenaSelectFlow.GetSwipeDirection(delta.x, delta.y))
            {
                case ArenaSwipeDirection.Previous:
                    OnPrevClicked();
                    break;
                case ArenaSwipeDirection.Next:
                    OnNextClicked();
                    break;
            }
        }

        private void RefreshCard()
        {
            ArenaId arenaId = ProgressionHelper.ArenaOrder[_currentIndex];
            ArenaConfigBase config = Arenas.BaseArenas[arenaId];

            GamePersistentState state = GlobalState.Instance != null ? GlobalState.Instance.State : null;
            GameMode mode = GlobalState.Instance != null ? GlobalState.Instance.SelectedMode : GameMode.Endless;
            bool unlocked = ArenaSelectFlow.IsArenaUnlocked(state, arenaId, mode);
            string requirementText = unlocked ? string.Empty : ProgressionHelper.GetRequirementText(arenaId, mode);
            int bestScore = state != null ? ProgressionHelper.GetBestScore(state, arenaId, mode) : 0;

            if (_arenaCard != null)
                _arenaCard.SetData(config, unlocked, requirementText, bestScore, ThemePalette.Load());

            if (_indexText != null)
                _indexText.text = $"{_currentIndex + 1} / {ProgressionHelper.ArenaOrder.Length}";
        }

        private void RefreshHeader()
        {
            GamePersistentState state = GlobalState.Instance != null ? GlobalState.Instance.State : null;
            int coins = state != null ? state.Coins : 0;
            int bestScore = state != null ? state.BestScore : 0;
            RankInfo rank = RankHelper.GetRankFromScore(bestScore);

            EmojiTextUtil.Apply(_coinsLabel, $"💰 {coins}");
            EmojiTextUtil.Apply(_rankLabel, $"{rank.Emoji} {rank.Label}");
        }

        private void OnProgressionChanged(int _) => RefreshHeader();

        /// <summary>A mode switch changes which progression track gates the
        /// currently-visible card (Arcade vs Battle/Endless have independent unlock state), so the
        /// card must re-evaluate immediately rather than showing stale unlock/Play state until the
        /// next carousel press.</summary>
        private void OnModeChanged(GameMode mode) => RefreshCard();

        private void OnPlayRequested(ArenaId arenaId)
        {
            if (_transitionLocked)
                return;

            _transitionLocked = true;

            if (GlobalState.Instance != null)
                GlobalState.Instance.SelectedArenaId = arenaId;

            // SceneTransition's fade (~0.5s: FadeOutDuration + FadeInDuration) keeps
            // THIS scene resident and its buttons clickable for a moment after Play fires — without
            // this, a fast Next/Prev + a second Play during that window overwrites
            // GlobalState.SelectedArenaId again (last-write-wins) right as Game.unity is loading for
            // the FIRST choice, so the round can start on an arena the player never actually confirmed.
            // Disabling the arrows the instant Play fires closes that window; no re-enable needed
            // since this scene unloads shortly after.
            if (_prevButton != null) _prevButton.interactable = false;
            if (_nextButton != null) _nextButton.interactable = false;

            SceneTransition.EnsureInstance().TransitionTo(SceneNames.Game);
        }

        /// <summary>BottomNavBar plays its own ButtonClick SFX on every press (see BottomNavBar's own
        /// doc for why this handler does not replay it).</summary>
        private void OnBottomNavTabSelected(int tabIndex)
        {
            switch (tabIndex)
            {
                case BottomNavBar.HomeTabIndex:
                    // Real navigation here (unlike MainMenu's own Home tab, which is a no-op) —
                    // ArenaSelect genuinely is not Home.
                    SceneTransition.EnsureInstance().TransitionTo(SceneNames.MainMenu);
                    break;
                case BottomNavBar.SkinsTabIndex:
                    // Real navigation (like Home above) — ArenaSelect isn't Skins either, so no
                    // SetActiveTab reset is needed; the scene unloads.
                    SceneTransition.EnsureInstance().TransitionTo(SceneNames.SkinsShop);
                    break;
                case BottomNavBar.SettingsTabIndex:
                    OpenSettingsModal();
                    if (_bottomNav != null)
                        _bottomNav.SetActiveTab(BottomNavBar.HomeTabIndex);
                    break;
            }
        }

        /// <summary>Instantiates <see cref="SettingsModal"/> as the last child of <see cref="_modalRoot"/>
        /// — same guard/Closed-driven-reset pattern as <see cref="MainMenuController.OpenSettingsModal"/>.</summary>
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
