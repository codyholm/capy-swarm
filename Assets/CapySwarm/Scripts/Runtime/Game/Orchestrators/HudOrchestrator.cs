using UnityEngine;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game.Orchestrators
{
    public readonly struct HudState
    {
        public readonly GameMode Mode;
        public readonly float TimeSeconds;   // Arcade: remaining; Endless: elapsed.
        public readonly int HerdSize;
        public readonly int Lives;
        public readonly int Score;
        public readonly int Coins;
        public readonly bool ShieldActive;

        public HudState(GameMode mode, float timeSeconds, int herdSize, int lives, int score, int coins, bool shieldActive)
        {
            Mode = mode;
            TimeSeconds = timeSeconds;
            HerdSize = herdSize;
            Lives = lives;
            Score = score;
            Coins = coins;
            ShieldActive = shieldActive;
        }
    }

    /// <summary>
    /// Frame step 3 (pinned order): project the round state into a <see cref="HudState"/> snapshot.
    /// this orchestrator only produces the data those widgets will bind to via <see cref="Latest"/>.
    /// </summary>
    public sealed class HudOrchestrator
    {
        public HudState Latest { get; private set; }

        public void Tick(GameContext ctx)
        {
            var state = ctx?.State;
            if (state == null)
                return;

            float time = state.Mode == GameMode.Arcade
                ? Mathf.Max(0f, state.RoundDuration - state.ElapsedTime)
                : state.ElapsedTime;

            int herdSize = ctx.PlayerHerd != null ? ctx.PlayerHerd.TotalSize : 0;
            int score = GameConstants.CalculateScore(state.MaxHerdSize, state.BotsDefeated);
            bool shieldActive = state.HasActiveShield || (ctx.Abilities?.HasBubbleGuardCharges ?? false);
            int lives = state.Mode == GameMode.Endless ? state.LivesRemaining : 0;

            Latest = new HudState(state.Mode, time, herdSize, lives, score, state.CoinsCollected, shieldActive);
        }
    }
}
