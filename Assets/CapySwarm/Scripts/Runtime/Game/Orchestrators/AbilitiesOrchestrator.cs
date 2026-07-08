using UnityEngine;
using CapySwarm.Types;
using CapySwarm.Game.Abilities;

namespace CapySwarm.Game.Orchestrators
{
    public sealed class AbilitiesOrchestrator
    {
        /// <summary>Build the (visual-less) AbilitySystem for this round and store it on the context.</summary>
        public void BuildFor(GameContext ctx)
        {
            var context = new AbilityEffectContext(
                rng: null,
                getPlayerLeaderPosition: () => ctx.PlayerHerd != null ? ctx.PlayerHerd.LeaderPosition : Vector2.zero,
                getPlayerDirection: () => ctx.PlayerHerd != null ? ctx.PlayerHerd.TargetDirection : Vector2.zero,
                getPlayerHerdSize: () => ctx.PlayerHerd != null ? ctx.PlayerHerd.TotalSize : 0,
                getBotSnapshots: null,
                copyBotSegmentPositions: null,
                getCurrentBattleScore: () => ctx.State != null
                    ? GameConstants.CalculateScore(ctx.State.MaxHerdSize, ctx.State.BotsDefeated)
                    : 0,
                addEffectNode: null,
                spawnPopup: null,
                applyPlayerFoodTick: null,
                damageBotHerd: null,
                nudgeBotHerd: null,
                grantTimedShield: null,
                refreshShieldVisual: null,
                createVisualEffectNodes: false);

            ctx.Abilities = new AbilitySystem(context);
            if (ctx.State != null)
                ctx.Abilities.ResetFromState(ctx.State);
        }

        public void Tick(GameContext ctx, float dt)
        {
            ctx.Abilities?.Tick(dt);
        }
    }
}
