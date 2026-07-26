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
    public sealed class ResultsOverlay : MonoBehaviour
    {
        private const float ScoreCountUpDurationSeconds = 1.0f;

        [Header("Wiring")]
        [SerializeField] private GameController _controller;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private TextMeshProUGUI _scoreText;
        [SerializeField] private TextMeshProUGUI _rankText;
        [SerializeField] private TextMeshProUGUI _maxHerdText;
        [SerializeField] private TextMeshProUGUI _botsDefeatedText;
        [SerializeField] private TextMeshProUGUI _coinsText;
        [SerializeField] private TextMeshProUGUI _badgeCalloutText;
        [SerializeField] private TextMeshProUGUI _topScoresText;
        [SerializeField] private TextMeshProUGUI _unlocksText;
        [SerializeField] private TextMeshProUGUI _nextGoalText;
        [SerializeField] private Transform _missionsContainer;
        [SerializeField] private Transform _achievementsContainer;
        [SerializeField] private Button _playAgainButton;
        [SerializeField] private Button _changeArenaButton;
        [SerializeField] private Button _homeButton;
        [SerializeField] private Button _shopButton;

        // explicit font matching the rest of the panel (GameSceneBuilder's LiberationSans SDF)
        // rather than relying on whatever TMP_Settings.defaultFontAsset happens to resolve to.
        [SerializeField] private TMP_FontAsset _dynamicLabelFont;

        // ==================== test seams (PlayMode: synthetic-summary population check) ====================

        /// <summary>Whether the results panel is currently visible.</summary>
        public bool IsShown => _panelRoot != null && _panelRoot.activeSelf;

        public string ScoreTextValue => _scoreText != null ? _scoreText.text : null;
        public string CoinsTextValue => _coinsText != null ? _coinsText.text : null;
        public string MaxHerdTextValue => _maxHerdText != null ? _maxHerdText.text : null;
        public string BotsDefeatedTextValue => _botsDefeatedText != null ? _botsDefeatedText.text : null;
        public string BadgeCalloutTextValue =>
            (_badgeCalloutText != null && _badgeCalloutText.gameObject.activeSelf) ? _badgeCalloutText.text : null;

        /// <summary>
        /// Test-only entry point (mirrors the <c>GlobalState.ResetForTests</c>/
        /// <c>SavePathProvider.SetOverrideDirectoryForTests</c> convention): drives the same
        /// <see cref="OnRoundEnded"/> handler a real <c>RoundEnded</c> event invokes, so a PlayMode
        /// test can populate the overlay from a synthetic <see cref="RoundResultSummary"/> without
        /// needing to script real gameplay down to a specific badge/score condition.
        /// </summary>
        internal void ApplyRoundResultsForTests(RoundState state, RoundResultSummary summary) => OnRoundEnded(state, summary);

        // --- count-up state (driven by Update(), unscaled time) ---
        private int _countUpFinalScore;
        private float _countUpElapsed;
        private bool _countUpActive;
        private bool _countUpReducedMotion;

        private void Awake()
        {
            if (_playAgainButton != null) _playAgainButton.onClick.AddListener(OnPlayAgainPressed);
            if (_changeArenaButton != null) _changeArenaButton.onClick.AddListener(OnChangeArenaPressed);
            if (_homeButton != null) _homeButton.onClick.AddListener(OnHomePressed);
            if (_shopButton != null) _shopButton.onClick.AddListener(OnShopPressed);
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (_controller != null)
                _controller.RoundEnded += OnRoundEnded;
        }

        private void OnDisable()
        {
            if (_controller != null)
                _controller.RoundEnded -= OnRoundEnded;
        }

        private void OnDestroy()
        {
            if (_playAgainButton != null) _playAgainButton.onClick.RemoveListener(OnPlayAgainPressed);
            if (_changeArenaButton != null) _changeArenaButton.onClick.RemoveListener(OnChangeArenaPressed);
            if (_homeButton != null) _homeButton.onClick.RemoveListener(OnHomePressed);
            if (_shopButton != null) _shopButton.onClick.RemoveListener(OnShopPressed);
        }

        private void Update()
        {
            if (!_countUpActive) return;

            _countUpElapsed += Time.unscaledDeltaTime;
            int displayed = ResultsFlow.GetDisplayedScore(_countUpFinalScore, _countUpElapsed, ScoreCountUpDurationSeconds, _countUpReducedMotion);
            if (_scoreText != null)
                _scoreText.text = $"Score: {displayed}";

            if (_countUpReducedMotion || _countUpElapsed >= ScoreCountUpDurationSeconds)
                _countUpActive = false;
        }

        private void OnRoundEnded(RoundState state, RoundResultSummary summary)
        {
            // The "show panel + display score" decision is pure (ResultsFlow.OnRoundEnded) so it is
            // EditMode-testable without a live TMP_Text/panel — see ResultsFlowTests.
            // summary.FinalScore first (the persisted, authoritative value when a GlobalState
            // applied the round), then state.FinalScore (already set by RoundFlowOrchestrator.EndRound
            // before GlobalState.ApplyRoundResults runs), then a from-scratch computation as the
            // last resort (headless harness with neither set).
            int finalScore = summary?.FinalScore
                ?? state?.FinalScore
                ?? GameConstants.CalculateScore(state?.MaxHerdSize ?? 0, state?.BotsDefeated ?? 0);
            var action = ResultsFlow.OnRoundEnded(finalScore);
            if (!action.ShowPanel)
                return;

            // GlobalState directly (the other pre-existing reduced-motion gap combat-juice closes).
            // Behaviorally identical when GlobalState exists (same field); AnimationSettings' own
            // defensive default (animate) matches this line's previous null-check default too.
            bool reducedMotion = !AnimationSettings.ShouldAnimate;
            _countUpReducedMotion = reducedMotion;
            _countUpFinalScore = action.Score;
            _countUpElapsed = 0f;
            _countUpActive = true;
            if (_scoreText != null)
                _scoreText.text = $"Score: {ResultsFlow.GetDisplayedScore(_countUpFinalScore, 0f, ScoreCountUpDurationSeconds, reducedMotion)}";

            UpdateRankDisplay();
            UpdateRoundStatsDisplay(state);
            UpdateBadgeAndProgressionDisplay(summary);
            UpdateMissionsAndAchievements(state);

            if (_panelRoot != null)
                _panelRoot.SetActive(true);
        }

        private void UpdateRankDisplay()
        {
            if (_rankText == null) return;

            if (GlobalState.Instance == null)
            {
                _rankText.gameObject.SetActive(false);
                return;
            }

            int bestScore = GlobalState.Instance.State.BestScore;
            var rank = RankHelper.GetRankFromScore(bestScore);
            _rankText.gameObject.SetActive(true);
            // Deliberately doesn't prepend rank.Emoji — see ResultsFlow.GetBadgeCallout's doc for
            // why (no emoji glyphs in the project's TMP font, confirmed via a real PlayMode gate run).
            _rankText.text = ResultsFlow.FormatRankBadge(rank, bestScore);
            _rankText.color = rank.GetColor();
        }

        private void UpdateRoundStatsDisplay(RoundState state)
        {
            if (_maxHerdText != null) _maxHerdText.text = $"Max Herd: {state?.MaxHerdSize ?? 0}";
            if (_botsDefeatedText != null) _botsDefeatedText.text = $"Bots Defeated: {state?.BotsDefeated ?? 0}";
            if (_coinsText != null) _coinsText.text = $"+{state?.CoinsCollected ?? 0} coins";
        }

        private void UpdateBadgeAndProgressionDisplay(RoundResultSummary summary)
        {
            SetOptionalText(_badgeCalloutText, ResultsFlow.GetBadgeCallout(summary));
            SetOptionalText(_topScoresText, ResultsFlow.FormatTopScores(summary));
            SetOptionalText(_unlocksText, ResultsFlow.FormatUnlocks(summary));

            if (_nextGoalText == null) return;

            if (GlobalState.Instance != null && summary != null)
            {
                // badge (UpdateRankDisplay/ResultsFlow.FormatRankBadge) already shows rank
                // progress-to-next, so the dangle must never repeat that same number. It shows the
                // arena goal if one exists, else nothing (never falls back to the rank goal).
                var goal = NextGoalHelper.GetArenaGoalOnly(GlobalState.Instance.State, summary.Mode);
                SetOptionalText(_nextGoalText, goal.HasGoal ? goal.Text : null);
            }
            else
            {
                _nextGoalText.gameObject.SetActive(false);
            }
        }

        private void UpdateMissionsAndAchievements(RoundState state)
        {
            PopulateLines(_missionsContainer, state != null ? ResultsFlow.FormatMissionLines(state) : null, _dynamicLabelFont);
            PopulateLines(_achievementsContainer, state != null ? ResultsFlow.FormatAchievementLines(state) : null, _dynamicLabelFont);
        }

        private static void SetOptionalText(TextMeshProUGUI label, string text)
        {
            if (label == null) return;
            bool show = !string.IsNullOrEmpty(text);
            label.gameObject.SetActive(show);
            if (show) label.text = text;
        }

        private static void PopulateLines(Transform container, List<string> lines, TMP_FontAsset font)
        {
            if (container == null) return;

            for (int i = container.childCount - 1; i >= 0; i--)
                Destroy(container.GetChild(i).gameObject);

            if (lines == null) return;

            Color rowFill = StyleFactory.Panel().Fill;
            foreach (var line in lines)
            {
                var go = new GameObject(
                    "Line",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(LayoutElement));
                go.transform.SetParent(container, false);
                LayoutElement layoutElement = go.GetComponent<LayoutElement>();
                layoutElement.minHeight = 48f;
                layoutElement.preferredHeight = 48f;

                Image background = go.GetComponent<Image>();
                background.color = rowFill;
                background.raycastTarget = false;

                var labelObject = new GameObject("Label", typeof(RectTransform));
                labelObject.transform.SetParent(go.transform, false);
                RectTransform labelRect = (RectTransform)labelObject.transform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = new Vector2(12f, 6f);
                labelRect.offsetMax = new Vector2(-12f, -6f);
                var label = labelObject.AddComponent<TextMeshProUGUI>();
                label.text = line;
                label.fontSize = 20;
                label.color = Color.white;
                label.alignment = TextAlignmentOptions.Center;
                label.enableWordWrapping = true;
                label.raycastTarget = false;
                if (font != null) label.font = font;
            }
        }

        private void OnPlayAgainPressed()
        {
            var action = ResultsFlow.OnPlayAgain();
            if (action.HidePanel && _panelRoot != null)
                _panelRoot.SetActive(false);

            if (action.RequestRestart)
                _controller?.RestartRound();
        }

        /// Arena is real navigation — routed through <see cref="SceneTransition"/>'s fade (Decision
        /// Log: "fades wired EVERYWHERE"), not a raw <c>SceneManager.LoadScene</c>, the identical
        /// pattern <see cref="OnHomePressed"/> already established and
        /// <c>MainMenuController.OnTapToStart</c> got in the same wave.</summary>
        private void OnChangeArenaPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            SceneTransition.EnsureInstance().TransitionTo(SceneNames.ArenaSelect);
        }

        /// through <see cref="SceneTransition"/>'s fade (Decision Log: "fades wired EVERYWHERE"),
        /// not a raw <c>SceneManager.LoadScene</c>.</summary>
        private void OnHomePressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            SceneTransition.EnsureInstance().TransitionTo(SceneNames.MainMenu);
        }

        /// scene-flow smoke suite caught. Same real-navigation pattern as
        /// <see cref="OnHomePressed"/>/<see cref="OnChangeArenaPressed"/>.</summary>
        private void OnShopPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            SceneTransition.EnsureInstance().TransitionTo(SceneNames.SkinsShop);
        }
    }
}
