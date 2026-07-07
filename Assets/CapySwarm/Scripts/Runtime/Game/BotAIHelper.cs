using UnityEngine;
using System.Collections.Generic;
using CapySwarm.Types;
using Random = System.Random;

namespace CapySwarm.Game
{
    /// <summary>
    /// Static helper for bot AI decision making.
    /// All operations are Vector2-based.
    ///
    /// Priority order differs by mode. Battle mode is represented internally as GameMode.Endless.
    ///
    /// Arcade:  flee bigger threats &gt; seek food &gt; chase smaller player &gt; wander
    /// Battle:  flee bigger threats &gt; chase smaller player/bots &gt; seek food &gt; wander
    ///          (chase range widens and wander frequency drops as pressureLevel rises)
    /// </summary>
    public static class BotAIHelper
    {
        /// <summary>
        /// Choose movement direction for a bot based on game state.
        /// </summary>
        /// <param name="botPos">Bot leader position</param>
        /// <param name="botSize">Bot herd size</param>
        /// <param name="playerPos">Player leader position</param>
        /// <param name="playerSize">Player herd size</param>
        /// <param name="foodPositions">Available food positions</param>
        /// <param name="otherBots">Other bot positions and sizes</param>
        /// <param name="currentDirection">Current movement direction (for smooth wander)</param>
        /// <param name="mode">Current game mode (Battle uses GameMode.Endless)</param>
        /// <param name="pressureLevel">Endless pressure level (used to scale Battle aggressiveness)</param>
        /// <param name="rng">Optional explicit RNG (tests inject a deterministic Random); when null,
        /// falls back to the unified <see cref="GameRng"/> facade (decision D2).</param>
        /// <returns>Normalized movement direction</returns>
        public static Vector2 ChooseDirection(
            Vector2 botPos,
            int botSize,
            Vector2 playerPos,
            int playerSize,
            List<Vector2> foodPositions,
            List<(Vector2 pos, int size)> otherBots,
            Vector2 currentDirection,
            GameMode mode,
            int pressureLevel,
            Random rng = null)
        {
            bool isBattle = mode == GameMode.Endless; // Battle mode is represented as Endless internally.

            // Config
            float fleeDistance = GameConstants.BotFleeDistance;
            float foodSeekDistance = GameConstants.BotFoodSeekRange;

            // Arcade retains the existing chase range behavior (fleeDistance * 1.5).
            // Battle becomes more aggressive with pressure.
            float chaseDistance;
            if (isBattle)
            {
                int p = Mathf.Clamp(pressureLevel, 0, 10);
                float chaseMultiplier = 1.5f + (0.2f * p);
                chaseMultiplier = Mathf.Clamp(chaseMultiplier, 1.5f, 3.0f);
                chaseDistance = fleeDistance * chaseMultiplier;
            }
            else
            {
                chaseDistance = fleeDistance * 1.5f;
            }

            // Battle bots should wander less (more purposeful). Higher pressure = even less wandering.
            float wanderChangeChance;
            if (isBattle)
            {
                int p = Mathf.Clamp(pressureLevel, 0, 10);
                wanderChangeChance = 0.02f - (0.0015f * p);
                wanderChangeChance = Mathf.Max(0.008f, wanderChangeChance);
            }
            else
            {
                wanderChangeChance = 0.04f;
            }

            // 1) FLEE if player is bigger and close
            if (playerSize > botSize)
            {
                float distToPlayer = Vector2.Distance(botPos, playerPos);
                if (distToPlayer < fleeDistance)
                {
                    // Flee away from player
                    return (botPos - playerPos).normalized;
                }
            }

            // 2) FLEE from bigger bots
            if (otherBots != null)
            {
                foreach (var other in otherBots)
                {
                    if (other.size > botSize)
                    {
                        float distToOther = Vector2.Distance(botPos, other.pos);
                        if (distToOther < fleeDistance * 0.7f)
                        {
                            return (botPos - other.pos).normalized;
                        }
                    }
                }
            }

            // 3) Battle: CHASE smaller targets first (player, then other bots)
            if (isBattle)
            {
                // Prefer chasing the player when possible.
                if (playerSize > 0 && playerSize < botSize)
                {
                    float distToPlayer = Vector2.Distance(botPos, playerPos);
                    if (distToPlayer < chaseDistance)
                    {
                        return (playerPos - botPos).normalized;
                    }
                }

                if (otherBots != null && otherBots.Count > 0)
                {
                    Vector2? nearestPrey = null;
                    float nearestDist = float.MaxValue;

                    foreach (var other in otherBots)
                    {
                        if (other.size <= 0) continue;
                        if (other.size >= botSize) continue;

                        float dist = Vector2.Distance(botPos, other.pos);
                        if (dist < chaseDistance && dist < nearestDist)
                        {
                            nearestDist = dist;
                            nearestPrey = other.pos;
                        }
                    }

                    if (nearestPrey.HasValue)
                        return (nearestPrey.Value - botPos).normalized;
                }
            }

            // 4) SEEK nearest food if any in range
            if (foodPositions != null && foodPositions.Count > 0)
            {
                Vector2? nearestFood = null;
                float nearestDist = float.MaxValue;

                foreach (var food in foodPositions)
                {
                    float dist = Vector2.Distance(botPos, food);
                    if (dist < nearestDist && dist < foodSeekDistance)
                    {
                        nearestDist = dist;
                        nearestFood = food;
                    }
                }

                if (nearestFood.HasValue)
                {
                    return (nearestFood.Value - botPos).normalized;
                }
            }

            // 5) Arcade: CHASE smaller player after food (existing behavior)
            if (!isBattle)
            {
                if (playerSize < botSize && playerSize > 0)
                {
                    float distToPlayer = Vector2.Distance(botPos, playerPos);
                    if (distToPlayer < chaseDistance)
                    {
                        return (playerPos - botPos).normalized;
                    }
                }
            }

            // 6) WANDER - occasionally change direction
            if (NextDouble(rng) < wanderChangeChance || currentDirection.sqrMagnitude < 0.1f)
            {
                float angle = (float)(NextDouble(rng) * (Mathf.PI * 2f));
                return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            // Continue current direction
            return currentDirection.normalized;
        }

        /// <summary>
        /// Get a random wander direction
        /// </summary>
        public static Vector2 GetRandomDirection(Random rng = null)
        {
            float angle = (float)(NextDouble(rng) * (Mathf.PI * 2f));
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        /// <summary>
        /// Returns <paramref name="rng"/>.NextDouble() when an explicit RNG is supplied (tests
        /// inject a deterministic Random subclass); otherwise routes through the unified
        /// <see cref="GameRng"/> facade (decision D2) so production bot AI never touches
        /// UnityEngine.Random or an ad-hoc fallback Random directly.
        /// </summary>
        private static double NextDouble(Random rng) => rng != null ? rng.NextDouble() : GameRng.NextFloat();
    }
}
