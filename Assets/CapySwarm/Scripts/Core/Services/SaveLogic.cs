using System.Collections.Generic;
using System.Linq;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Services
{
    public static class SaveLogic
    {
        /// <summary>
        /// Snap joystick size to discrete values: Small (0.75), Medium (1.0), Large (1.25)
        /// </summary>
        public static float SnapJoystickSize(float size)
        {
            if (size <= 0.875f) return 0.75f;   // Small
            if (size >= 1.125f) return 1.25f;   // Large
            return 1.0f;                        // Medium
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
                    Color = baseSkin.Color,
                    Emoji = baseSkin.Emoji,
                    SpriteFramesPath = baseSkin.SpriteFramesPath,
                    SideFacesRight = baseSkin.SideFacesRight,
                    Unlocked = baseSkin.Id == "default" || unlocked.Contains(baseSkin.Id)
                });
            }

            return skins;
        }

        /// <summary>
        /// Pure state mutation for a skin purchase (no file IO — the caller, <c>GlobalState</c> in
        /// (<c>Scripts/Services/SaveService.cs:281-293</c>): fails silently (returns false, no
        /// mutation) for an unknown id, an already-unlocked skin, or insufficient coins.
        /// </summary>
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
