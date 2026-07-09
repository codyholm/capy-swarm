using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Config;
using CapySwarm.Game;
using CapySwarm.Game.Abilities;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [Serializable]
    public sealed class AbilityCardView
    {
        public Button Button;
        public TextMeshProUGUI Label;
        public CanvasGroup Group;

        public void SetRevealed(bool revealed)
        {
            if (Group != null)
                Group.alpha = revealed ? 1f : 0f;
        }
    }

    [DisallowMultipleComponent]
    public sealed class AbilityChoiceOverlayController : MonoBehaviour
    {
        private const float CardStaggerSeconds = 0.05f;

        [Header("Wiring")]
        [SerializeField] private GameController _controller;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private AbilityCardView[] _cards = Array.Empty<AbilityCardView>();
        [SerializeField] private Button _rerollButton;
        [SerializeField] private TextMeshProUGUI _rerollStatusText;

        private readonly List<AbilityId> _choices = new List<AbilityId>();
        private RoundState _state;
        private AbilityChoiceOverlayOptions _currentOptions = AbilityChoiceOverlayOptions.Default;
        private float _elapsedUnscaled;
        private bool _visible;

        /// <summary>True while the panel is showing (a choice is in progress). Test/inspection seam,
        /// mirrors <see cref="PauseMenu.IsOpen"/>.</summary>
        public bool IsVisible => _visible;

        /// <summary>The choices currently displayed, in card order — test/inspection seam.</summary>
        public IReadOnlyList<AbilityId> CurrentChoices => _choices;

        private void Awake()
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];
                if (card?.Button == null)
                    continue;

                int index = i; // capture per-iteration, not the shared loop variable
                card.Button.onClick.AddListener(() => OnCardPressed(index));
            }

            if (_rerollButton != null)
                _rerollButton.onClick.AddListener(OnRerollPressed);

            if (_panelRoot != null)
                _panelRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _cards.Length; i++)
                _cards[i]?.Button?.onClick.RemoveAllListeners();

            if (_rerollButton != null)
                _rerollButton.onClick.RemoveListener(OnRerollPressed);
        }

        private void Update()
        {
            if (!_visible)
                return;

            TickUnscaled(Time.unscaledDeltaTime);
        }

        /// <summary>Advances the overlay's unscaled entrance/auto-pick clock. Exposed as its own method
        /// (rather than living only inside <see cref="Update"/>) so PlayMode tests can drive the 20s
        /// auto-pick deadline directly instead of waiting 20 real seconds per assertion.</summary>
        public void TickUnscaled(float unscaledDeltaTime)
        {
            if (!_visible)
                return;

            _elapsedUnscaled += Mathf.Max(0f, unscaledDeltaTime);
            ApplyCardReveal();

            // 20s interactive one — EXCEPT for a DemoLab-opened overlay (openedInteractively, review fix
            // SHOULD-FIX 5), which always gets the real deadline so a dev can actually read/click the
            // cards. See AbilityChoiceFlow.GetAutoPickSeconds's doc comment.
            float autoPickSeconds = AbilityChoiceFlow.GetAutoPickSeconds(
                DemoMode.IsEnabled(), _currentOptions.ShowRerollButton, GameConstants.BattleAbilityAutoPickSeconds);
            if (AbilityChoiceFlow.ShouldAutoPick(_elapsedUnscaled, autoPickSeconds))
                AutoPick();
        }

        public void ShowChoices(IReadOnlyList<AbilityId> choices, RoundState state, AbilityChoiceOverlayOptions options)
        {
            _choices.Clear();
            if (choices != null)
                _choices.AddRange(choices);
            _state = state;
            options ??= AbilityChoiceOverlayOptions.Default;
            _currentOptions = options;

            for (int i = 0; i < _cards.Length; i++)
                ApplyCardContent(i);

            SetRerollButtonVisible(options.ShowRerollButton);
            if (_rerollStatusText != null)
                _rerollStatusText.text = string.Empty;

            _elapsedUnscaled = 0f;
            _visible = true;
            if (_panelRoot != null)
                _panelRoot.SetActive(true);

            ApplyCardReveal();
        }

        public void HideOverlay()
        {
            _visible = false;
            _currentOptions = AbilityChoiceOverlayOptions.Default;
            if (_panelRoot != null)
                _panelRoot.SetActive(false);
        }


        private void ApplyCardContent(int index)
        {
            var card = _cards[index];
            if (card?.Label == null)
                return;

            if (index >= _choices.Count)
            {
                if (card.Button != null)
                    card.Button.interactable = false;
                card.Label.text = "-";
                return;
            }

            AbilityId id = _choices[index];
            AbilityCatalog.Definitions.TryGetValue(id, out AbilityDefinition def);

            if (card.Button != null)
                card.Button.interactable = true;

            string name = def?.Name ?? id.ToString();
            string desc = def?.Description ?? string.Empty;
            int currentTier = _state != null ? AbilityChoiceSystem.GetTier(_state, id) : 0;
            int nextTier = currentTier + 1;
            int maxTier = def?.MaxTier ?? 1;
            string nextSummary = GetTierSummary(def, nextTier);

            string tierText = currentTier <= 0
                ? $"[0/{maxTier}] New: {nextSummary}"
                : $"[{currentTier}/{maxTier}] Next: {nextSummary}";

            card.Label.text = $"{name}\n{desc}\n{tierText}";
        }

        private static string GetTierSummary(AbilityDefinition definition, int tier)
        {
            if (definition?.Tiers == null || definition.Tiers.Count == 0)
                return "Tier up";

            int index = Mathf.Clamp(tier, 1, definition.Tiers.Count) - 1;
            string summary = definition.Tiers[index].Summary;
            return string.IsNullOrWhiteSpace(summary) ? "Tier up" : summary;
        }

        private void ApplyCardReveal()
        {
            for (int i = 0; i < _cards.Length; i++)
                _cards[i]?.SetRevealed(AbilityChoiceFlow.IsCardRevealed(i, _elapsedUnscaled, CardStaggerSeconds));
        }

        private void SetRerollButtonVisible(bool show)
        {
            if (_rerollButton == null)
                return;

            _rerollButton.gameObject.SetActive(show);
            _rerollButton.interactable = show;
        }

        // ==================== input ====================

        private void OnCardPressed(int index)
        {
            if (index < 0 || index >= _choices.Count)
                return;

            AudioManager.Instance?.PlaySFX(SFX.ButtonClick);
            _controller?.PickAbility(_choices[index]);
        }

        private void OnRerollPressed()
        {
            AudioManager.Instance?.PlaySFX(SFX.ButtonClick);
            AbilityRerollResult result = _controller?.RequestAbilityReroll();
            if (result == null)
                return;

            if (!result.Success && _rerollStatusText != null)
                _rerollStatusText.text = result.FailureReason;
        }

        private void AutoPick()
        {
            if (_choices.Count == 0)
                return;

            AbilityId id = _choices[AbilityChoiceFlow.AutoPickIndex];
            AudioManager.Instance?.PlaySFX(SFX.ButtonClick);
            // Stop ticking BEFORE the pick cascades back through HideOverlay — PickAbility below calls
            // straight back into HideOverlay synchronously (re-entrancy guard, not a real race: Unity
            // is single-threaded, but this keeps AutoPick from firing twice if HideOverlay is ever
            // deferred by a future change).
            _visible = false;
            _controller?.PickAbility(id);
        }
    }
}
