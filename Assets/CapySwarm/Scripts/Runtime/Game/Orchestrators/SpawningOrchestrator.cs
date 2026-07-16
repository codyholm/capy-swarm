using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game.Orchestrators
{
    public sealed class SpawningOrchestrator
    {
        private static readonly Vector2 PreferHalfSizePx = new Vector2(1080f, 1920f) * 0.65f;

        // ==================== FRAME STEP 7: spawning ====================
        public void UpdateSpawning(GameContext ctx, float dt)
        {
            var state = ctx?.State;
            if (state?.ArenaConfig == null || ctx.Pickups == null) return;

            ctx.AvoidPoints.Clear();
            if (ctx.PlayerHerd != null)
                ctx.AvoidPoints.Add(ctx.PlayerHerd.LeaderPosition);

            // --- food ---
            float foodInterval = SpawnController.GetFoodSpawnIntervalSeconds(
                state.ArenaConfig.FoodSpawnRatePerSecond,
                state.ArenaConfig.Tuning?.FoodSpawnRateMultiplier ?? 1f);

            if (ctx.SpawnController.TryConsumeFoodSpawn(dt, foodInterval, ctx.ActiveCount(PickupType.Food), state.ArenaConfig.MaxFoodCount))
            {
                var pos = TryGetValidSpawnPoint(ctx, GameConstants.FoodRadius + 6f, ctx.AvoidPoints, 80f, 50f);
                if (pos.HasValue)
                    SpawnController.SpawnFood(ctx.Pickups, pos.Value);
            }

            // --- coins (periodic random burst) ---
            if (ctx.SpawnController.TryConsumeCoinSpawn(dt, GameConstants.CoinSpawnInterval, ctx.ActiveCount(PickupType.Coin), GameConstants.CoinMaxCount))
            {
                int remaining = GameConstants.CoinMaxCount - ctx.ActiveCount(PickupType.Coin);
                int toSpawn = Mathf.Min(remaining, SpawnController.GetRandomCoinSpawnAmount(
                    GameConstants.CoinSpawnAmountMin, GameConstants.CoinSpawnAmountMax));

                for (int i = 0; i < toSpawn; i++)
                {
                    var pos = TryGetValidSpawnPoint(ctx, GameConstants.CoinRadius + 6f, ctx.AvoidPoints, 100f, 50f);
                    if (pos.HasValue)
                        SpawnController.SpawnCoinAt(ctx.Pickups, pos.Value, GameConstants.CoinMaxCount, () => ctx.ActiveCount(PickupType.Coin));
                }
            }

            // --- shield ---
            if (ctx.SpawnController.TryConsumeShieldSpawn(dt, GameConstants.ShieldSpawnInterval, ctx.ActiveCount(PickupType.Shield), GameConstants.ShieldMaxCount))
            {
                var pos = TryGetValidSpawnPoint(ctx, GameConstants.ShieldSpawnClearance, ctx.AvoidPoints, 120f, 60f);
                if (pos.HasValue)
                    SpawnController.SpawnShield(ctx.Pickups, pos.Value);
            }

            // --- energy (endless only) ---
            if (state.Mode == GameMode.Endless)
            {
                if (ctx.SpawnController.TryConsumeEnergySpawn(dt,
                        () => GameConstants.GetEndlessEnergySpawnInterval(state.EnergySpawnRateLevel),
                        ctx.ActiveCount(PickupType.Energy), GameConstants.EnergyMaxCount))
                {
                    var pos = TryGetValidSpawnPoint(ctx, GameConstants.EnergyRadius + 6f, ctx.AvoidPoints, 120f, 60f);
                    if (pos.HasValue)
                        SpawnController.SpawnEnergy(ctx.Pickups, pos.Value);
                }
            }
        }

        // ==================== FRAME STEP 8: shield timer ====================
        public void UpdateShield(GameContext ctx)
        {
            var state = ctx?.State;
            if (state == null) return;

            if (state.HasActiveShield && state.ElapsedTime >= state.ShieldExpiresAt)
            {
                state.HasActiveShield = false;
                bool visible = state.HasActiveShield || (ctx.Abilities?.HasBubbleGuardCharges ?? false);
                ctx.PlayerHerd?.SetShieldActive(visible);
            }
        }

        // ==================== round bootstrap: initial food burst ====================
        public void SpawnInitialFood(GameContext ctx)
        {
            var state = ctx?.State;
            if (state?.ArenaConfig == null || ctx.Pickups == null) return;

            ctx.AvoidPoints.Clear();
            if (ctx.PlayerHerd != null)
                ctx.AvoidPoints.Add(ctx.PlayerHerd.LeaderPosition);

            int initialCount = Mathf.Min(GameConstants.InitialFoodCount, state.ArenaConfig.MaxFoodCount);
            for (int i = 0; i < initialCount; i++)
            {
                var pos = TryGetValidSpawnPoint(ctx, GameConstants.FoodRadius + 6f, ctx.AvoidPoints, 80f, 50f);
                if (pos.HasValue)
                    SpawnController.SpawnFood(ctx.Pickups, pos.Value);
            }
        }

        // ==================== spawn-point finder (shared by pickups + BotManager) ====================
        public Vector2? TryGetValidSpawnPoint(
            GameContext ctx,
            float clearanceRadius,
            List<Vector2> avoidPoints,
            float avoidRadius,
            float margin,
            int maxAttempts = 30)
        {
            var state = ctx?.State;
            if (state?.ArenaConfig == null) return null;

            Rect arena = ctx.ArenaBoundsPx;

            // Prefer a box around the player first (viewport bias), then the full arena.
            Vector2 center = ctx.PlayerHerd != null
                ? ctx.PlayerHerd.LeaderPosition
                : new Vector2(state.ArenaConfig.Width / 2f, state.ArenaConfig.Height / 2f);

            Rect preferred = IntersectRect(
                new Rect(center.x - PreferHalfSizePx.x, center.y - PreferHalfSizePx.y, PreferHalfSizePx.x * 2f, PreferHalfSizePx.y * 2f),
                arena);

            if (preferred.width > 0f && preferred.height > 0f)
            {
                var hit = FindValidPoint(ctx, preferred, clearanceRadius, avoidPoints, avoidRadius, margin, maxAttempts);
                if (hit.HasValue) return hit;
            }

            return FindValidPoint(ctx, arena, clearanceRadius, avoidPoints, avoidRadius, margin, maxAttempts);
        }

        public static bool IsSpawnCandidateValid(
            GameContext ctx,
            Vector2 candidate,
            float clearanceRadius,
            float arenaInset)
        {
            if (ctx?.State?.ArenaConfig == null)
                return false;

            Rect arena = ctx.ArenaBoundsPx;
            if (candidate.x < arena.xMin + arenaInset || candidate.x > arena.xMax - arenaInset ||
                candidate.y < arena.yMin + arenaInset || candidate.y > arena.yMax - arenaInset)
            {
                return false;
            }

            if (ctx.UsePhysicsObstacles)
                return SpawnHelper.IsPointClearConfig(ctx.State.ArenaConfig, candidate, clearanceRadius);

            return SpawnHelper.IsPointClearRects(ctx.ObstacleRects, candidate);
        }

        private static Vector2? FindValidPoint(
            GameContext ctx,
            Rect bounds,
            float clearanceRadius,
            List<Vector2> avoidPoints,
            float avoidRadius,
            float margin,
            int maxAttempts)
        {
            if (ctx.UsePhysicsObstacles && ctx.State?.ArenaConfig != null)
                return SpawnHelper.TryGetValidPointWithObstacleClearance(
                    bounds, ctx.State.ArenaConfig, clearanceRadius, avoidPoints, avoidRadius, margin, maxAttempts);

            return SpawnHelper.TryGetValidPointInBounds(
                bounds, ctx.ObstacleRects, avoidPoints, avoidRadius, margin, maxAttempts);
        }

        private static Rect IntersectRect(Rect a, Rect b)
        {
            float xMin = Mathf.Max(a.xMin, b.xMin);
            float yMin = Mathf.Max(a.yMin, b.yMin);
            float xMax = Mathf.Min(a.xMax, b.xMax);
            float yMax = Mathf.Min(a.yMax, b.yMax);
            if (xMax <= xMin || yMax <= yMin)
                return new Rect(0f, 0f, 0f, 0f);
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }
    }
}
