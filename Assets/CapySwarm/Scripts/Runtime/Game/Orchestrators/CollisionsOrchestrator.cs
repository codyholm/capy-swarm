using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Config;
using CapySwarm.Services;
using CapySwarm.Types;
using CapySwarm.UI;

namespace CapySwarm.Game.Orchestrators
{
    /// <summary>
    /// Frame step 10 (pinned order): all player and bot collision/combat resolution in this order:
    ///   food → coin → energy → shield → obstacle → bot battle,
    /// with the player segment-position cache refreshed in the same frame food growth adds a follower,
    /// then bot-vs-food. Load-bearing invariants:
    ///   • ONE battle resolves per frame (break after the first contact that resolves);
    ///   • knockback ALWAYS applies on contact, even while the 1.0s battle cooldown is active;
    ///   • obstacle contact on a physics arena arrives via <see cref="OnPlayerObstacleBumped"/> (the
    ///     HerdView bump event); non-physics arenas poll <see cref="CheckObstacleCollisions"/>.
    ///
    /// All collision math is gameplay pixels (segment positions from HerdState; pickup
    /// <see cref="Pickup.PositionPx"/>; obstacle configs). This class has no MonoBehaviour dependency,
    /// so it is unit-testable headless — the frame-order test drives it with a GameContext directly.
    /// </summary>
    public sealed class CollisionsOrchestrator
    {
        private const float PlayerBoundsMarginPx = 20f;

        /// <summary>Ends the round on a fatal battle (wired to RoundFlowOrchestrator.EndRound). Falls
        /// back to flagging IsGameOver if unset (tests).</summary>
        public Action<GameContext> EndRound { get; set; }

        /// <summary>Visual-only hook: fired once per bot defeat with the defeated bot's LeaderPosition
        /// (GAMEPLAY PX space) -- wired by GameController to spawn/acquire a pooled DefeatBurst
        /// ParticleSystem. Fires from the shared <see cref="HandleBotDefeated"/>, so it covers
        /// BOTH the battle-resolved defeat path (<see cref="CheckBotBattles"/>) and the ability-caused
        /// defeat path (<see cref="HandleAbilityDefeat"/>). Left unset in tests so this class stays MonoBehaviour-free and
        /// headless-testable without it.</summary>
        public Action<Vector2> BotDefeated { get; set; }

        // ==================== FRAME STEP 10: player collisions ====================
        public void CheckPlayerCollisions(GameContext ctx)
        {
            if (ctx?.PlayerHerd == null || ctx.State == null || ctx.State.IsGameOver) return;

            // Cache player segment positions once per frame for all collision checks.
            ctx.PlayerHerd.GetSegmentPositions(ctx.PlayerSegments);

            var playerPos = ctx.PlayerHerd.LeaderPosition;
            float leaderRadius = ctx.PlayerHerd.GetEffectiveLeaderRadius();
            float foodRadius = ctx.PlayerHerd.GetEffectiveFoodRadius();
            float coinRadius = ctx.PlayerHerd.GetEffectiveCoinRadius();

            CheckFoodCollisions(ctx, foodRadius);
            CheckCoinCollisions(ctx, coinRadius);
            CheckEnergyCollisions(ctx, leaderRadius);
            CheckShieldCollisions(ctx, leaderRadius);

            if (!ctx.UsePhysicsObstacles)
                CheckObstacleCollisions(ctx, playerPos, leaderRadius);

            if (ctx.State.IsGameOver)
                return;

            CheckBotBattles(ctx, playerPos);
        }

        // ---- pickups (each collects at most one per frame, then breaks) ----

        private void CheckFoodCollisions(GameContext ctx, float pickupRadius)
        {
            var food = ctx.SnapshotActive(PickupType.Food);
            for (int i = 0; i < food.Count; i++)
            {
                var f = food[i];
                if (!AnySegmentWithin(ctx.PlayerSegments, f.PositionPx, pickupRadius))
                    continue;

                SpawningOrchestrator.EmitLifecycleRelease(ctx, f, "collected");
                ApplyPlayerFoodTick(ctx, f.PositionPx);
                DemoReport.Inc("total_pickups");
                break;
            }
        }

