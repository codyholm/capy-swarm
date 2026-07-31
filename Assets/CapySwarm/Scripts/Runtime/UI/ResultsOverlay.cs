using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [System.Serializable]
    internal sealed class ResultsTopScoreRowView
    {
        public GameObject Root;
        public TextMeshProUGUI PositionText;
        public TextMeshProUGUI ScoreText;
        public TextMeshProUGUI FinishedMarkerText;
    }

    /// <summary>
    /// Presents the completed-round score, ranking, rewards, progression, and replay or exit actions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResultsOverlay : MonoBehaviour
    {
        private const float ScoreCountUpDurationSeconds = 1.0f;

        private sealed class OptionalCardLayoutState
        {
            private readonly GameObject _root;
            private readonly LayoutElement _layoutElement;
            private readonly Graphic _frame;
            private readonly float _expandedMinHeight;
            private readonly float _expandedPreferredHeight;

            internal OptionalCardLayoutState(GameObject root)
            {
                _root = root;
                if (_root == null)
                    return;

                _layoutElement = _root.GetComponent<LayoutElement>();
                _frame = _root.GetComponent<Graphic>();
                if (_layoutElement != null)
                {
                    _expandedMinHeight = _layoutElement.minHeight;
                    _expandedPreferredHeight = _layoutElement.preferredHeight;
                }

                _root.SetActive(true);
            }

            internal void SetPopulated(bool populated)
            {
                if (_root == null)
                    return;

                _root.SetActive(true);
                if (_frame != null)
                    _frame.enabled = populated;
                if (_layoutElement != null)
                {
                    _layoutElement.minHeight = populated ? _expandedMinHeight : 0f;
                    _layoutElement.preferredHeight = populated ? _expandedPreferredHeight : 0f;
                }
            }
        }

        [Header("Wiring")]
        [SerializeField] private GameController _controller;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private TextMeshProUGUI _scoreText;
        [SerializeField] private RankBadge _rankBadge;
        [SerializeField] private TextMeshProUGUI _maxHerdText;
        [SerializeField] private TextMeshProUGUI _botsDefeatedText;
        [SerializeField] private TextMeshProUGUI _coinsText;
        [SerializeField] private TextMeshProUGUI _badgeCalloutText;
        [SerializeField] private GameObject _topScoresRoot;
        [SerializeField] private TextMeshProUGUI _topScoresHeading;
        [SerializeField] private ResultsTopScoreRowView[] _topScoreRows =
            System.Array.Empty<ResultsTopScoreRowView>();
        [SerializeField] private GameObject _unlocksRoot;
        [SerializeField] private TextMeshProUGUI _unlocksText;
        [SerializeField] private TextMeshProUGUI _nextGoalText;
        [SerializeField] private Transform _missionsContainer;
        [SerializeField] private Transform _achievementsContainer;
        [SerializeField] private Button _playAgainButton;
        [SerializeField] private Button _changeArenaButton;
        [SerializeField] private Button _homeButton;
        [SerializeField] private Button _shopButton;

        // Dynamically-created mission/achievement labels (PopulateLines) need an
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
        private OptionalCardLayoutState _topScoresLayoutState;
        private OptionalCardLayoutState _unlocksLayoutState;

        private void Awake()
        {
            _topScoresLayoutState = new OptionalCardLayoutState(_topScoresRoot);
            _unlocksLayoutState = new OptionalCardLayoutState(_unlocksRoot);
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
            int finalScore = summary?.FinalScore
                ?? state?.FinalScore
                ?? GameConstants.CalculateScore(state?.MaxHerdSize ?? 0, state?.BotsDefeated ?? 0);
            var action = ResultsFlow.OnRoundEnded(finalScore);
            if (!action.ShowPanel)
                return;

            // Route through the AnimationSettings facade instead of reading GlobalState directly,
            // closing a reduced-motion gap.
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
            if (_rankBadge == null) return;

            if (GlobalState.Instance == null)
            {
                _rankBadge.gameObject.SetActive(false);
                return;
            }

            _rankBadge.SetRank(RankHelper.GetProgress(GlobalState.Instance.State.BestScore));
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
            UpdateTopScoresDisplay(summary);
            bool showUnlocks = SetOptionalText(_unlocksText, ResultsFlow.FormatUnlocks(summary));
            _unlocksLayoutState.SetPopulated(showUnlocks);

            if (_nextGoalText == null) return;

            if (GlobalState.Instance != null && summary != null)
            {
                // GetArenaGoalOnly, NOT GetNextGoal - the shared RankBadge already shows
                // rank progress-to-next, so the dangle must never repeat that same number. It shows
                // the arena goal if one exists, else nothing (never falls back to the rank goal).
                var goal = NextGoalHelper.GetArenaGoalOnly(GlobalState.Instance.State, summary.Mode);
                SetOptionalText(_nextGoalText, goal.HasGoal ? goal.Text : null);
            }
            else
            {
                _nextGoalText.gameObject.SetActive(false);
            }
        }

        private void UpdateTopScoresDisplay(RoundResultSummary summary)
        {
            if (_topScoresHeading != null)
                _topScoresHeading.gameObject.SetActive(false);
            if (_topScoreRows != null)
            {
                foreach (ResultsTopScoreRowView rowView in _topScoreRows)
                {
                    if (rowView?.Root != null)
                        rowView.Root.SetActive(false);
                    if (rowView?.FinishedMarkerText != null)
                        rowView.FinishedMarkerText.gameObject.SetActive(false);
                }
            }

            ResultsTopScoresPresentation? presentation =
                ResultsFlow.GetTopScoresPresentation(summary);
            if (!presentation.HasValue)
            {
                _topScoresLayoutState.SetPopulated(false);
                return;
            }

            _topScoresLayoutState.SetPopulated(true);
            if (_topScoresHeading != null)
            {
                _topScoresHeading.text = presentation.Value.Heading;
                _topScoresHeading.gameObject.SetActive(true);
            }
            if (_topScoreRows == null)
                return;

            IReadOnlyList<ResultsTopScoreRow> rows = presentation.Value.Rows;
            int visibleRowCount = rows.Count < _topScoreRows.Length
                ? rows.Count
                : _topScoreRows.Length;
            for (int index = 0; index < visibleRowCount; index++)
            {
                ResultsTopScoreRowView rowView = _topScoreRows[index];
                if (rowView == null)
                    continue;

                ResultsTopScoreRow row = rows[index];
                if (rowView.PositionText != null)
                    rowView.PositionText.text = $"#{row.Position}";
                if (rowView.ScoreText != null)
                    rowView.ScoreText.text = row.Score.ToString();
                if (rowView.FinishedMarkerText != null)
                {
                    rowView.FinishedMarkerText.text = "THIS RUN";
                    rowView.FinishedMarkerText.gameObject.SetActive(row.IsFinishedRun);
                }
                if (rowView.Root != null)
                    rowView.Root.SetActive(true);
            }
        }

        private void UpdateMissionsAndAchievements(RoundState state)
        {
            PopulateLines(_missionsContainer, state != null ? ResultsFlow.FormatMissionLines(state) : null, _dynamicLabelFont);
            PopulateLines(_achievementsContainer, state != null ? ResultsFlow.FormatAchievementLines(state) : null, _dynamicLabelFont);
        }

        private static bool SetOptionalText(TextMeshProUGUI label, string text)
        {
            if (label == null) return false;
            bool show = !string.IsNullOrEmpty(text);
            label.gameObject.SetActive(show);
            if (show) label.text = text;
            return show;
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
                // Explicit font (else TMP falls back to TMP_Settings.defaultFontAsset).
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

        /// <summary>Change Arena is real navigation — routed through <see cref="SceneTransition"/>'s
        /// fade, not a raw <c>SceneManager.LoadScene</c>, the identical pattern
        /// <see cref="OnHomePressed"/> and <c>MainMenuController.OnTapToStart</c> use.</summary>
        private void OnChangeArenaPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            SceneTransition.EnsureInstance().TransitionTo(SceneNames.ArenaSelect);
        }

        /// <summary>Home is real navigation — routed through <see cref="SceneTransition"/>'s fade,
        /// not a raw <c>SceneManager.LoadScene</c>.</summary>
        private void OnHomePressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            SceneTransition.EnsureInstance().TransitionTo(SceneNames.MainMenu);
        }

        /// <summary>Real navigation to SkinsShop.unity, same pattern as
        /// <see cref="OnHomePressed"/>/<see cref="OnChangeArenaPressed"/>. This button was left on the
        /// pre-SkinsShop <c>RequestSceneChange</c> stub long after that scene shipped — a gap the
        /// scene-flow smoke suite caught.</summary>
        private void OnShopPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            SceneTransition.EnsureInstance().TransitionTo(SceneNames.SkinsShop);
        }
    }
}
