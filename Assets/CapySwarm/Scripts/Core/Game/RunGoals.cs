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
            MissionType.Coins => state.CoinPickupsCollected,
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
    /// Pure seeded selection, progress, and completion-latch logic with no MonoBehaviour or
    /// frame-order dependency. Runtime owns the shared random stream, coin-bonus application, and
    /// telemetry so these rules remain independently testable headless.
    /// </summary>
    public static class RunGoals
    {
        /// <summary>Per-goal-completion coin bonus. PLACEHOLDER value -- the user ratifies real
        /// structurally correct now, tunable later without touching anything but this constant.</summary>
        public const int CompletionCoinBonus = 25;

        /// <summary>Default number of live goals selected per run.</summary>
        public const int MaxActiveGoals = 3;

        /// <summary>
        /// Builds one eligible, unmet candidate per <see cref="MissionType"/> in catalog order, then
        /// selects distinct axes without replacement from the caller's deterministic random stream.
        /// Mode and arena eligibility match <see cref="Missions.GetCompletedMissions"/>.
        /// </summary>
        public static List<RunGoal> SelectGoals(
            RoundState state,
            System.Random rng,
            int maxGoals = MaxActiveGoals)
        {
            return SelectGoalsFromCatalog(state, rng, Missions.All, maxGoals);
        }

        internal static List<RunGoal> SelectGoalsFromCatalog(
            RoundState state,
            System.Random rng,
            IReadOnlyList<Mission> missions,
            int maxGoals)
        {
            var goals = new List<RunGoal>();
            if (state == null || maxGoals <= 0)
                return goals;

            var candidates = new List<Mission>();
            var usedAxes = new HashSet<MissionType>();

            foreach (var mission in missions)
            {
                if (usedAxes.Contains(mission.Type))
                    continue;

                if (mission.Mode.HasValue && mission.Mode.Value != state.Mode)
                    continue;
                if (mission.ArenaId.HasValue && mission.ArenaId.Value != state.ArenaId)
                    continue;

                var goal = new RunGoal(mission);
                if (goal.IsMet(state))
                    continue; // this axis's first candidate is already met -- try the next mission of the SAME axis, not skipped entirely.

                usedAxes.Add(mission.Type);
                candidates.Add(mission);
            }

            int selectedCount = System.Math.Min(maxGoals, candidates.Count);
            for (int i = 0; i < selectedCount; i++)
            {
                int j = rng.Next(i, candidates.Count);
                Mission selected = candidates[j];
                candidates[j] = candidates[i];
                candidates[i] = selected;
                goals.Add(new RunGoal(candidates[i]));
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