        /// <summary>
        /// Grow the player herd exactly like a real food pickup (segment-growth cadence, MaxHerdSize
        /// tracking, the same-frame segment-cache refresh). <c>internal</c> (was private) so
        /// AbilitiesOrchestrator's <c>ApplyPlayerFoodTick</c> callback (PicnicPatch feed ticks) reuses
        /// this one growth path instead of duplicating it. <paramref name="source"/> tags the CapyTestLog "by" field so
        /// ability-driven feeds are distinguishable from real pickups without changing the existing
        /// pickup call site's logged output (default "player" reproduces it byte-for-byte).
        /// </summary>
        internal void ApplyPlayerFoodTick(GameContext ctx, Vector2 worldPositionPx, string source = "player")
        {
            var state = ctx.State;
            if (AnimationSettings.ShouldAnimate)
                ctx.PlayerHerd.PulseLeader();
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.FoodPickup);

            ctx.FoodEatenThisRound++;
            if (ctx.FoodEatenThisRound >= GameConstants.FoodPerSegment)
            {
                ctx.PlayerHerd.Grow(GameConstants.FoodGrowthAmount);
                ctx.FoodEatenThisRound = 0;
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.Grow);

                if (ctx.PlayerHerd.TotalSize > state.MaxHerdSize)
                    state.MaxHerdSize = ctx.PlayerHerd.TotalSize;

                // Keep later pickup checks THIS frame aligned with the newly-added follower.
                ctx.PlayerHerd.GetSegmentPositions(ctx.PlayerSegments);
            }

