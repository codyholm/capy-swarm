using System.Collections.Generic;
using System.Linq;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Services
{
    public static class SaveLogic
    {
        /// <summary>Small joystick size bucket, and the size slider's lower bound.</summary>
        public const float SmallJoystickSize = 0.75f;

        /// <summary>Medium joystick size bucket, the snap fall-through.</summary>
        public const float MediumJoystickSize = 1f;

        /// <summary>Large joystick size bucket, and the size slider's upper bound.</summary>
        public const float LargeJoystickSize = 1.25f;

        /// <summary>
        /// Snap joystick size to the discrete buckets Small (0.75), Medium (1.0), Large (1.25). The
        /// thresholds are the midpoints between adjacent buckets, derived from the bucket constants so
        /// they cannot drift if a bucket value is ever tuned. The bucket values are exact in float, so
        /// each midpoint is exactly the former literal (0.875, 1.125).
        /// </summary>
        public static float SnapJoystickSize(float size)
        {
            if (size <= (SmallJoystickSize + MediumJoystickSize) / 2f) return SmallJoystickSize;   // Small
            if (size >= (MediumJoystickSize + LargeJoystickSize) / 2f) return LargeJoystickSize;   // Large
            return MediumJoystickSize;                                                             // Medium
        }

        /// <summary>
        /// Normalizes a persisted joystick-mode int to the current {0=Fixed, 1=Dynamic} contract.
        /// Any value outside that set normalizes to Dynamic (1), keeping load behavior predictable
        /// for malformed or future data.
        /// </summary>
        public static int NormalizeJoystickMode(int mode)
        {
            return mode == 0 || mode == 1 ? mode : 1;
        }

        /// <summary>
        /// Sorts each arena's Arcade/Endless score list descending, clamps to top-3, and
        /// recomputes the legacy <see cref="GamePersistentState.BestScore"/> field from those
        /// tables (kept in sync for UI that still reads the single global best).
        /// </summary>
        public static void NormalizeBestScores(GamePersistentState state)
        {
            state.ArcadeBestScores ??= new Dictionary<ArenaId, List<int>>();
            state.EndlessBestScores ??= new Dictionary<ArenaId, List<int>>();

            foreach (var dict in new[] { state.ArcadeBestScores, state.EndlessBestScores })
            {
                foreach (var key in new List<ArenaId>(dict.Keys))
                {
                    dict[key] ??= new List<int>();
                    dict[key].Sort((a, b) => b.CompareTo(a));
                    if (dict[key].Count > 3) dict[key].RemoveRange(3, dict[key].Count - 3);
                }
            }

            state.BestScore = RecomputeGlobalBest(state);
        }

        /// <summary>
        /// Recomputes the legacy single-value <see cref="GamePersistentState.BestScore"/> as the
        /// max of the current value and every arena/mode's top score. Never lowers the value.
        /// </summary>
        public static int RecomputeGlobalBest(GamePersistentState state)
        {
            int best = state.BestScore;

            if (state.ArcadeBestScores != null)
            {
                foreach (var kvp in state.ArcadeBestScores)
                    if (kvp.Value != null && kvp.Value.Count > 0) best = System.Math.Max(best, kvp.Value[0]);
            }

            if (state.EndlessBestScores != null)
            {
                foreach (var kvp in state.EndlessBestScores)
                    if (kvp.Value != null && kvp.Value.Count > 0) best = System.Math.Max(best, kvp.Value[0]);
            }

            return best;
        }

        public static List<CapySkin> ReconcileSkins(IReadOnlyList<string> unlockedIds)
        {
            var unlocked = unlockedIds ?? System.Array.Empty<string>();
            var skins = new List<CapySkin>();

            foreach (var baseSkin in Skins.DefaultSkins)
            {
                skins.Add(new CapySkin
                {
                    Id = baseSkin.Id,
                    Name = baseSkin.Name,
                    Price = baseSkin.Price,
                    ColorHex = baseSkin.ColorHex,
                    Emoji = baseSkin.Emoji,
                    SpriteFramesPath = baseSkin.SpriteFramesPath,
                    SideFacesRight = baseSkin.SideFacesRight,
                    Unlocked = baseSkin.Id == "default" || unlocked.Contains(baseSkin.Id)
                });
            }

            return skins;
        }

        public static bool TryPurchaseSkin(GamePersistentState state, string skinId)
        {
            if (state?.Skins == null) return false;

            var skin = state.Skins.Find(s => s.Id == skinId);
            if (skin == null || skin.Unlocked) return false;
            if (state.Coins < skin.Price) return false;

            state.Coins -= skin.Price;
            skin.Unlocked = true;
            return true;
        }

        public static bool TrySelectSkin(GamePersistentState state, string skinId)
        {
            if (state?.Skins == null) return false;

            var skin = state.Skins.Find(s => s.Id == skinId);
            if (skin == null || !skin.Unlocked) return false;

            state.SelectedSkinId = skinId;
            return true;
        }

        public static string ReconcileSelectedSkin(string selectedSkinId, List<CapySkin> skins)
        {
            if (skins != null && skins.Any(s => s.Id == selectedSkinId && s.Unlocked))
                return selectedSkinId;

            return "default";
        }
    }
}
