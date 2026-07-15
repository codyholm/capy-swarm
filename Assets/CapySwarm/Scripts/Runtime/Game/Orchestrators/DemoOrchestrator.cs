using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game.Orchestrators
{
    public sealed class DemoOrchestrator
    {
        public void Tick(GameContext ctx, float dt)
        {
            if (ctx == null || !ctx.DemoModeEnabled || ctx.DemoRunEnded)
                return;

            ctx.DemoFrameCount++;
            ctx.DemoSnapshotTimer += dt;

            if (ctx.DemoSnapshotEverySeconds > 0f && ctx.DemoSnapshotTimer >= ctx.DemoSnapshotEverySeconds)
            {
                ctx.DemoSnapshotTimer -= ctx.DemoSnapshotEverySeconds;
                EmitSnapshot(ctx);
            }

            if (ctx.State != null && ctx.State.ElapsedTime >= ctx.DemoRunSeconds)
                EndRun(ctx);
        }

        internal static bool EndRun(GameContext ctx)
        {
            if (ctx == null || !ctx.DemoModeEnabled || ctx.DemoRunEnded)
                return false;

            ctx.DemoRunEnded = true;

            int finalPlayerSize = ctx.PlayerHerd != null ? ctx.PlayerHerd.TotalSize : 0;
            int finalBotCount = ctx.BotManager != null ? ctx.BotManager.Count : 0;

            EmitSnapshot(ctx);
            DemoReport.Write(finalPlayerSize, finalBotCount);

            if (DemoReport.IsEnabled)
                CapyTestLog.Report(DemoReport.Path, "json");

            CapyTestLog.Summary(
                DemoReport.GetCounter("total_spawns"),
                DemoReport.GetCounter("total_pickups"),
                DemoReport.GetCounter("total_battles"),
                DemoReport.GetCounter("total_respawns"),
                finalPlayerSize,
                finalBotCount,
                DemoReport.FailureCount);

            return true;
        }

        private static void EmitSnapshot(GameContext ctx)
        {
            Vector2 playerPosition = ctx.PlayerHerd != null ? ctx.PlayerHerd.LeaderPosition : Vector2.zero;
            int playerSize = ctx.PlayerHerd != null ? ctx.PlayerHerd.TotalSize : 0;
            int botCount = ctx.BotManager != null ? ctx.BotManager.Count : 0;
            float tSeconds = ctx.State != null ? ctx.State.ElapsedTime : 0f;

            CapyTestLog.Snapshot(ctx.DemoFrameCount, tSeconds, playerPosition.x, playerPosition.y, playerSize, botCount);

            int battleScore = ctx.State != null
                ? GameConstants.CalculateScore(ctx.State.MaxHerdSize, ctx.State.BotsDefeated)
                : 0;
            int abilitiesChosen = ctx.State != null ? ctx.State.AbilitiesChosen : 0;
            int nextThreshold = ctx.State != null ? ctx.State.NextAbilityScoreThreshold : 0;
            int pressureLevel = ctx.State != null ? ctx.State.PressureLevel : 0;
            int energySpawnRateLevel = ctx.State != null ? ctx.State.EnergySpawnRateLevel : 0;
            float speedMultiplier = ctx.State != null ? ctx.State.CurrentSpeedMultiplier : 1.0f;

            object botMetrics = null;
            if (ctx.BotManager != null && ctx.BotManager.Bots.Count > 0)
            {
                var bots = ctx.BotManager.Bots;
                var rows = new List<Dictionary<string, object>>(bots.Count);
                for (int i = 0; i < bots.Count; i++)
                {
                    HerdView bot = bots[i];
                    if (bot == null)
                        continue;

                    HerdState.OverlapMetrics metrics = bot.ComputeOverlapMetrics(radiusMultiplier: 1.0f);
                    rows.Add(new Dictionary<string, object>
                    {
                        ["enemy_type"] = bot.EnemyType.HasValue ? bot.EnemyType.Value.ToString().ToLowerInvariant() : "unknown",
                        ["segments"] = metrics.SegmentCount,
                        ["overlap_pairs"] = metrics.OverlapPairs,
                        ["min_separation_ratio"] = metrics.MinSeparationRatio,
                        ["max_penetration_px"] = metrics.MaxPenetrationPx,
                    });
                }
                botMetrics = rows;
            }

            DemoReport.AddSnapshot(
                ctx.DemoFrameCount,
                tSeconds,
                playerPosition.x,
                playerPosition.y,
                playerSize,
                botCount,
                battleScore,
                abilitiesChosen,
                nextThreshold,
                pressureLevel,
                energySpawnRateLevel,
                speedMultiplier,
                botMetrics: botMetrics);
        }
    }
}
