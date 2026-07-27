using System;
using System.Collections.Generic;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.Game.Abilities
{
    /// <summary>
    /// Describes the caller-facing reroll contract. The current dev flow is free
    /// and unlimited; future player-facing callers own enforcing costs and limits
    /// before asking this service to roll a new eligible set.
    /// </summary>
    public sealed class AbilityRerollPolicy
    {
        /// <summary>Whether this reroll should be treated as free by the caller.</summary>
        public bool IsFree { get; init; }

        /// <summary>Maximum rerolls available to the caller; -1 means unlimited.</summary>
        public int MaxRerolls { get; init; }

        /// <summary>Coin cost the caller should charge before rerolling.</summary>
        public int CoinCost { get; init; }

        public static AbilityRerollPolicy DevUnlimited { get; } = new()
        {
            IsFree = true,
            MaxRerolls = -1,
            CoinCost = 0,
        };
    }

    public sealed class AbilityRerollResult
    {
        public bool Success { get; init; }
        public IReadOnlyList<AbilityId> Choices { get; init; } = Array.Empty<AbilityId>();
        public string FailureReason { get; init; }
    }

    public static class AbilityRerollService
    {
        public static AbilityRerollResult Reroll(
            RoundState state,
            IReadOnlyList<AbilityId> currentChoices,
            int choiceCount,
            Random rng,
            AbilityRerollPolicy policy)
        {
            if (state == null)
                return Failed("Round state is not available.");
            if (choiceCount <= 0)
                return Failed("Choice count must be positive.");
            if (policy == null)
                return Failed("Reroll policy is not available.");

            // Consolidate onto the shared DemoRng-aware source instead of an independent unseeded
            // new Random() fallback (this call site is a live gap for any caller that doesn't
            // already resolve DemoRng.Shared upstream).
            rng ??= GameRng.Shared;
            var candidates = GetEligibleCandidates(state);
            if (candidates.Count == 0)
                return Failed("No eligible abilities remain.");

            int desiredCount = Math.Min(choiceCount, candidates.Count);
            var choices = AbilityChoiceSystem.RollChoices(state, desiredCount, rng);
            if (choices.Count == 0)
                return Failed("No eligible abilities remain.");

            if (IsSameSet(choices, currentChoices) && HasAlternativeSet(candidates, currentChoices, desiredCount))
                ReplaceOneChoiceWithAlternative(choices, candidates, currentChoices);

            return new AbilityRerollResult
            {
                Success = true,
                Choices = choices,
                FailureReason = string.Empty,
            };
        }

        private static AbilityRerollResult Failed(string reason)
        {
            return new AbilityRerollResult
            {
                Success = false,
                Choices = Array.Empty<AbilityId>(),
                FailureReason = reason,
            };
        }

        private static List<AbilityId> GetEligibleCandidates(RoundState state)
        {
            var candidates = new List<AbilityId>();
            foreach (var kv in AbilityCatalog.Definitions)
            {
                if (AbilityChoiceSystem.CanTake(state, kv.Key))
                    candidates.Add(kv.Key);
            }

            candidates.Sort((a, b) => ((int)a).CompareTo((int)b));
            return candidates;
        }

        private static bool IsSameSet(IReadOnlyList<AbilityId> a, IReadOnlyList<AbilityId> b)
        {
            if (a == null || b == null || a.Count != b.Count)
                return false;

            var counts = new Dictionary<AbilityId, int>();
            for (int i = 0; i < a.Count; i++)
            {
                counts.TryGetValue(a[i], out int count);
                counts[a[i]] = count + 1;
            }

            for (int i = 0; i < b.Count; i++)
            {
                if (!counts.TryGetValue(b[i], out int count) || count <= 0)
                    return false;

                if (count == 1)
                    counts.Remove(b[i]);
                else
                    counts[b[i]] = count - 1;
            }

            return counts.Count == 0;
        }

        private static bool HasAlternativeSet(
            IReadOnlyList<AbilityId> candidates,
            IReadOnlyList<AbilityId> currentChoices,
            int desiredCount)
        {
            if (currentChoices == null || currentChoices.Count == 0)
                return false;
            if (candidates.Count <= desiredCount)
                return false;

            for (int i = 0; i < candidates.Count; i++)
            {
                if (!Contains(currentChoices, candidates[i]))
                    return true;
            }

            return false;
        }

        private static void ReplaceOneChoiceWithAlternative(
            List<AbilityId> choices,
            IReadOnlyList<AbilityId> candidates,
            IReadOnlyList<AbilityId> currentChoices)
        {
            if (choices.Count == 0)
                return;

            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (Contains(currentChoices, candidate) || Contains(choices, candidate))
                    continue;

                choices[choices.Count - 1] = candidate;
                return;
            }
        }

        private static bool Contains(IReadOnlyList<AbilityId> values, AbilityId id)
        {
            if (values == null)
                return false;

            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] == id)
                    return true;
            }

            return false;
        }
    }
}
