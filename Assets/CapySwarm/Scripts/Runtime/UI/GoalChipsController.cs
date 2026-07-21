using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    /// <summary>
    /// One goal chip's wired uGUI surface -- display-only (see class doc on
    /// <see cref="GoalChipsController"/> for why it is deliberately NOT a
    /// <see cref="UnityEngine.UI.Selectable"/>): a background <see cref="Image"/> the controller
    /// re-tints (normal / completed / briefly-celebrating) and a single combined title+progress TMP
    /// label, matching <c>AbilityCardView</c>'s combined-label convention.
    /// </summary>
    [Serializable]
    public sealed class GoalChipView
    {
        public GameObject Root;
        public TextMeshProUGUI Label;
        public Image Background;
    }

    /// <summary>
    /// Surfaces <see cref="GameController.ActiveGoals"/> (up to 3, Endless-only --
    /// empty in Arcade, per <c>Orchestrators.RunGoalsOrchestrator</c>'s own mode guard) as compact HUD
    /// chips. Follows the same thin-shell-reads-live-state-every-frame convention as
    /// <see cref="HUDController"/> (no intra-frame pokes) rather than a pure HudState-style projection
    /// struct, because a chip also needs to remember its OWN presentation-only celebration timing
    /// across frames -- the one thing that can't be pure. <see cref="GoalChipFlow"/> holds everything
    /// that CAN be pure (title/progress-text/completed formatting).
    ///
    /// One-frame lag (by design -- not a bug to fix): goal completion
    /// is latched by <c>RunGoalsOrchestrator.Tick</c> at frame step 3b, right after HUD projection
    /// (step 3) but several steps before that SAME frame's collisions (step 10) actually cause the
    /// stat crossing. A chip's "just completed" celebration therefore reads true one physics tick after
    /// the collision that earned it -- identical to the existing HUD's own coin/herd/score counters,
    /// which read <see cref="RoundState"/> at that same step-3 instant.
    ///
    /// Deliberately NOT interactive: chips carry no <see cref="UnityEngine.UI.Selectable"/> component
    /// (Button/Toggle/etc.), so the repo's touch-target audit (<c>TouchTargetAudit</c>, which only
    /// walks Selectables) never needs to size them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GoalChipsController : MonoBehaviour
    {
        /// <summary>How long a chip shows the brighter "just completed" emphasis tint before settling
        /// into its steady completed tint. Routed through
        /// <see cref="AnimationSettings.GetDuration"/> so reduced motion skips the emphasis entirely
        /// (the class's own "eliminate, don't halve" contract) and a chip snaps straight to its steady
        /// completed tint instead.</summary>
        private const float CelebrationSeconds = 0.6f;

        // Tints still awaiting a ratified palette, alongside the evolution frame tints -- see
        // AbilityChoiceOverlayController's Evolution1FrameTint/Evolution2FrameTint precedent for the
        // same "builder constructs a neutral surface, the runtime controller owns the activated
        // colors" split).
        private static readonly Color NormalColor = new Color(0f, 0f, 0f, 0.35f); // matches TopBar's own bar tint
        private static readonly Color CompletedColor = new Color(0.16f, 0.5f, 0.22f, 0.55f);
        private static readonly Color CelebratingColor = new Color(0.35f, 0.85f, 0.35f, 0.8f);

        [Header("Wiring")]
        [SerializeField] private GameController _controller;
        [SerializeField] private GoalChipView[] _chips = Array.Empty<GoalChipView>();

        // Per-chip-SLOT celebration state, indexed the same as _chips. Lazily (re)sized by
        // EnsureCapacity rather than in Awake -- a MonoBehaviour's Awake runs at AddComponent time,
        // before a reflection-driven test (or the builder's own SerializedObject wiring pass) has
        // populated _chips, which would size these to 0 and desync from _chips.Length forever.
        private RunGoal[] _lastSeenGoal = Array.Empty<RunGoal>();
        private bool[] _celebrated = Array.Empty<bool>();
        private float[] _celebrationRemaining = Array.Empty<float>();

        private void Update()
        {
            if (_controller == null)
                return;

            Tick(_controller.ActiveGoals, _controller.Context?.State, Time.deltaTime);
        }

        /// <summary>The actual per-frame refresh logic, factored out of <see cref="Update"/> (mirrors
        /// <c>AbilityChoiceOverlayController.TickUnscaled</c>'s split) so tests can drive it directly
        /// with an explicit <paramref name="deltaTime"/> instead of waiting on real frames.</summary>
        public void Tick(IReadOnlyList<RunGoal> goals, RoundState state, float deltaTime)
        {
            EnsureCapacity();

            for (int i = 0; i < _chips.Length; i++)
            {
                GoalChipView chip = _chips[i];
                if (chip?.Root == null)
                    continue;

                RunGoal goal = goals != null && i < goals.Count ? goals[i] : null;
                if (goal == null)
                {
                    chip.Root.SetActive(false);
                    ResetSlot(i);
                    continue;
                }

                chip.Root.SetActive(true);

                // A fresh round (or a different goal landing in this slot) produces a brand-new RunGoal
                // instance -- RunGoalsOrchestrator.SelectFor rebuilds its list from scratch every round
                // start. Reference inequality is exactly the "this chip's goal changed" reset signal;
                // no explicit round-start event/hook needed.
                if (!ReferenceEquals(_lastSeenGoal[i], goal))
                {
                    _lastSeenGoal[i] = goal;
                    _celebrated[i] = false;
                    _celebrationRemaining[i] = 0f;
                }

                GoalChipViewModel view = GoalChipFlow.Project(goal, state);
                if (chip.Label != null)
                    chip.Label.text = GoalChipFlow.FormatLabel(view);

                if (view.Completed && !_celebrated[i])
                {
                    _celebrated[i] = true;
                    _celebrationRemaining[i] = AnimationSettings.GetDuration(CelebrationSeconds);
                }

                // Decrement BEFORE branching on it -- the tick where the timer reaches exactly 0 must
                // already show the settled color, not one extra frame of the celebrating tint.
                _celebrationRemaining[i] = Mathf.Max(0f, _celebrationRemaining[i] - Mathf.Max(0f, deltaTime));

                if (_celebrationRemaining[i] > 0f)
                {
                    SetBackground(chip, CelebratingColor);
                }
                else
                {
                    SetBackground(chip, view.Completed ? CompletedColor : NormalColor);
                }
            }
        }

        private void EnsureCapacity()
        {
            int n = _chips.Length;
            if (_lastSeenGoal.Length == n)
                return;

            _lastSeenGoal = new RunGoal[n];
            _celebrated = new bool[n];
            _celebrationRemaining = new float[n];
        }

        private void ResetSlot(int index)
        {
            _lastSeenGoal[index] = null;
            _celebrated[index] = false;
            _celebrationRemaining[index] = 0f;
        }

        private static void SetBackground(GoalChipView chip, Color color)
        {
            if (chip.Background != null)
                chip.Background.color = color;
        }
    }
}
