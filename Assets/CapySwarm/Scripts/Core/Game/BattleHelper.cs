using UnityEngine;

namespace CapySwarm.Game
{
    public static class BattleHelper
    {
        /// <summary>
        /// Resolve a battle between the player and a bot herd, returning the size deltas to
        /// apply to each (positive = gain, negative = loss).
        ///
        /// Asymmetric by design: a losing player sheds size proportional to their OWN herd
        /// size (bigger herds take bigger hits), while a losing bot only ever sheds one.
        /// Mirrors the delta assignment in GameController.Collisions.cs CheckBotBattles.
        /// </summary>
        /// <param name="playerSize">Current player herd size.</param>
        /// <param name="botSize">Current bot herd size.</param>
        /// <returns>Tuple of (playerDelta, botDelta).</returns>
        public static (int playerDelta, int botDelta) ResolveBattle(int playerSize, int botSize)
        {
            if (playerSize > botSize)
            {
                return (1, -1);
            }

            if (botSize > playerSize)
            {
                // Player takes damage based on THEIR current herd size.
                return (-GameConstants.CalculatePlayerBattleDamageByHerdSize(playerSize), 1);
            }

            // Equal sizes: both lose 1 (keeps contact dangerous).
            return (-1, -1);
        }

        /// <summary>
        /// Check if a herd is defeated (size below threshold).
        /// Sprint 01 threshold: size &lt;= 1.
        /// </summary>
        public static bool IsDefeated(int size)
        {
            return size <= 1;
        }

        /// <summary>
        /// Calculate coins to spawn when a bot is defeated.
        /// Base coins + bonus for larger bots; always at least 1.
        /// </summary>
        public static int GetDefeatCoins(int botSize)
        {
            return Mathf.Max(1, botSize / 2);
        }

    }
}
