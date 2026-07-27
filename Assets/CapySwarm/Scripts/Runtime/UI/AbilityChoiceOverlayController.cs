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
        public Image Frame;
        public TextMeshProUGUI Header;

        public void SetRevealed(bool revealed)
        {
            if (Group != null)
                Group.alpha = revealed ? 1f : 0f;
        }

        /// <summary>Shows/tints the evolution frame and header, or hides both -- called once per
        /// <c>ApplyCardContent</c> pass so a card that WAS an evolution pick before a reroll/reshuffle
        /// correctly resets when its new content is a normal (non-boundary) tier.</summary>
        public void SetEvolutionTreatment(bool isEvolution, Color frameTint)
        {
            if (Frame != null)
            {
                Frame.gameObject.SetActive(isEvolution);
                if (isEvolution)
                    Frame.color = frameTint;
            }

            if (Header != null)
                Header.gameObject.SetActive(isEvolution);
        }
    }

    [DisallowMultipleComponent]
    public sealed class AbilityChoiceOverlayController : MonoBehaviour
    {
        private const float CardStaggerSeconds = 0.05f;

        // Evolution-card frame tints, distinct per stage so a tier-3 (Evolution 1) and tier-5
        // (Evolution 2) pick read differently at a glance. GameSceneBuilder.BuildAbilityCard only
        // builds the frame hidden/untinted -- these "activated" values are the runtime UI's own data,
        // not the (Editor-only) builder's, since AbilityChoiceOverlayController.SetEvolutionTreatment
        // is what applies them.
        private static readonly Color Evolution1FrameTint = new Color(0.35f, 0.55f, 1f, 0.55f);
        private static readonly Color Evolution2FrameTint = new Color(1f, 0.65f, 0.15f, 0.6f);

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

            // Demo/headless runs use a near-instant auto-pick deadline instead of the real
            // 20s interactive one — EXCEPT for a DemoLab-opened overlay (openedInteractively), which
            // always gets the real deadline so a dev can actually read/click the cards.
            // See AbilityChoiceFlow.GetAutoPickSeconds's doc comment.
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
                card.SetEvolutionTreatment(false, default);
                return;
            }

            AbilityId id = _choices[index];
            AbilityCatalog.Definitions.TryGetValue(id, out AbilityDefinition def);

            if (card.Button != null)
                card.Button.interactable = true;

            string desc = def?.Description ?? string.Empty;
            int currentTier = _state != null ? AbilityChoiceSystem.GetTier(_state, id) : 0;
            int nextTier = currentTier + 1;
            int maxTier = def?.MaxTier ?? 1;
            AbilityTierDefinition nextTierDef = GetTierDefinition(def, nextTier);
            string nextSummary = GetTierSummary(nextTierDef);

            // A tier-3 or tier-5 pick that crosses a stage boundary on an ability the player
            // already owns (DidCrossStageBoundary excludes fresh grants) renders as an evolution card
            // instead of a normal one. Guarded on StageName being populated too, so missing catalog
            // data degrades to the normal rendering rather than a blank "EVOLVE: —" line.
            bool isEvolution = AbilityChoiceSystem.DidCrossStageBoundary(currentTier, nextTier)
                && !string.IsNullOrWhiteSpace(nextTierDef?.StageName);

            if (isEvolution)
            {
                string stageName = nextTierDef.StageName;
                int stage = AbilityChoiceSystem.GetStageForTier(nextTier);
                Color frameTint = stage >= 2 ? Evolution2FrameTint : Evolution1FrameTint;
                card.SetEvolutionTreatment(true, frameTint);

                // ASCII-only copy (LiberationSans SDF's default atlas has caused "tofu" glyph bugs for
                // non-ASCII punctuation before) -- a plain hyphen instead of an em dash.
                card.Label.text = $"{stageName}\n{desc}\nEVOLVE: {stageName} - {nextSummary}";
                return;
            }

            card.SetEvolutionTreatment(false, default);
            string name = def?.Name ?? id.ToString();
            string tierText = currentTier <= 0
                ? $"[0/{maxTier}] New: {nextSummary}"
                : $"[{currentTier}/{maxTier}] Next: {nextSummary}";

            card.Label.text = $"{name}\n{desc}\n{tierText}";
        }

        private static AbilityTierDefinition GetTierDefinition(AbilityDefinition definition, int tier)
        {
            if (definition?.Tiers == null || definition.Tiers.Count == 0)
                return null;

            int index = Mathf.Clamp(tier, 1, definition.Tiers.Count) - 1;
            return definition.Tiers[index];
        }

        private static string GetTierSummary(AbilityTierDefinition tierDef)
        {
            string summary = tierDef?.Summary;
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

            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            _controller?.PickAbility(_choices[index]);
        }

        private void OnRerollPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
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
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            // Stop ticking BEFORE the pick cascades back through HideOverlay — PickAbility below calls
            // straight back into HideOverlay synchronously (re-entrancy guard, not a real race: Unity
            // is single-threaded, but this keeps AutoPick from firing twice if HideOverlay is ever
            // deferred by a future change).
            _visible = false;
            _controller?.PickAbility(id);
        }
    }
}
