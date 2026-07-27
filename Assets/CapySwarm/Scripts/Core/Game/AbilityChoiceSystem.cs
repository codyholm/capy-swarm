using System;
using System.Collections.Generic;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public enum AbilityCategory
    {
        Offensive,
        Support,
        Defensive,
    }

    public sealed class AbilityTierDefinition
    {
        public int Tier { get; init; }
        public string Summary { get; init; }
        // The ability's evolved identity name at this tier (e.g. "Snack Volley").
        // Null/empty at tiers 1-2 -- those stay the base form and keep AbilityDefinition.Name.
        public string StageName { get; init; }
        public float CooldownSeconds { get; init; }
        public float DurationSeconds { get; init; }
        public float Radius { get; init; }
        public float Damage { get; init; }
        public int ProjectileCount { get; init; }
        public float ProjectileSpeed { get; init; }
        public float ProjectileRangePx { get; init; }
        public float Range { get; init; }
        public int MaxActiveEffects { get; init; }
        public float TickSeconds { get; init; }
        public int MaxCharges { get; init; }
        public float RechargeSeconds { get; init; }
        public float KnockbackDistance { get; init; }
        public float PlayerFeedCooldownSeconds { get; init; }
        public float PatchRelocateSeconds { get; init; }
        public int EveryOtherFeedBonus { get; init; }
        public float SlowMultiplier { get; init; } = 1f;
        public float ExtraCastDelaySeconds { get; init; }
    }

    public sealed class AbilityDefinition
    {
        public AbilityId Id { get; init; }
        public string Name { get; init; }
        public string Description { get; init; }
        public AbilityCategory Category { get; init; }
        public int MaxTier { get; init; } = 5;
        public float Weight { get; init; } = 1f;
        public IReadOnlyList<AbilityTierDefinition> Tiers { get; init; }
    }

    /// <summary>
    /// Battle ability choice state.
    /// Battle mode is represented as GameMode.Endless internally.
    /// </summary>
    public static class AbilityChoiceSystem
    {
        // Route through the ONE shared DemoRng-aware source (GameRng.Shared) instead of
        // keeping a second, independent unseeded fallback Random here — consolidates this site with
        // AbilityEffectContext's and AbilityRerollService's fallbacks onto the same instance.
        private static Random Rng => GameRng.Shared;

        public static void ResetForNewRound(RoundState state)
        {
            if (state == null) return;

            state.AbilityTiers ??= new Dictionary<AbilityId, int>();
            state.AbilityTiers.Clear();
            state.AbilitiesChosen = 0;
            state.NextAbilityScoreThreshold = GameConstants.GetBattleAbilityScoreThreshold(0);
        }

        public static int GetTier(RoundState state, AbilityId id)
        {
            if (state?.AbilityTiers == null) return 0;
            return state.AbilityTiers.TryGetValue(id, out int tier) ? tier : 0;
        }

        public static bool CanTake(RoundState state, AbilityId id)
        {
            if (!AbilityCatalog.Definitions.TryGetValue(id, out var def))
                return false;

            int definedMaxTier = GetDefinedMaxTier(def);
            return definedMaxTier > 0 && GetTier(state, id) < definedMaxTier;
        }

        public static void Apply(RoundState state, AbilityId id)
        {
            if (state == null) return;
            if (!CanTake(state, id)) return;

            state.AbilityTiers ??= new Dictionary<AbilityId, int>();
            int tier = GetTier(state, id);
            state.AbilityTiers[id] = tier + 1;
        }

        public static void AdvanceThreshold(RoundState state)
        {
            if (state == null) return;

            state.AbilitiesChosen++;
            state.NextAbilityScoreThreshold = GameConstants.GetBattleAbilityScoreThreshold(state.AbilitiesChosen);
        }

        public static List<AbilityId> RollChoices(RoundState state, int count, Random rng = null)
        {
            rng ??= Rng;
            if (count <= 0)
                return new List<AbilityId>();

            count = Math.Min(count, AbilityCatalog.Definitions.Count);

            var candidates = new List<AbilityId>();
            foreach (var kv in AbilityCatalog.Definitions)
            {
                if (CanTake(state, kv.Key))
                    candidates.Add(kv.Key);
            }

            // Ensure deterministic candidate ordering across runtimes.
            candidates.Sort((a, b) => ((int)a).CompareTo((int)b));

            var result = new List<AbilityId>(count);
            for (int i = 0; i < count; i++)
            {
                if (candidates.Count == 0)
                    break;

                var picked = WeightedPickNoReplacement(candidates, rng);
                result.Add(picked);
                candidates.Remove(picked);
            }

            return result;
        }

        public static AbilityTierDefinition GetCurrentTier(RoundState state, AbilityId id)
        {
            if (!AbilityCatalog.Definitions.TryGetValue(id, out var def))
                return null;

            int tier = GetTier(state, id);
            if (tier <= 0)
                return null;

            int definedMaxTier = GetDefinedMaxTier(def);
            if (definedMaxTier <= 0)
                return null;

            int index = Math.Min(tier, definedMaxTier) - 1;
            return def.Tiers[index];
        }

        // Tiers 1-2 stay the base form, 3-4 are Evolution 1, and tier 5 is Evolution 2 -- reusing
        // the existing tier pipeline rather than adding a second progression currency. Tier 0
        // (unowned) maps to base; it never surfaces as a stage transition on its own, see
        // DidCrossStageBoundary below.
        public static int GetStageForTier(int tier)
        {
            if (tier >= 5) return 2;
            if (tier >= 3) return 1;
            return 0;
        }

        /// <summary>True when a tier change from <paramref name="oldTier"/> to
        /// <paramref name="newTier"/> crosses an evolution boundary (2-&gt;3 or 4-&gt;5). A fresh grant
        /// (<paramref name="oldTier"/> &lt;= 0) never counts -- it's the ability's first pick, not an
        /// evolution of one it already had.</summary>
        public static bool DidCrossStageBoundary(int oldTier, int newTier)
        {
            if (oldTier <= 0)
                return false;

            return GetStageForTier(newTier) > GetStageForTier(oldTier);
        }

        private static int GetDefinedMaxTier(AbilityDefinition def)
        {
            if (def?.Tiers == null)
                return 0;

            return Math.Min(Math.Max(0, def.MaxTier), def.Tiers.Count);
        }

        private static AbilityId WeightedPickNoReplacement(List<AbilityId> candidates, Random rng)
        {
            float total = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                var id = candidates[i];
                if (!AbilityCatalog.Definitions.TryGetValue(id, out var def))
                    continue;

                total += Math.Max(0.01f, def.Weight);
            }

            if (total <= 0f)
                return candidates[0];

            double roll = rng.NextDouble() * total;
            float acc = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                var id = candidates[i];
                if (!AbilityCatalog.Definitions.TryGetValue(id, out var def))
                    continue;

                acc += Math.Max(0.01f, def.Weight);
                if (roll <= acc)
                    return id;
            }

            return candidates[candidates.Count - 1];
        }
    }
}
