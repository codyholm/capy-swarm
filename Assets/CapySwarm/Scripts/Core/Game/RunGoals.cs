using System.Collections.Generic;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    /// <summary>
    /// round start (see <see cref="RunGoals.SelectGoals"/>). Wraps the underlying <see cref="Mission"/>
    /// rather than redefining it -- goals and results-screen missions read the SAME definitions (plan
    /// Decision Log 2026-07-11: "run goals and missions are ONE system").
    /// </summary>
    public sealed class RunGoal
    {
        public readonly Mission Mission;

        public RunGoal(Mission mission)
        {
            Mission = mission;
        }

        public string Id => Mission.Id;
        public string Title => Mission.Title;
        public MissionType Type => Mission.Type;
        public int Target => Mission.Target;

        /// <summary>One-way completion latch, set exactly once by <see cref="RunGoals.EvaluateProgress"/>
        /// when the underlying stat first crosses <see cref="Target"/>; never reverts (the stats it
        /// reads only grow during a round, so re-checking after that would be redundant, not incorrect).</summary>
        public bool Completed { get; internal set; }

        /// <summary>Live current value for this goal's stat axis. Mirrors the per-<see cref="MissionType"/>
        /// switch in <see cref="Missions.GetCompletedMissions"/> exactly -- kept as a deliberate, small
        /// duplication (that method isn't exposed as a reusable per-mission predicate) rather than
        public int CurrentValue(RoundState state) => Type switch
        {
            MissionType.Score => GameConstants.CalculateScore(state.MaxHerdSize, state.BotsDefeated),
            MissionType.BotsDefeated => state.BotsDefeated,
            MissionType.HerdSize => state.MaxHerdSize,
            MissionType.Coins => state.CoinsCollected,
            MissionType.TimeSurvived => (int)state.ElapsedTime,
            _ => 0
        };

        /// <summary>True once <see cref="CurrentValue"/> reaches <see cref="Target"/>. Equivalent to
        /// Missions.GetCompletedMissions' per-mission check -- TimeSurvived compares the raw float
        /// ElapsedTime there, but truncating it here for display doesn't change the >= crossing
        /// instant since Target is always a non-negative whole number.</summary>
        public bool IsMet(RoundState state) => CurrentValue(state) >= Target;
    }

    /// <summary>
    /// MonoBehaviour/frame-order dependency (see <c>Orchestrators.RunGoalsOrchestrator</c> for the
    /// frame-step wiring, coin-bonus application, and telemetry -- kept in a separate file so the
    /// selection/latch rules stay independently unit-testable headless). See
    /// selection rule and bonus-mechanism rationale.
    /// </summary>
    public static class RunGoals
    {
        /// <summary>Per-goal-completion coin bonus. PLACEHOLDER value -- the user ratifies real
        /// structurally correct now, tunable later without touching anything but this constant.</summary>
        public const int CompletionCoinBonus = 25;

        /// <summary>Default number of live goals selected per run.</summary>
        public const int MaxActiveGoals = 3;

        /// <summary>
        /// Deterministic, RNG-free goal selection (settled rule, plan Decision Log 2026-07-11): walk
        /// <see cref="Missions.All"/> in order, filtered by <paramref name="state"/>'s Mode/ArenaId
        /// exactly like <see cref="Missions.GetCompletedMissions"/> does, and take the first
        /// uncompleted mission per distinct <see cref="MissionType"/> axis, stopping once
        /// <paramref name="maxGoals"/> goals are chosen. Same (Mode, ArenaId, stat) inputs always
        /// produce the same goals -- no RNG draw, zero harness-determinism surface.
        /// </summary>
        public static List<RunGoal> SelectGoals(RoundState state, int maxGoals = MaxActiveGoals)
        {
            var goals = new List<RunGoal>();
            if (state == null)
                return goals;

            var usedAxes = new HashSet<MissionType>();

            foreach (var mission in Missions.All)
            {
                if (goals.Count >= maxGoals)
                    break;
                if (usedAxes.Contains(mission.Type))
                    continue;

                // Same mode/arena filter Missions.GetCompletedMissions uses.
                if (mission.Mode.HasValue && mission.Mode.Value != state.Mode)
                    continue;
                if (mission.ArenaId.HasValue && mission.ArenaId.Value != state.ArenaId)
                    continue;

                var goal = new RunGoal(mission);
                if (goal.IsMet(state))
                    continue; // this axis's first candidate is already met -- try the next mission of the SAME axis, not skipped entirely.

                usedAxes.Add(mission.Type);
                goals.Add(goal);
            }

            return goals;
        }

        /// <summary>
        /// Evaluates every not-yet-completed goal against the live <paramref name="state"/> and
        /// latches <see cref="RunGoal.Completed"/> exactly once on any that cross their threshold this
        /// call. Returns only the newly-completed goals (empty on most calls) so callers (the
        /// orchestrator) apply the coin bonus + telemetry once per completion, never once per frame.
        /// </summary>
        public static List<RunGoal> EvaluateProgress(IReadOnlyList<RunGoal> goals, RoundState state)
        {
            var newlyCompleted = new List<RunGoal>();
            if (goals == null || state == null)
                return newlyCompleted;

            foreach (var goal in goals)
            {
                if (goal.Completed)
                    continue;
                if (goal.IsMet(state))
                {
                    goal.Completed = true;
                    newlyCompleted.Add(goal);
                }
            }

            return newlyCompleted;
        }
    }
}
