using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    /// <summary>
    /// screen's "next-goal" dangle line — whichever is nearer of "N pts from &lt;next rank tier&gt;"
    /// or "N pts from unlocking &lt;next arena&gt;". Genre research backing this: the near-miss
    /// dangle at game-over is the cheapest D7/D30 retention lever.
    /// </summary>
    public readonly struct NextGoalResult
    {
        /// <summary>False when there's no goal to show (both terminal, or — for
        /// <see cref="NextGoalHelper.GetArenaGoalOnly"/> — no locked arena remains).</summary>
        public readonly bool HasGoal;

        /// <summary>The goal's display text, or null when <see cref="HasGoal"/> is false.</summary>
        public readonly string Text;

        public NextGoalResult(bool hasGoal, string text)
        {
            HasGoal = hasGoal;
            Text = text;
        }

        public static readonly NextGoalResult None = new NextGoalResult(false, null);
    }

    public static class NextGoalHelper
    {
        /// <summary>
        /// Computes the nearer of the two candidate goals for <paramref name="state"/>/<paramref name="mode"/>:
        /// (a) points from <see cref="GamePersistentState.BestScore"/> to the next <see cref="RankHelper"/>
        /// tier, and (b) points from the mode's relevant arena best to the next locked arena's
        /// <c>UnlockThreshold</c> (via <see cref="ProgressionHelper"/>). Ties prefer the rank goal
        /// (arbitrary but deterministic — the two candidates are never expected to tie in practice
        /// since they're measured on different scales). Returns <see cref="NextGoalResult.None"/> when
        /// both are terminal (Mythic rank, no locked arena remaining in this mode).
        ///
        /// General-purpose "what's the next goal" computation — NOT what the Results screen's
        /// dangle line uses (see <see cref="GetArenaGoalOnly"/>'s doc for why: the rank badge
        /// already shows rank progress, so the dangle showing it again would be a same-number-twice
        /// </summary>
        public static NextGoalResult GetNextGoal(GamePersistentState state, GameMode mode)
        {
            if (state == null) return NextGoalResult.None;

            int? rankPoints = RankHelper.GetPointsToNextRank(state.BestScore);
            string rankText = null;
            if (rankPoints.HasValue)
            {
                var nextRank = RankHelper.GetNextRank(RankHelper.GetRankFromScore(state.BestScore).Rank);
                rankText = $"{FormatPoints(rankPoints.Value)} from {RankHelper.RankTiers[nextRank.Value].Label}";
            }

            var arena = ComputeArenaGoal(state, mode);

            if (!rankPoints.HasValue && !arena.HasGoal)
                return NextGoalResult.None;

            bool pickRank = rankPoints.HasValue && (!arena.HasGoal || rankPoints.Value <= arena.Points);
            return pickRank ? new NextGoalResult(true, rankText) : new NextGoalResult(true, arena.Text);
        }

        /// <summary>
        /// THIS, not <see cref="GetNextGoal"/> — the rank badge (<c>ResultsFlow.FormatRankBadge</c>)
        /// already shows rank progress-to-next whenever the rank isn't terminal, so the dangle
        /// showing the SAME rank number again would be a redundant same-number-twice duplication.
        /// repeating the badge's number, it always shows the ARENA goal if one exists, or nothing
        /// at all (never falls back to the rank goal).
        /// </summary>
        public static NextGoalResult GetArenaGoalOnly(GamePersistentState state, GameMode mode)
        {
            var arena = ComputeArenaGoal(state, mode);
            return arena.HasGoal ? new NextGoalResult(true, arena.Text) : NextGoalResult.None;
        }

        private readonly struct ArenaGoal
        {
            public readonly bool HasGoal;
            public readonly int Points;
            public readonly string Text;

            public ArenaGoal(bool hasGoal, int points, string text)
            {
                HasGoal = hasGoal;
                Points = points;
                Text = text;
            }

            public static readonly ArenaGoal None = new ArenaGoal(false, 0, null);
        }

        private static ArenaGoal ComputeArenaGoal(GamePersistentState state, GameMode mode)
        {
            if (state == null) return ArenaGoal.None;

            var nextLockedArena = ProgressionHelper.GetNextLockedArena(state, mode);
            if (!nextLockedArena.HasValue) return ArenaGoal.None;

            ArenaId arenaId = nextLockedArena.Value;
            int index = System.Array.IndexOf(ProgressionHelper.ArenaOrder, arenaId);
            ArenaId prevArena = index > 0 ? ProgressionHelper.ArenaOrder[index - 1] : arenaId;

            int prevBest = ProgressionHelper.GetBestScore(state, prevArena, mode);
            int threshold = ProgressionHelper.GetUnlockThresholdForArcadeArena(arenaId);
            int remaining = threshold - prevBest;
            if (remaining < 0) remaining = 0;

            string text = $"{FormatPoints(remaining)} from unlocking {Arenas.BaseArenas[arenaId].DisplayName}";
            return new ArenaGoal(true, remaining, text);
        }

        private static string FormatPoints(int points) => points == 1 ? "1 pt" : $"{points} pts";
    }
}
