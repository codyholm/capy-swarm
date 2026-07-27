using System.Collections.Generic;
using System.Linq;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    /// <summary>
    /// Dev-only feature flags consumed by <see cref="ProgressionHelper"/>.
    ///
    /// This is the injection seam that lets this pure logic stay engine-free while still reading a
    /// runtime dev toggle: <c>GlobalState</c> (Runtime) implements this interface and publishes
    /// itself into <see cref="ProgressionHelper.DevFlags"/> as the seam's single owner.
    /// </summary>
    public interface IDevFlags
    {
        bool ShowSpriteShowcase { get; }
    }

    /// <summary>Safe default: every dev flag off. In force whenever no <c>GlobalState</c> owns the
    /// singleton — before one has initialized, after one is destroyed, or in a headless context
    /// that never creates one.</summary>
    public sealed class DefaultDevFlags : IDevFlags
    {
        public bool ShowSpriteShowcase => false;
    }

    /// <summary>
    /// Progression and score-table logic for the current battle-first game flow.
    ///
    /// Source of truth:
    /// - Battle scores (internally stored under Endless) drive progression and unlocks.
    /// - Unlock state is derived, not stored as the primary truth.
    ///
    /// Unlock rules:
    /// - Battle: Mall is always unlocked. Arena N unlocks when the previous arena's Battle best
    ///   is &gt;= Arena N's UnlockThreshold.
    ///
    /// NOTE: Arcade remains dev-only for now (useful for deterministic tests), but is not player-facing.
    /// </summary>
    public static class ProgressionHelper
    {
        /// <summary>
        /// Injection seam for dev-only feature flags (see <see cref="IDevFlags"/>). Defaults to
        /// everything-off; <c>GlobalState</c> publishes itself here once it owns the singleton.
        /// </summary>
        public static IDevFlags DevFlags { get; set; } = new DefaultDevFlags();

        // Do not rely on Dictionary enumeration order.
        public static readonly ArenaId[] ArenaOrder =
        {
            ArenaId.Mall,
            ArenaId.Ohio,
            ArenaId.PoolParty,
            ArenaId.Backrooms,
            ArenaId.NightMarket,
            ArenaId.VolcanoValley
        };

        private static readonly Dictionary<ArenaId, int> ArenaIndex = ArenaOrder
            .Select((id, index) => (id, index))
            .ToDictionary(x => x.id, x => x.index);

        public static bool IsInArenaOrder(ArenaId arenaId) => ArenaIndex.ContainsKey(arenaId);

        public static int GetBestScore(GamePersistentState state, ArenaId arenaId, GameMode mode)
        {
            var list = GetScoreList(state, arenaId, mode, createIfMissing: false);
            return list != null && list.Count > 0 ? list[0] : 0;
        }

        public static bool RecordScore(GamePersistentState state, ArenaId arenaId, GameMode mode, int score)
        {
            if (state == null) return false;
            if (score <= 0) return false;

            var list = GetScoreList(state, arenaId, mode, createIfMissing: true);
            var before = list.ToArray();

            list.Add(score);
            list.Sort((a, b) => b.CompareTo(a)); // desc
            if (list.Count > 3) list.RemoveRange(3, list.Count - 3);

            return !before.SequenceEqual(list);
        }

        public static bool IsArcadeArenaUnlocked(GamePersistentState state, ArenaId arenaId)
        {
            if (arenaId == ArenaOrder[0]) return true;
            if (!ArenaIndex.ContainsKey(arenaId))
                return arenaId == ArenaId.SpriteShowcase && DevFlags.ShowSpriteShowcase;
            if (!ArenaIndex.TryGetValue(arenaId, out int index)) return false;
            if (index <= 0) return true;

            var prevArena = ArenaOrder[index - 1];
            int required = GetUnlockThresholdForArcadeArena(arenaId);
            if (required <= 0) return false; // misconfigured arenas should default to locked.

            return GetBestScore(state, prevArena, GameMode.Arcade) >= required;
        }

        public static bool IsEndlessArenaUnlocked(GamePersistentState state, ArenaId arenaId)
        {
            // Battle progression (player-facing) is stored under Endless best scores.
            if (arenaId == ArenaOrder[0]) return true;

            if (!ArenaIndex.ContainsKey(arenaId))
                return arenaId == ArenaId.SpriteShowcase && DevFlags.ShowSpriteShowcase;
            if (!ArenaIndex.TryGetValue(arenaId, out int index)) return false;
            if (index <= 0) return true;

            var prevArena = ArenaOrder[index - 1];
            int required = GetUnlockThresholdForArcadeArena(arenaId);
            if (required <= 0) return false;

            return GetBestScore(state, prevArena, GameMode.Endless) >= required;
        }

        public static IEnumerable<ArenaId> GetUnlockedArenas(GamePersistentState state, GameMode mode)
        {
            foreach (var arenaId in ArenaOrder)
            {
                bool unlocked = mode == GameMode.Arcade
                    ? IsArcadeArenaUnlocked(state, arenaId)
                    : IsEndlessArenaUnlocked(state, arenaId);

                if (unlocked) yield return arenaId;
            }
        }

        public static ArenaId? GetNextLockedArena(GamePersistentState state, GameMode mode)
        {
            foreach (var arenaId in ArenaOrder)
            {
                bool unlocked = mode == GameMode.Arcade
                    ? IsArcadeArenaUnlocked(state, arenaId)
                    : IsEndlessArenaUnlocked(state, arenaId);

                if (!unlocked) return arenaId;
            }

            return null;
        }

        public static int GetUnlockThresholdForArcadeArena(ArenaId arenaId)
        {
            if (!Arenas.BaseArenas.TryGetValue(arenaId, out var arena)) return 0;
            return arena.UnlockThreshold ?? 0;
        }

        /// <summary>
        /// Human-readable requirement text for the given arena/mode, assuming it is locked.
        /// </summary>
        public static string GetRequirementText(ArenaId arenaId, GameMode mode)
        {
            if (!ArenaIndex.TryGetValue(arenaId, out int index)) return "🔒 LOCKED";

            var targetName = Arenas.BaseArenas[arenaId].DisplayName;

            if (mode == GameMode.Arcade)
            {
                if (index <= 0) return "Free";
                var prev = ArenaOrder[index - 1];
                int required = GetUnlockThresholdForArcadeArena(arenaId);
                return $"{targetName}\n🔒 LOCKED\nScore {required} in {Arenas.BaseArenas[prev].DisplayName} (Arcade)";
            }

            // Battle (Endless)
            if (index <= 0) return "Free";

            var prevArena = ArenaOrder[index - 1];
            int requiredScore = GetUnlockThresholdForArcadeArena(arenaId);

            return $"{targetName}\n🔒 LOCKED\nScore {requiredScore} in {Arenas.BaseArenas[prevArena].DisplayName} (Battle)";
        }

        private static List<int> GetScoreList(GamePersistentState state, ArenaId arenaId, GameMode mode, bool createIfMissing)
        {
            state.ArcadeBestScores ??= new Dictionary<ArenaId, List<int>>();
            state.EndlessBestScores ??= new Dictionary<ArenaId, List<int>>();

            var dict = mode == GameMode.Arcade ? state.ArcadeBestScores : state.EndlessBestScores;

            if (dict.TryGetValue(arenaId, out var list) && list != null)
                return list;

            if (!createIfMissing) return null;

            list = new List<int>();
            dict[arenaId] = list;
            return list;
        }
    }
}