            CapyTestLog.Pickup("food", source, ctx.PlayerHerd.TotalSize);
            if (source != "player" && DemoReport.IsEnabled)
            {
                DemoReport.AddBalanceEvent(
                    ctx.DemoFrameCount,
                    state.ElapsedTime,
                    "ability_food_tick",
                    new Dictionary<string, object>
                    {
                        ["source"] = source,
                        ["resulting_herd_size"] = ctx.PlayerHerd.TotalSize,
                    });
            }
        }

        private void CheckCoinCollisions(GameContext ctx, float pickupRadius)
        {
            var coins = ctx.SnapshotActive(PickupType.Coin);
            for (int i = 0; i < coins.Count; i++)
            {
                var c = coins[i];
                if (!AnySegmentWithin(ctx.PlayerSegments, c.PositionPx, pickupRadius))
                    continue;

                PickupSource source = c.Source;
                if (source != PickupSource.Ambient && source != PickupSource.BattleReward)
                    continue;

                ctx.State.CoinPickupsCollected++;
                ctx.State.CoinsCollected++;
                if (AnimationSettings.ShouldAnimate)
                    ctx.PlayerHerd.PulseLeader();
                SpawningOrchestrator.EmitLifecycleRelease(ctx, c, "collected");

                CapyTestLog.Pickup("coin", "player", ctx.PlayerHerd.TotalSize);
                DemoReport.Inc("total_pickups");
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.CoinPickup);
                break;
            }
        }

        private void CheckEnergyCollisions(GameContext ctx, float leaderRadius)
        {
            if (ctx.State.Mode != GameMode.Endless) return;

            float pickupRadius = leaderRadius + GameConstants.EnergyCollisionRadius;
            var energy = ctx.SnapshotActive(PickupType.Energy);
            for (int i = 0; i < energy.Count; i++)
            {
                var e = energy[i];
                if (!AnySegmentWithin(ctx.PlayerSegments, e.PositionPx, pickupRadius))
                    continue;

                if (ctx.State.LivesRemaining >= GameConstants.EndlessMaxLives)
                    return;

                ctx.State.LivesRemaining++;
                SpawningOrchestrator.EmitLifecycleRelease(ctx, e, "collected");

                CapyTestLog.Pickup("energy", "player", ctx.PlayerHerd.TotalSize);
                DemoReport.Inc("total_pickups");
                break;
            }
        }

        private void CheckShieldCollisions(GameContext ctx, float leaderRadius)
        {
            float pickupRadius = leaderRadius + GameConstants.ShieldPickupCollisionRadius;
            var shields = ctx.SnapshotActive(PickupType.Shield);
            for (int i = 0; i < shields.Count; i++)
            {
                var s = shields[i];
                if (!AnySegmentWithin(ctx.PlayerSegments, s.PositionPx, pickupRadius))
                    continue;

                GrantShield(ctx, GameConstants.ShieldDuration);
                SpawningOrchestrator.EmitLifecycleRelease(ctx, s, "collected");
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ShieldPickup);

                CapyTestLog.Pickup("shield", "player", ctx.PlayerHerd.TotalSize);
                DemoReport.Inc("total_pickups");
                break;
            }
        }

        // ---- obstacles ----

        /// <summary>Non-physics arenas: poll obstacle configs. Physics arenas use the bump event.</summary>
        public void CheckObstacleCollisions(GameContext ctx, Vector2 playerPos, float leaderRadius)
        {
            var configs = ctx.State.ArenaConfig?.ObstacleConfigs;
            if (configs == null) return;

            foreach (var obstacle in configs)
            {
                if (CollisionHelper.IsWithinRadius(playerPos, obstacle.GetPosition(), leaderRadius + obstacle.Radius))
                {
                    HandleObstacleHit(ctx, obstacle.GetPosition());
                    break;
                }
            }
        }

        /// <summary>Physics arenas: called from HerdView.ObstacleBumped with the obstacle collider.</summary>
        public void OnPlayerObstacleBumped(GameContext ctx, Collider2D obstacle)
        {
            if (ctx?.State == null || ctx.State.IsGameOver || obstacle == null) return;
            Vector2 obstaclePosPx = ctx.UnitsToPx(obstacle.transform.position);
            HandleObstacleHit(ctx, obstaclePosPx);
        }

        private void HandleObstacleHit(GameContext ctx, Vector2 obstaclePosPx)
        {
            var state = ctx.State;
            bool canTakeDamage = (state.ElapsedTime - state.LastObstacleHitTime) >= GameConstants.ObstacleHitCooldown;

            if (canTakeDamage)
            {
                state.LastObstacleHitTime = state.ElapsedTime;

                if (!TryAbsorbIncomingHit(ctx, "obstacle", ctx.PlayerHerd.LeaderPosition))
                {
                    ctx.PlayerHerd.Shrink(GameConstants.ObstacleCollisionPenalty);
                    ctx.PlayerHerd.FlashDamage();
                    ctx.PlayerHerd.StartDamageFlicker(GameConstants.DamageFlickerDuration);
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.HitObstacle);

                    if (state.Mode == GameMode.Endless && ctx.PlayerHerd.TotalSize <= 1)
                    {
                        state.LivesRemaining--;
                        AddLifeLostEvent(ctx, "obstacle");
                        if (state.LivesRemaining > 0)
                        {
                            Vector2 safe = SpawnHelper.FindSafeSpawnNearCenter(state.ArenaConfig, 40f, 30f);
                            ctx.PlayerHerd.SetLeaderPosition(safe);
                        }
                        else
                        {
                            // Physics contacts arrive inside a Rigidbody2D callback, where ending
                            // the round would re-enter UI, persistence, audio, and movement work.
                            // LivesRemaining == 0 is finalized by frame step 6 on the next fixed
                            // update. Polled obstacles are already inside the frame loop and can
                            // finish immediately so no later simulation work runs this step.
                            ApplyPlayerObstacleKnockback(ctx, obstaclePosPx);
                            if (!ctx.UsePhysicsObstacles)
                                InvokeEndRound(ctx);
                            return;
                        }
                    }
                }
            }

            // ALWAYS knockback (even while damage is on cooldown).
            ApplyPlayerObstacleKnockback(ctx, obstaclePosPx);
        }

        // ---- bot battles ----

        public void CheckBotBattles(GameContext ctx, Vector2 playerPos)
        {
            var state = ctx.State;
            var bots = ctx.BotManager?.Bots;
            if (bots == null) return;

            bool isGodMode = state.ArenaId == ArenaId.SpriteShowcase;
            bool canResolveBattle = (state.ElapsedTime - state.LastBotBattleTime) >= GameConstants.BotBattleCooldown;

            ctx.PlayerHerd.GetSegmentPositions(ctx.PlayerSegments);

            for (int i = bots.Count - 1; i >= 0; i--)
            {
                var bot = bots[i];
                if (bot == null || !bot.Visible) continue;

                bot.GetSegmentPositions(ctx.BotSegments);
                float contactRadius = ctx.PlayerHerd.EffectiveCollisionRadius + bot.EffectiveCollisionRadius;

                if (!CollisionHelper.AnyPointsWithinRadius(ctx.PlayerSegments, ctx.BotSegments, contactRadius))
                    continue;

                Vector2 closestBotSegmentPos = ClosestBotSegment(ctx, bot.LeaderPosition, out float minDistSq);

                // Always separate on contact so herds don't "meld" while overlapping.
                ApplyPlayerBotBattleKnockback(ctx, closestBotSegmentPos);

                if (bot.IsSpawnProtected)
                    break;

                if (!canResolveBattle)
                    break;

                if (CapyTestLog.IsEnabled)
                {
                    float leaderDistance = Vector2.Distance(playerPos, bot.LeaderPosition);
                    float minSegmentDistance = float.IsFinite(minDistSq) ? Mathf.Sqrt(minDistSq) : float.PositiveInfinity;
                    CapyTestLog.BattleContact(leaderDistance, minSegmentDistance, contactRadius);
                }

                state.LastBotBattleTime = state.ElapsedTime;

                int playerSizeBefore = ctx.PlayerHerd.TotalSize;
                int botSizeBefore = bot.TotalSize;
                (int playerDelta, int botDelta) = BattleHelper.ResolveBattle(playerSizeBefore, botSizeBefore);

                if (playerDelta > 0)
                {
                    ctx.PlayerHerd.Grow(playerDelta);
                    // Decorative motion is gated at the request site; FlashVictory remains separate
                    // informational feedback.
                    if (AnimationSettings.ShouldAnimate)
                        ctx.PlayerHerd.PulseLeader();
                    ctx.PlayerHerd.FlashVictory();
                }
                else if (playerDelta < 0)
                {
                    if (!isGodMode && !TryAbsorbIncomingHit(ctx, "battle", ctx.PlayerHerd.LeaderPosition))
                    {
                        if (ctx.PlayerHerd.TotalSize <= 1)
                        {
                            if (state.Mode == GameMode.Endless)
                            {
                                state.LivesRemaining--;
                                AddLifeLostEvent(ctx, "battle");
                                AddBattleResolvedEvent(ctx, bot, playerSizeBefore, botSizeBefore, playerDelta, botDelta);
                                DemoReport.Inc("total_battles");
                                if (state.LivesRemaining > 0)
                                {
                                    Vector2 safe = SpawnHelper.FindSafeSpawnNearCenter(state.ArenaConfig, 40f, 30f);
                                    ctx.PlayerHerd.SetLeaderPosition(safe);
                                    return;
                                }
                            }

                            if (state.Mode != GameMode.Endless)
                            {
                                AddBattleResolvedEvent(ctx, bot, playerSizeBefore, botSizeBefore, playerDelta, botDelta);
                                DemoReport.Inc("total_battles");
                            }
                            InvokeEndRound(ctx);
                            return;
                        }

                        int intendedLoss = -playerDelta;
                        int actualLoss = Mathf.Min(intendedLoss, ctx.PlayerHerd.FollowerCount);
                        if (actualLoss > 0)
                        {
                            ctx.PlayerHerd.Shrink(actualLoss);
                            ctx.PlayerHerd.FlashDamage();
                            ctx.PlayerHerd.StartDamageFlicker(GameConstants.DamageFlickerDuration);
                            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.Damage);
                        }
                    }
                }

                if (botDelta > 0)
                    bot.Grow(botDelta);
                else if (botDelta < 0)
                    bot.Shrink(-botDelta);

                if (ctx.PlayerHerd.TotalSize > state.MaxHerdSize)
                    state.MaxHerdSize = ctx.PlayerHerd.TotalSize;

                string battleResult = playerDelta > 0 ? "player_won" : (botDelta > 0 ? "bot_won" : "draw");
                CapyTestLog.Battle(playerSizeBefore, ctx.PlayerHerd.TotalSize, botSizeBefore, bot.TotalSize, battleResult);
                DemoReport.Inc("total_battles");
                AddBattleResolvedEvent(ctx, bot, playerSizeBefore, botSizeBefore, playerDelta, botDelta);

                if (BattleHelper.IsDefeated(bot.TotalSize))
                    HandleBotDefeated(ctx, bot, botSizeBefore);

                break; // one battle per frame
            }
        }

        private void HandleBotDefeated(GameContext ctx, HerdView bot, int botSizeBeforeDefeat)
        {
            var state = ctx.State;
            state.BotsDefeated++;

            if (BotDefeated != null)
                BotDefeated(bot.LeaderPosition);

            // Use a bigger PulseLeader pop than the routine
            // per-exchange win above, on the ONE shared defeat hook so both the battle-resolved and
            // ability-caused defeat paths get it for free. ctx.PlayerHerd can be null in headless
            // ability-defeat tests/paths that never wire a live player herd, so this stays null-safe.
            // Decorative motion is gated at the request site without changing defeat resolution.
            if (AnimationSettings.ShouldAnimate)
                ctx.PlayerHerd?.PulseLeader(GameConstants.DefeatCelebrationPulseScale);

            int coinsToSpawn = BattleHelper.GetDefeatCoins(botSizeBeforeDefeat);
            SpawningOrchestrator.SpawnBattleRewardCoins(
                ctx,
                bot.LeaderPosition,
                coinsToSpawn);

            // PendingBotRespawns is an insertion-ordered List, not a Dictionary —
            // scan for the bot to avoid double-scheduling (a defeated bot is hidden + scheduled once).
            bool alreadyScheduled = false;
            for (int i = 0; i < ctx.PendingBotRespawns.Count; i++)
            {
                if (ctx.PendingBotRespawns[i].view == bot) { alreadyScheduled = true; break; }
            }

            if (!alreadyScheduled)
            {
                bot.Visible = false;
                float delaySeconds = GameRng.RangeF(GameConstants.BotRespawnDelaySeconds, GameConstants.BotRespawnDelaySeconds + 2f);
                float respawnTime = state.ElapsedTime + delaySeconds;
                ctx.PendingBotRespawns.Add((bot, respawnTime));

                string enemyTypeStr = (bot.EnemyType?.ToString() ?? "none").ToLowerInvariant();
                CapyTestLog.RespawnScheduled(enemyTypeStr, delaySeconds, ctx.DemoFrameCount, state.ElapsedTime);
            }
        }

        /// <summary>
        /// The narrow entry point <see cref="AbilitiesOrchestrator"/>'s
        /// <c>DamageBotHerd</c> callback funnels an ability-caused defeat through — applies the EXACT
        /// SAME defeat handling a battle-resolved defeat gets (<see cref="HandleBotDefeated"/>: coins,
        /// <see cref="BattleHelper.GetDefeatCoins"/>, respawn scheduling), given an already-resolved
        /// <see cref="HerdView"/> (AbilitiesOrchestrator resolves the <c>AbilityBotHandle</c> via
        /// <c>ctx.BotManager</c> before calling this), plus the <c>ability_defeat</c> telemetry event
        /// that's specific to ABILITY-caused defeats (a battle-vs-battle defeat never emits it). No
        /// duplicated defeat logic — this calls the one private <see cref="HandleBotDefeated"/> and
        /// adds telemetry on top.
        /// </summary>
        internal void HandleAbilityDefeat(GameContext ctx, HerdView bot, int botSizeBeforeDefeat, AbilityId source, int damage)
        {
            HandleBotDefeated(ctx, bot, botSizeBeforeDefeat);

            float tSeconds = ctx.State?.ElapsedTime ?? 0f;
            CapyTestLog.AbilityDefeat(ctx.DemoFrameCount, tSeconds, source.ToString(), damage);
            DemoReport.AddAbilityEvent(ctx.DemoFrameCount, tSeconds, "ability_defeat", source.ToString(),
                new Dictionary<string, object> { ["damage"] = damage });
        }

        // ==================== FRAME STEP 10b: bots eat food ====================
        public void CheckBotFoodCollisions(GameContext ctx)
        {
            if (ctx?.State == null || ctx.State.IsGameOver) return;

            var bots = ctx.BotManager?.Bots;
            if (bots == null || bots.Count == 0) return;

            var food = ctx.SnapshotActive(PickupType.Food);
            if (food.Count == 0) return;

            // Copy the snapshot into a dedicated reusable buffer (GC-free, mirrors the other scratch
            // lists): SnapshotActive reuses ActiveScratch, and we mutate this list — nulling out
            // consumed entries — across multiple bots (each eats at most one), so it needs its own.
            var foodList = ctx.BotFoodScratch;
            foodList.Clear();
            foodList.AddRange(food);

            foreach (var bot in bots)
            {
                if (bot == null || !bot.Visible) continue;

                var botPos = bot.LeaderPosition;
                float pickupRadius = bot.GetEffectiveFoodRadius();

                for (int i = 0; i < foodList.Count; i++)
                {
                    var f = foodList[i];
                    if (f == null) continue;
                    if (!CollisionHelper.IsWithinRadius(botPos, f.PositionPx, pickupRadius))
                        continue;

                    foodList[i] = null; // consumed
                    if (AnimationSettings.ShouldAnimate)
                        bot.PulseLeader();
                    SpawningOrchestrator.EmitLifecycleRelease(ctx, f, "collected");
                    bot.Grow(GameConstants.FoodGrowthAmount);
                    break;
                }
            }
        }

        // ==================== shared helpers ====================

        private static bool AnySegmentWithin(List<Vector2> segments, Vector2 point, float radius)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                if (CollisionHelper.IsWithinRadius(segments[i], point, radius))
                    return true;
            }
            return false;
        }

        private static Vector2 ClosestBotSegment(GameContext ctx, Vector2 fallback, out float minDistSq)
        {
            Vector2 closest = fallback;
            minDistSq = float.PositiveInfinity;
            for (int p = 0; p < ctx.PlayerSegments.Count; p++)
            {
                var pPos = ctx.PlayerSegments[p];
                for (int b = 0; b < ctx.BotSegments.Count; b++)
                {
                    float d2 = (pPos - ctx.BotSegments[b]).sqrMagnitude;
                    if (d2 < minDistSq)
                    {
                        minDistSq = d2;
                        closest = ctx.BotSegments[b];
                    }
                }
            }
            return closest;
        }

        /// <summary><c>internal</c> so AbilitiesOrchestrator's <c>GrantTimedShield</c>
        /// callback reuses the shield-grant path pickups use, rather than
        /// duplicating the RoundState field writes.</summary>
        internal void GrantShield(GameContext ctx, float durationSeconds)
        {
            var state = ctx.State;
            state.HasActiveShield = true;
            state.ShieldExpiresAt = state.ElapsedTime + durationSeconds;
            RefreshShieldVisual(ctx);
        }

        private bool TryAbsorbIncomingHit(GameContext ctx, string source, Vector2 popupPositionPx)
        {
            var state = ctx.State;
            bool absorbed = false;
            bool refreshAfterAbsorb = false;
            string provider = null;

            if (state.HasActiveShield)
            {
                state.HasActiveShield = false;
                absorbed = true;
                refreshAfterAbsorb = true;
                provider = "pickup_shield";
            }
            else if (ctx.Abilities?.TryConsumeBubbleGuardCharge() ?? false)
            {
                absorbed = true;
                provider = "bubble_guard";
            }

            if (!absorbed)
                return false;

            if (source == "battle")
                ctx.PlayerHerd?.StartDamageFlicker(GameConstants.DamageFlickerDuration);

            if (refreshAfterAbsorb)
                RefreshShieldVisual(ctx);
            if (DemoReport.IsEnabled)
            {
                DemoReport.AddBalanceEvent(
                    ctx.DemoFrameCount,
                    state.ElapsedTime,
                    "incoming_hit_absorbed",
                    new Dictionary<string, object>
                    {
                        ["cause"] = source,
                        ["provider"] = provider,
                    });
            }
            return true;
        }

        private static void AddLifeLostEvent(GameContext ctx, string cause)
        {
            if (!DemoReport.IsEnabled || ctx?.State == null)
                return;

            DemoReport.AddBalanceEvent(
                ctx.DemoFrameCount,
                ctx.State.ElapsedTime,
                "life_lost",
                new Dictionary<string, object>
                {
                    ["cause"] = cause,
                    ["remaining_lives"] = ctx.State.LivesRemaining,
                });
        }

        private static void AddBattleResolvedEvent(
            GameContext ctx,
            HerdView bot,
            int playerSizeBefore,
            int botSizeBefore,
            int playerDelta,
            int botDelta)
        {
            if (!DemoReport.IsEnabled || ctx?.State == null || bot == null)
                return;

            int playerSizeAfter = ctx.PlayerHerd != null
                ? ctx.PlayerHerd.TotalSize
                : playerSizeBefore + playerDelta;
            string result = playerDelta > 0 ? "player_won" : (botDelta > 0 ? "bot_won" : "draw");
            DemoReport.AddBalanceEvent(
                ctx.DemoFrameCount,
                ctx.State.ElapsedTime,
                "battle_resolved",
                new Dictionary<string, object>
                {
                    ["player_size_before"] = playerSizeBefore,
                    ["player_size_after"] = playerSizeAfter,
                    ["bot_size_before"] = botSizeBefore,
                    ["bot_size_after"] = bot.TotalSize,
                    ["result"] = result,
                    ["enemy_type"] = bot.EnemyType.HasValue
                        ? bot.EnemyType.Value.ToString().ToLowerInvariant()
                        : "unknown",
                });
        }

        /// <summary><c>internal static</c> so AbilitiesOrchestrator's
        /// <c>RefreshShieldVisual</c> callback can call this directly. It is BubbleGuard-aware
        /// (reads <see cref="AbilitySystem.HasBubbleGuardCharges"/>) and adds the actual charge count
        /// (bubbles around the hero, count = charges) and evolution stage (bubble tint) alongside
        /// the existing visible/hidden bool; a plain pickup shield (no BubbleGuard) still shows as a
        /// single generic bubble.</summary>
        internal static void RefreshShieldVisual(GameContext ctx)
        {
            bool bubbleGuardActive = ctx.Abilities?.HasBubbleGuardCharges ?? false;
            bool visible = ctx.State.HasActiveShield || bubbleGuardActive;
            int chargeCount = bubbleGuardActive ? (ctx.Abilities?.BubbleGuardChargeCount ?? 0) : 0;
            int stage = bubbleGuardActive ? (ctx.Abilities?.BubbleGuardStage ?? -1) : -1;
            ctx.PlayerHerd?.SetShieldActive(visible, chargeCount, stage);
        }

        private void ApplyPlayerObstacleKnockback(GameContext ctx, Vector2 obstaclePositionPx)
            => ApplyKnockback(ctx, obstaclePositionPx, GameConstants.ObstacleCollisionBounce);

        private void ApplyPlayerBotBattleKnockback(GameContext ctx, Vector2 botPositionPx)
            => ApplyKnockback(ctx, botPositionPx, GameConstants.BotBattleKnockback);

        private void ApplyKnockback(GameContext ctx, Vector2 sourcePositionPx, float distancePx)
        {
            var state = ctx.State;
            if (ctx.PlayerHerd == null || state?.ArenaConfig == null) return;

            Vector2 dir = ctx.PlayerHerd.LeaderPosition - sourcePositionPx;
            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = ctx.PlayerHerd.TargetDirection.sqrMagnitude > 0.0001f
                    ? -ctx.PlayerHerd.TargetDirection
                    : new Vector2(0f, 1f); // gameplay-space "down"
            }

            Vector2 newPos = ctx.PlayerHerd.LeaderPosition + dir.normalized * distancePx;
            newPos = new Vector2(
                Mathf.Clamp(newPos.x, PlayerBoundsMarginPx, state.ArenaConfig.Width - PlayerBoundsMarginPx),
                Mathf.Clamp(newPos.y, PlayerBoundsMarginPx, state.ArenaConfig.Height - PlayerBoundsMarginPx));

            ctx.PlayerHerd.NudgeLeaderTo(newPos);
        }

        private void InvokeEndRound(GameContext ctx)
        {
            if (EndRound != null)
                EndRound(ctx);
            else if (ctx.State != null)
                ctx.State.IsGameOver = true;
        }
    }
}
