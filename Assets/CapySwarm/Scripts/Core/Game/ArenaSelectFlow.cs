using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public enum ArenaSwipeDirection
    {
        None,
        Previous,
        Next,
    }

    /// <summary>
    /// Pure logic for the ArenaSelect screen — carousel index math and the two engine-agnostic,
    /// portable-as-is helpers <c>ArenaCard.cs</c> needs: difficulty-star text and the
    /// unlocked/locked decision (which mode's progression rules apply).
    /// Kept UI-framework-free (no TMP/GameObject) so it's EditMode-testable without a scene, matching
    /// the established RankHelper/ResultsFlow/NextGoalHelper convention in this codebase — the
    /// MonoBehaviour shell (<c>ArenaSelectController</c>/<c>ArenaCard</c>) is glue + side effects only.
    /// </summary>
    public static class ArenaSelectFlow
    {
        public const float SwipeThresholdPx = 60f;
        public const float SwipeHorizontalDominance = 2f;

        public static string GetDifficultyText(ArenaDifficulty difficulty)
        {
            return difficulty switch
            {
                ArenaDifficulty.Easy => "* EASY",
                ArenaDifficulty.Normal => "** NORMAL",
                ArenaDifficulty.Hard => "*** HARD",
                _ => "NORMAL",
            };
        }

        /// <summary>Which progression rule set applies — Arcade is dev-only (ProgressionHelper's own
        /// doc: "not player-facing"), but the check still needs to route correctly since ModeToggle,
        /// while hidden from players, remains reachable via the dev menu.
        ///
        /// <see cref="GamePersistentState.UnlockedArenaIds"/> is checked FIRST, as an unconditional
        /// override — <see cref="GlobalState.UnlockArena"/> (the dev menu's
        /// "Unlock All Arenas" button) only ever appends to this list, and nothing else in the game
        /// writes to it, so this short-circuit is a pure addition for ordinary players
        /// (whose list stays at its default single-entry state) while making the dev button actually
        /// unlock the carousel it was meant to. <see cref="ProgressionHelper"/>'s score-derived
        /// predicates are otherwise untouched.</summary>
        public static bool IsArenaUnlocked(GamePersistentState state, ArenaId arenaId, GameMode mode)
        {
            if (state == null)
                return arenaId == ProgressionHelper.ArenaOrder[0];

            if (state.UnlockedArenaIds != null && state.UnlockedArenaIds.Contains(arenaId))
                return true;

            return mode == GameMode.Arcade
                ? ProgressionHelper.IsArcadeArenaUnlocked(state, arenaId)
                : ProgressionHelper.IsEndlessArenaUnlocked(state, arenaId);
        }

        /// <summary>
        /// The arena list Arena Select actually walks, for either developer-flag state. Indices
        /// 0..5 are always <see cref="ProgressionHelper.ArenaOrder"/>'s six entries, copied — never
        /// referenced — into a fresh array, so no caller can mutate the progression source of truth
        /// through the result. <see cref="ArenaId.SpriteShowcase"/> is appended as a final, seventh
        /// entry only when <paramref name="includeSpriteShowcase"/> is true. <see
        /// cref="ProgressionHelper.ArenaOrder"/> itself is deliberately left untouched: it stays the
        /// unlock chain, while this is the carousel's own derived list.
        /// </summary>
        public static ArenaId[] GetVisibleArenas(bool includeSpriteShowcase)
        {
            var order = ProgressionHelper.ArenaOrder;
            var visible = new ArenaId[order.Length + (includeSpriteShowcase ? 1 : 0)];
            for (int i = 0; i < order.Length; i++)
                visible[i] = order[i];
            if (includeSpriteShowcase)
                visible[order.Length] = ArenaId.SpriteShowcase;
            return visible;
        }

        /// <summary>Index of <paramref name="arenaId"/> within <paramref name="arenas"/>, or 0 when
        /// <paramref name="arenaId"/> is absent, or <paramref name="arenas"/> is null or empty
        /// (defensive default — the carousel should never fail to show something). This default is
        /// what makes a shrinking list safe: when an arena drops out of the visible list (the
        /// SpriteShowcase card disappearing as its dev flag turns off), the caller re-anchors to the
        /// first entry instead of holding an index that is now out of range.</summary>
        public static int IndexOfArena(ArenaId[] arenas, ArenaId arenaId)
        {
            if (arenas == null || arenas.Length == 0) return 0;

            for (int i = 0; i < arenas.Length; i++)
            {
                if (arenas[i] == arenaId)
                    return i;
            }
            return 0;
        }

        /// <summary>Wrapping "next" index shared by arrow and swipe carousel navigation.</summary>
        public static int NextIndex(int currentIndex, int count)
        {
            if (count <= 0) return 0;
            return (currentIndex + 1) % count;
        }

        /// <summary>Wrapping "previous" index.</summary>
        public static int PreviousIndex(int currentIndex, int count)
        {
            if (count <= 0) return 0;
            return (currentIndex - 1 + count) % count;
        }

        /// <summary>Classifies a release delta in screen pixels. Horizontal movement must meet the
        /// threshold and be strictly more than twice the vertical movement.</summary>
        public static ArenaSwipeDirection GetSwipeDirection(float deltaX, float deltaY)
        {
            float absoluteX = System.Math.Abs(deltaX);
            float absoluteY = System.Math.Abs(deltaY);
            if (absoluteX < SwipeThresholdPx ||
                absoluteX <= absoluteY * SwipeHorizontalDominance)
            {
                return ArenaSwipeDirection.None;
            }

            return deltaX < 0f
                ? ArenaSwipeDirection.Next
                : ArenaSwipeDirection.Previous;
        }
    }
}
