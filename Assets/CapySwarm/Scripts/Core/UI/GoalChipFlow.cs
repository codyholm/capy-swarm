using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    /// <summary>
    /// Pure projection of a live <see cref="RunGoal"/> into what a HUD goal chip
    /// displays -- the goal-chip analog of <c>Orchestrators.HudOrchestrator</c>'s <c>HudState</c>, kept
    /// engine/MonoBehaviour-free so the title/progress-text/completed rules stay EditMode-testable
    /// without a Canvas. <see cref="GoalChipsController"/> is the only caller; per-chip celebration
    /// TIMING (the one-shot emphasis on the frame a goal completes) is necessarily stateful across
    /// frames and lives on that MonoBehaviour instead -- mirrors how
    /// <c>AbilityChoiceOverlayController</c> keeps its own entrance-stagger clock as instance state
    /// rather than pushing it into a pure helper.
    /// </summary>
    public readonly struct GoalChipViewModel
    {
        public readonly string Title;
        public readonly string ProgressText;
        public readonly bool Completed;

        public GoalChipViewModel(string title, string progressText, bool completed)
        {
            Title = title;
            ProgressText = progressText;
            Completed = completed;
        }
    }

    public static class GoalChipFlow
    {
        /// <summary>Projects one goal's live state into display data. Null-tolerant on both arguments
        /// (defensive -- <see cref="GoalChipsController"/> guards the same way every other RoundState
        /// consumer in this codebase does) so a chip never throws mid-round.</summary>
        public static GoalChipViewModel Project(RunGoal goal, RoundState state)
        {
            if (goal == null)
                return new GoalChipViewModel(string.Empty, string.Empty, false);

            if (goal.Completed)
                // ASCII-only copy -- the shipped LiberationSans SDF atlas renders non-ASCII as tofu
                // boxes. The bonus value itself lives in RunGoals.CompletionCoinBonus.
                return new GoalChipViewModel(goal.Title, $"DONE +{RunGoals.CompletionCoinBonus} coins", true);

            int current = state != null ? goal.CurrentValue(state) : 0;
            return new GoalChipViewModel(goal.Title, $"{current}/{goal.Target}", false);
        }

        /// <summary>Combines a projected view into the chip's single TMP label string (mirrors
        /// <c>AbilityCardView</c>'s own combined-multi-line-label convention).</summary>
        public static string FormatLabel(GoalChipViewModel view) => $"{view.Title}\n{view.ProgressText}";
    }
}
