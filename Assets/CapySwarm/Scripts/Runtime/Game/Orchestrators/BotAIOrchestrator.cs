using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game.Orchestrators
{
    public sealed class BotAIOrchestrator
    {
        // Reusable scratch for the ready-respawn pass (avoids the per-invocation
        // `new List` allocation every frame; cleared each use, matching the GC-free frame-loop
        // convention the other GameContext scratch buffers follow). Not on GameContext because the
        // ready set is orchestrator-local bookkeeping, not per-round shared state.
        private readonly List<(HerdView bot, int index)> _readyRespawns = new List<(HerdView, int)>();

        /// <summary>Frame step 4: choose + apply each visible bot's movement direction.</summary>
        public void UpdateBotAI(GameContext ctx)
        {
            if (ctx.PlayerHerd == null || ctx.BotManager == null)
                return;

            // Collect food positions (gameplay px) — reuse the buffer to avoid GC.
            ctx.FoodPositions.Clear();
            var food = ctx.SnapshotActive(PickupType.Food);
            for (int i = 0; i < food.Count; i++)
                ctx.FoodPositions.Add(food[i].PositionPx);
            // SnapshotActive reuses ActiveScratch, so copy out before the next SnapshotActive call.
            // (FoodPositions is a distinct buffer, so the copy above is already safe.)

            // Collect visible bot positions/sizes.
            ctx.OtherBots.Clear();
            var bots = ctx.BotManager.Bots;
            for (int i = 0; i < bots.Count; i++)
            {
                var bot = bots[i];
                if (bot == null || !bot.Visible) continue;
                ctx.OtherBots.Add((bot.LeaderPosition, bot.TotalSize));
            }

            var playerPos = ctx.PlayerHerd.LeaderPosition;
            int playerSize = ctx.PlayerHerd.TotalSize;
            GameMode mode = ctx.State?.Mode ?? GameMode.Arcade;
            int pressure = ctx.State?.PressureLevel ?? 0;

            for (int i = 0; i < bots.Count; i++)
            {
                var bot = bots[i];
                if (bot == null || !bot.Visible) continue;

                Vector2 direction = BotAIHelper.ChooseDirection(
                    bot.LeaderPosition,
                    bot.TotalSize,
                    playerPos,
                    playerSize,
                    ctx.FoodPositions,
                    ctx.OtherBots,
                    bot.TargetDirection,
                    mode,
                    pressure);

                bot.SetDirectionGameplay(direction);
            }
        }

        /// <summary>Frame step 5: respawn any hidden bots whose scheduled time has arrived, in the
        /// order they were defeated (insertion order). The old
        /// <c>Dictionary&lt;HerdView, float&gt;</c> iterated in instance-ID bucket order (non-deterministic);
        /// the List is insertion-ordered so respawn processing is deterministic + reproducible.</summary>
        public void ProcessPendingBotRespawns(GameContext ctx)
        {
            if (ctx.PendingBotRespawns.Count == 0 || ctx.BotManager == null) return;

            float currentTime = ctx.State?.ElapsedTime ?? 0f;
            var playerPos = ctx.PlayerHerd != null ? ctx.PlayerHerd.LeaderPosition : Vector2.zero;

            // Collect ready bots IN INSERTION ORDER (ascending list index = defeat order) into the
            // reusable scratch (cleared each frame — no per-invocation allocation).
            var ready = _readyRespawns;
            ready.Clear();
            for (int i = 0; i < ctx.PendingBotRespawns.Count; i++)
            {
                if (currentTime >= ctx.PendingBotRespawns[i].dueTime)
                    ready.Add((ctx.PendingBotRespawns[i].view, i));
            }

            if (ready.Count == 0) return;

            // Remove ready entries descending so earlier indices stay valid during removal.
            for (int r = ready.Count - 1; r >= 0; r--)
                ctx.PendingBotRespawns.RemoveAt(ready[r].index);

            // Respawn in insertion order (ready is already ascending by collection index).
            foreach (var entry in ready)
            {
                var bot = entry.bot;
                if (bot == null) continue;

                ctx.BotManager.RespawnBot(bot, playerPos);

                string enemyTypeStr = (bot.EnemyType?.ToString() ?? "none").ToLowerInvariant();
                var pos = bot.LeaderPosition;
                CapyTestLog.Respawned(enemyTypeStr, pos.x, pos.y);
                DemoReport.Inc("total_respawns");
            }
        }
    }
}
