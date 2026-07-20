using System;
using System.Collections.Generic;
using CapySwarm.Game;
using CapySwarm.Rendering;
using CapySwarm.Types;
using UnityEngine;

// Ability rules remain headless-safe by recording null visual handles when visual creation is disabled.
namespace CapySwarm.Game.Abilities
{
    /// <summary>
    /// Owns per-run battle ability runtime state.
    /// </summary>
    public sealed class AbilitySystem
    {
        private readonly AbilityEffectContext _context;
        private readonly Dictionary<AbilityId, AbilityRuntimeState> _runtimeStates = new();

        public AbilitySystem(AbilityEffectContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        private readonly List<Vector2> _reusableSegmentPositions = new();
        private readonly HashSet<int> _reusableHitBots = new();
        private readonly List<SnackProjectile> _snackProjectiles = new();
        private readonly List<SnackCrumbZone> _snackCrumbZones = new();
        private readonly List<MudPuddleEffect> _mudPuddles = new();
        private PicnicPatchEffect _picnicPatch;
        private readonly List<BotStagger> _botStaggers = new();

        // ==================== Pooled visual templates ====================
        // AbilityEffectPool keys inactive instances by template reference. Stable static templates
        // therefore preserve pooled instances across rounds. Unity's overridden
        // `UnityEngine.Object == null` check rebuilds destroyed templates after scene or domain reloads.
        // Templates are built only when visual creation is enabled.
        private static GameObject _snackProjectileTemplate;
        private static GameObject _thunderLashTemplate;
        private static GameObject _circleZoneTemplate;   // MudPuddle + PicnicPatch
        private static GameObject _circleEffectTemplate; // HerdRoar + BubbleGuard break-pop

        private const int EffectFillSortingOrder = 1;
        private const int EffectOutlineSortingOrder = 2;
        private const float SnackProjectileVisualRadiusUnits = 10f / ViewScale.PixelsPerUnit;
        private const float SnackProjectileSafetyMarginSeconds = 1f; // AbilitySystem explicitly releases these; this is just a leak guard
        private const float ThunderLashLifetimeSeconds = 0.16f;
        private const float CircleZoneSafetyNetLifetimeSeconds = 90f; // explicit-release effect (relocated/expired by pure rules); generous leak guard only
        private const float CircleEffectPulseStartScale = 0.55f;
        private const float CircleEffectPulseEndScale = 1.05f;

        // ==================== Per-ability evolution behaviors ====================
        // Each effect is gated by its required stage or tier, so lower tiers never evaluate it.
        private const float SnackCrumbZoneRadius = 26f;              // Buffet Barrage (SnackToss stage 2)
        private const float SnackCrumbZoneLifetimeSeconds = 1.4f;
        private const float SnackCrumbZoneTickSeconds = 0.5f;
        private const int SnackCrumbZoneDamage = 1;
        private const float MudPuddleSinkBurstRadius = 40f;           // Quagmire (MudPuddle stage 2)
        private const float MudPuddleSinkBurstLifetimeSeconds = 0.4f;
        private const float ThunderLashTwinTempestForkDegrees = 20f;  // Twin Tempest (ThunderLash tier 5): angle between the two lashes
        private const float ThunderLashEvolvedWidthMultiplier = 1.3f; // Storm Lash/Twin Tempest (stage >= 1): crackle reads thicker
        private const float FortressPopInvulnSeconds = 1.5f;          // Fortress Pop (BubbleGuard tier 5): brief invuln after the break pop

        private const float PicnicGardenPatchPickupCadenceSeconds = 6f;    // Garden Patch (PicnicPatch stage 1): placeholder sprout interval
        private const float PicnicGardenPatchPickupRadiusFactor = 0.82f;  // keep the sprout comfortably inside the patch's own footprint
        private const int PicnicGardenPatchMaxSpawnAttempts = 30;
        private const float PicnicGrandPicnicSpeedMultiplier = 1.15f;     // Grand Picnic (PicnicPatch stage 2): gentle aura while inside
        private const float PicnicGrandPicnicAuraRefreshSeconds = 0.4f;   // re-granted every tick the player stays inside (refresh-not-stack)
        private const float HerdRoarStampedeSpeedMultiplier = 1.4f;       // Stampede Roar (HerdRoar tier 5): brief surge on cast
        private const float HerdRoarStampedeSpeedDurationSeconds = 2f;
        private const float HerdRoarBattleCryStaggerMultiplier = 0.15f;   // Battle Cry (HerdRoar stage 1): brief fear-stagger
        private const float HerdRoarBattleCryStaggerDurationSeconds = 1.2f;

        public bool HasBubbleGuardCharges
            => _runtimeStates.TryGetValue(AbilityId.BubbleGuard, out var runtimeState)
                && runtimeState.ChargeCount > 0;

        /// <summary>Current BubbleGuard shield-charge count (0 if BubbleGuard isn't active) — feeds
        /// <see cref="CapySwarm.Game.Orchestrators.CollisionsOrchestrator.RefreshShieldVisual"/>'s
        /// "bubbles around the hero, count = charges" display.</summary>
        public int BubbleGuardChargeCount
            => _runtimeStates.TryGetValue(AbilityId.BubbleGuard, out var runtimeState) ? runtimeState.ChargeCount : 0;

        /// <summary>The wired callback contract this instance runs against — exposed (read-only) so
        /// tests can invoke one <see cref="AbilityEffectContext"/> delegate directly and assert its
        /// observable effect without needing to force a
        /// full ability cast through the pure rules to exercise the wiring underneath it.</summary>
        public AbilityEffectContext EffectContext => _context;

        public void ResetFromState(RoundState state)
        {
            _runtimeStates.Clear();
            ClearSnackProjectiles();
            ClearSnackCrumbZones();
            ClearMudPuddles(resetBotSpeed: true);
            ClearPicnicPatch();
            ClearBotStaggers(); // Avoid applying stale state to reused bot handles.

            if (state?.AbilityTiers == null)
                return;

            foreach (var kv in state.AbilityTiers)
            {
                if (kv.Value <= 0)
                    continue;

                var runtimeState = CreateRuntimeState(kv.Key, kv.Value);
                if (runtimeState != null)
                    _runtimeStates[kv.Key] = runtimeState;
            }
        }

        public void Tick(float dt)
        {
            if (dt <= 0f)
                return;

            foreach (var runtimeState in _runtimeStates.Values)
            {
                if (runtimeState.Tier <= 0)
                    continue;

                if (runtimeState.CooldownRemaining > 0f)
                    runtimeState.CooldownRemaining = Math.Max(0f, runtimeState.CooldownRemaining - dt);

                TickBubbleGuard(runtimeState, dt);
                TickHerdRoar(runtimeState);
                TickSnackToss(runtimeState, dt);
                TickThunderLash(runtimeState, dt);
                TickMudPuddle(runtimeState, dt);
                TickPicnicPatch(runtimeState, dt);
            }

            // Runs after every per-ability tick above (including MudPuddle's unconditional
            // ResetVisibleBotSpeedMultipliers, called from TickMudPuddle) so a HerdRoar Battle Cry
            // stagger always has the last word for this frame, regardless of which order the two
            // abilities' runtime states happen to iterate in.
            TickBotStaggers(dt);
        }

        /// <summary>Returns the tier this ability held
        /// BEFORE the change (0 for a fresh grant that had no prior tier) -- the ONE seam all 3
        /// tier-mutation call sites share, so the orchestrator can diff old-&gt;new tier against
        /// <see cref="CapySwarm.Game.AbilityChoiceSystem.DidCrossStageBoundary"/> for
        /// <c>ability_evolved</c> telemetry without duplicating pre-tier capture at each call site.</summary>
        public int OnAbilityTierChanged(AbilityId id, int tier)
        {
            if (tier <= 0)
            {
                int priorTier = _runtimeStates.TryGetValue(id, out var removedState) ? removedState.Tier : 0;
                _runtimeStates.Remove(id);
                if (id == AbilityId.SnackToss)
                {
                    ClearSnackProjectiles();
                    ClearSnackCrumbZones();
                }
                if (id == AbilityId.MudPuddle)
                    ClearMudPuddles(resetBotSpeed: true);
                if (id == AbilityId.PicnicPatch)
                    ClearPicnicPatch();
                if (id == AbilityId.HerdRoar)
                    ClearBotStaggers(); // HerdRoar owns this state, like the other ability effects.
                return priorTier;
            }

            if (!_runtimeStates.TryGetValue(id, out var runtimeState))
            {
                runtimeState = CreateRuntimeState(id, tier);
                if (runtimeState != null)
                {
                    _runtimeStates[id] = runtimeState;
                    if (id == AbilityId.BubbleGuard)
                        _context.RefreshShieldVisual();
                }
                return 0; // fresh grant -- no prior tier, never reads as an evolution.
            }

            var tierDefinition = GetTierDefinition(id, tier);
            if (tierDefinition == null)
                return runtimeState.Tier; // invalid tier requested -- nothing changed.

            int oldTier = runtimeState.Tier;
            runtimeState.Tier = tierDefinition.Tier;

            if (runtimeState.CooldownRemaining <= 0f && tierDefinition.CooldownSeconds > 0f)
                runtimeState.CooldownRemaining = tierDefinition.CooldownSeconds;

            if (id == AbilityId.BubbleGuard)
            {
                runtimeState.ChargeCount = Math.Max(runtimeState.ChargeCount, tierDefinition.MaxCharges);
                runtimeState.RechargeRemaining = runtimeState.ChargeCount <= 0
                    ? Math.Max(0f, tierDefinition.RechargeSeconds)
                    : 0f;
                _context.RefreshShieldVisual();
            }

            return oldTier;
        }

        public bool TryConsumeBubbleGuardCharge()
        {
            if (!_runtimeStates.TryGetValue(AbilityId.BubbleGuard, out var runtimeState))
                return false;

            var tierDefinition = GetTierDefinition(AbilityId.BubbleGuard, runtimeState.Tier);
            if (tierDefinition == null || tierDefinition.MaxCharges <= 0)
                return false;

            if (runtimeState.ChargeCount <= 0)
                return false;

            runtimeState.ChargeCount--;
            _context.RefreshShieldVisual();
            _context.RecordAbilityChargeAbsorbed(AbilityId.BubbleGuard, runtimeState.ChargeCount);

            if (runtimeState.ChargeCount == 0)
            {
                runtimeState.RechargeRemaining = Math.Max(0f, tierDefinition.RechargeSeconds);
                if (tierDefinition.Tier >= 5)
                    EmitBubbleGuardBreakPop(tierDefinition);
            }

            return true;
        }

        public bool TryGetRuntimeState(AbilityId id, out AbilityRuntimeState runtimeState)
        {
            return _runtimeStates.TryGetValue(id, out runtimeState);
        }

        public void ResetCooldowns()
        {
            foreach (var runtimeState in _runtimeStates.Values)
            {
                runtimeState.CooldownRemaining = 0f;
                runtimeState.PendingExtraCastDelay = 0f;

                if (runtimeState.Id != AbilityId.BubbleGuard)
                {
                    runtimeState.RechargeRemaining = 0f;
                    continue;
                }

                var tierDefinition = GetTierDefinition(AbilityId.BubbleGuard, runtimeState.Tier);
                if (tierDefinition == null || tierDefinition.MaxCharges <= 0)
                    continue;

                if (runtimeState.ChargeCount <= 0 && runtimeState.RechargeRemaining > 0f)
                    runtimeState.ChargeCount = tierDefinition.MaxCharges;

                runtimeState.RechargeRemaining = 0f;
                _context.RefreshShieldVisual();
            }
        }

        public IReadOnlyList<AbilityDebugSnapshot> GetDebugSnapshot()
        {
            var snapshots = new List<AbilityDebugSnapshot>(_runtimeStates.Count);
            foreach (var kv in _runtimeStates)
            {
                var runtimeState = kv.Value;
                snapshots.Add(new AbilityDebugSnapshot(
                    runtimeState.Id,
                    runtimeState.Tier,
                    AbilityChoiceSystem.GetStageForTier(runtimeState.Tier),
                    runtimeState.CooldownRemaining,
                    runtimeState.ChargeCount,
                    runtimeState.RechargeRemaining,
                    runtimeState.ActiveEffectCount));
            }

            snapshots.Sort((a, b) => ((int)a.Id).CompareTo((int)b.Id));
            return snapshots;
        }

        private static AbilityRuntimeState CreateRuntimeState(AbilityId id, int tier)
        {
            var tierDefinition = GetTierDefinition(id, tier);
            if (tierDefinition == null)
                return null;

            return new AbilityRuntimeState(id)
            {
                Tier = tierDefinition.Tier,
                CooldownRemaining = Math.Max(0f, tierDefinition.CooldownSeconds),
                ChargeCount = id == AbilityId.BubbleGuard ? Math.Max(0, tierDefinition.MaxCharges) : 0,
                RechargeRemaining = 0f,
                ActiveEffectCount = 0,
                LastDirection = Vector2.down,
            };
        }

        private static AbilityTierDefinition GetTierDefinition(AbilityId id, int tier)
        {
            if (!AbilityCatalog.Definitions.TryGetValue(id, out var definition))
                return null;

            if (definition.Tiers == null || definition.Tiers.Count == 0)
                return null;

            int clampedTier = Math.Clamp(tier, 1, definition.Tiers.Count);
            return definition.Tiers[clampedTier - 1];
        }

        private void TickBubbleGuard(AbilityRuntimeState runtimeState, float dt)
        {
            if (runtimeState.Id != AbilityId.BubbleGuard)
                return;

            var tierDefinition = GetTierDefinition(AbilityId.BubbleGuard, runtimeState.Tier);
            if (tierDefinition == null || tierDefinition.MaxCharges <= 0)
                return;

            if (runtimeState.ChargeCount > 0)
            {
                runtimeState.RechargeRemaining = 0f;
                return;
            }

            if (runtimeState.RechargeRemaining <= 0f)
                return;

            runtimeState.RechargeRemaining = Math.Max(0f, runtimeState.RechargeRemaining - dt);
            if (runtimeState.RechargeRemaining > 0f)
                return;

            runtimeState.ChargeCount = tierDefinition.MaxCharges;
            _context.RefreshShieldVisual();
        }

        private void TickHerdRoar(AbilityRuntimeState runtimeState)
        {
            if (runtimeState.Id != AbilityId.HerdRoar)
                return;
            if (runtimeState.CooldownRemaining > 0f)
                return;

            var tierDefinition = GetTierDefinition(AbilityId.HerdRoar, runtimeState.Tier);
            if (tierDefinition == null)
                return;

            EmitHerdRoar(tierDefinition);
            runtimeState.CooldownRemaining = Math.Max(0f, tierDefinition.CooldownSeconds);
        }

        private void TickSnackToss(AbilityRuntimeState runtimeState, float dt)
        {
            if (runtimeState.Id != AbilityId.SnackToss)
                return;

            TickSnackProjectiles(runtimeState, dt);

            if (runtimeState.CooldownRemaining > 0f)
                return;

            var tierDefinition = GetTierDefinition(AbilityId.SnackToss, runtimeState.Tier);
            if (tierDefinition == null)
                return;

            EmitSnackToss(runtimeState, tierDefinition);
            runtimeState.CooldownRemaining = Math.Max(0f, tierDefinition.CooldownSeconds);
        }

        private void TickThunderLash(AbilityRuntimeState runtimeState, float dt)
        {
            if (runtimeState.Id != AbilityId.ThunderLash)
                return;

            Vector2 currentDirection = _context.GetPlayerDirection();
            if (currentDirection.sqrMagnitude > 0.0001f)
                runtimeState.LastDirection = currentDirection.normalized;

            var tierDefinition = GetTierDefinition(AbilityId.ThunderLash, runtimeState.Tier);
            if (tierDefinition == null)
                return;

            if (runtimeState.PendingExtraCastDelay > 0f)
            {
                runtimeState.PendingExtraCastDelay = Math.Max(0f, runtimeState.PendingExtraCastDelay - dt);
                if (runtimeState.PendingExtraCastDelay <= 0.0001f)
                {
                    runtimeState.PendingExtraCastDelay = 0f;
                    EmitThunderLash(tierDefinition, runtimeState.PendingExtraCastDirection);
                }
            }

            if (runtimeState.CooldownRemaining > 0f)
                return;

            Vector2 direction = runtimeState.LastDirection.sqrMagnitude > 0.0001f
                ? runtimeState.LastDirection.normalized
                : Vector2.down;

            EmitThunderLash(tierDefinition, direction);
            if (tierDefinition.Tier >= 5 && tierDefinition.ExtraCastDelaySeconds > 0f)
            {
                // The second lash forks from the first rather than repeating it.
                runtimeState.PendingExtraCastDirection = RotateVector2(direction, ThunderLashTwinTempestForkDegrees * Mathf.Deg2Rad);
                runtimeState.PendingExtraCastDelay = tierDefinition.ExtraCastDelaySeconds;
            }

            runtimeState.CooldownRemaining = Math.Max(0f, tierDefinition.CooldownSeconds);
        }

        private void TickMudPuddle(AbilityRuntimeState runtimeState, float dt)
        {
            if (runtimeState.Id != AbilityId.MudPuddle)
                return;

            ResetVisibleBotSpeedMultipliers();
            var tierDefinition = GetTierDefinition(AbilityId.MudPuddle, runtimeState.Tier);
            if (tierDefinition == null)
                return;

            // Higher stages use the tint and defeat-burst variants below.
            int stage = AbilityChoiceSystem.GetStageForTier(runtimeState.Tier);

            TickActiveMudPuddles(runtimeState, tierDefinition, stage, dt);

            if (runtimeState.CooldownRemaining > 0f)
                return;

            int activeCap = Math.Max(0, tierDefinition.MaxActiveEffects);
            if (activeCap > 0 && runtimeState.ActiveEffectCount >= activeCap)
            {
                runtimeState.CooldownRemaining = Math.Max(0f, tierDefinition.CooldownSeconds);
                return;
            }

            AddMudPuddle(runtimeState, tierDefinition, stage);
            runtimeState.CooldownRemaining = Math.Max(0f, tierDefinition.CooldownSeconds);
        }

        private void TickPicnicPatch(AbilityRuntimeState runtimeState, float dt)
        {
            if (runtimeState.Id != AbilityId.PicnicPatch)
                return;

            var tierDefinition = GetTierDefinition(AbilityId.PicnicPatch, runtimeState.Tier);
            if (tierDefinition == null)
                return;

            if (_picnicPatch == null)
            {
                AddOrRelocatePicnicPatch(runtimeState, tierDefinition);
            }
            else
            {
                _picnicPatch.RelocateRemaining -= dt;
            }

            if (_picnicPatch != null && _picnicPatch.RelocateRemaining <= 0f)
                AddOrRelocatePicnicPatch(runtimeState, tierDefinition);

            TickPicnicPlayerFeed(tierDefinition, dt);
            TickPicnicEnemyDamage(tierDefinition, dt);
            TickPicnicPickupSpawn(tierDefinition, dt);
        }

        private void AddMudPuddle(AbilityRuntimeState runtimeState, AbilityTierDefinition tierDefinition, int stage)
        {
            Vector2 position = GetRouteAnchoredPosition(distanceBehindPlayer: 78f, sideOffset: 18f, fallbackDirection: Vector2.down);
            float radius = Math.Max(8f, tierDefinition.Radius);
            var puddle = new MudPuddleEffect
            {
                Position = _context.ClampArenaPosition(position, radius),
                Radius = radius,
                LifetimeRemaining = Math.Max(0.05f, tierDefinition.DurationSeconds),
                TickRemaining = Math.Max(0.05f, tierDefinition.TickSeconds),
                Damage = Math.Max(0, (int)tierDefinition.Damage),
                SlowMultiplier = tierDefinition.Tier >= 4 && tierDefinition.SlowMultiplier > 0f
                    ? tierDefinition.SlowMultiplier
                    : 1f,
            };

            // Higher stages use a darker visual tint; visual creation remains headless-safe.
            var fillColor = stage >= 1
                ? new Color(0.16f, 0.11f, 0.04f, 0.42f)
                : new Color(0.26f, 0.18f, 0.08f, 0.32f);
            var outlineColor = stage >= 1
                ? new Color(0.5f, 0.32f, 0.1f, 0.7f)
                : new Color(0.64f, 0.44f, 0.18f, 0.62f);

            puddle.Visual = CreateCircleZoneVisual("MudPuddle", puddle.Position, puddle.Radius, fillColor, outlineColor, 2f);

            _mudPuddles.Add(puddle);
            runtimeState.ActiveEffectCount++;
            _context.RecordAbilityCast(AbilityId.MudPuddle, tierDefinition.Tier, 1);
        }

        private void TickActiveMudPuddles(AbilityRuntimeState runtimeState, AbilityTierDefinition tierDefinition, int stage, float dt)
        {
            for (int i = _mudPuddles.Count - 1; i >= 0; i--)
            {
                var puddle = _mudPuddles[i];
                puddle.LifetimeRemaining -= dt;
                if (puddle.LifetimeRemaining <= 0f)
                {
                    FreeEffectVisual(puddle.Visual);
                    _mudPuddles.RemoveAt(i);
                    runtimeState.ActiveEffectCount = Math.Max(0, runtimeState.ActiveEffectCount - 1);
                    continue;
                }

                puddle.TickRemaining -= dt;
                if (puddle.TickRemaining <= 0f)
                {
                    // Higher stages use a sink-burst variant for defeats inside the puddle.
                    DamageBotsInsideCircle(puddle.Position, puddle.Radius, puddle.Damage, AbilityId.MudPuddle, spawnDefeatSinkVisual: stage >= 2);
                    puddle.TickRemaining = Math.Max(0.05f, tierDefinition.TickSeconds);
                }

                if (puddle.SlowMultiplier < 0.999f)
                    SlowBotsInsideCircle(puddle.Position, puddle.Radius, puddle.SlowMultiplier);
            }
        }

        private void AddOrRelocatePicnicPatch(AbilityRuntimeState runtimeState, AbilityTierDefinition tierDefinition)
        {
            Vector2 position = GetRouteAnchoredPosition(distanceBehindPlayer: -118f, sideOffset: 42f, fallbackDirection: Vector2.right);
            float radius = Math.Max(8f, tierDefinition.Radius);

            if (_picnicPatch == null)
            {
                _picnicPatch = new PicnicPatchEffect();
                runtimeState.ActiveEffectCount = 1;
            }
            else
            {
                FreeEffectVisual(_picnicPatch.Visual);
            }

            _picnicPatch.Position = _context.ClampArenaPosition(position, radius);
            _picnicPatch.Radius = radius;
            _picnicPatch.RelocateRemaining = Math.Max(0.05f, tierDefinition.PatchRelocateSeconds);
            _picnicPatch.PlayerFeedRemaining = 0f;
            _picnicPatch.EnemyTickRemaining = Math.Max(0.05f, tierDefinition.TickSeconds);
            _picnicPatch.PickupSpawnRemaining = Math.Max(0.5f, PicnicGardenPatchPickupCadenceSeconds);
            _picnicPatch.Visual = CreateCircleZoneVisual(
                "PicnicPatch",
                _picnicPatch.Position,
                _picnicPatch.Radius,
                new Color(0.36f, 0.72f, 0.34f, 0.22f),
                new Color(0.92f, 0.95f, 0.58f, 0.68f),
                2.5f);
            _context.RecordAbilityCast(AbilityId.PicnicPatch, tierDefinition.Tier, 1);
        }

        private void TickPicnicPlayerFeed(AbilityTierDefinition tierDefinition, float dt)
        {
            if (_picnicPatch == null)
                return;

            if ((_context.GetPlayerLeaderPosition() - _picnicPatch.Position).sqrMagnitude > _picnicPatch.Radius * _picnicPatch.Radius)
            {
                _picnicPatch.PlayerFeedRemaining = Math.Max(0f, _picnicPatch.PlayerFeedRemaining - dt);
                return;
            }

            // Higher stages grant a gentle speed aura for as long as the player stays
            // inside -- re-granted every tick they're here (refresh-not-stack via GrantTimedPlayerSpeedBuff).
            if (AbilityChoiceSystem.GetStageForTier(tierDefinition.Tier) >= 2)
                _context.GrantTimedPlayerSpeedBuff(AbilityId.PicnicPatch, PicnicGrandPicnicSpeedMultiplier, PicnicGrandPicnicAuraRefreshSeconds);

            _picnicPatch.PlayerFeedRemaining -= dt;
            if (_picnicPatch.PlayerFeedRemaining > 0f)
                return;

            _context.ApplyPlayerFoodTick(_picnicPatch.Position, "picnic_patch_feed");
            _picnicPatch.FeedCount++;

            if (tierDefinition.Tier >= 4 && tierDefinition.EveryOtherFeedBonus > 0 && _picnicPatch.FeedCount % 2 == 0)
                _context.ApplyPlayerFoodTick(_picnicPatch.Position, "picnic_patch_feed");

            _picnicPatch.PlayerFeedRemaining = Math.Max(0.05f, tierDefinition.PlayerFeedCooldownSeconds);
        }

        private void TickPicnicEnemyDamage(AbilityTierDefinition tierDefinition, float dt)
        {
            if (_picnicPatch == null)
                return;

            _picnicPatch.EnemyTickRemaining -= dt;
            if (_picnicPatch.EnemyTickRemaining > 0f)
                return;

            DamageBotsInsideCircle(
                _picnicPatch.Position,
                _picnicPatch.Radius,
                Math.Max(0, (int)tierDefinition.Damage),
                AbilityId.PicnicPatch);
            _picnicPatch.EnemyTickRemaining = Math.Max(0.05f, tierDefinition.TickSeconds);
        }

        /// <summary>Higher PicnicPatch stages occasionally sprout a real food
        /// pickup somewhere inside the patch's own radius, on a fixed placeholder cadence (no RNG on
        /// the timing itself -- only the sprout POSITION uses <see cref="AbilityEffectContext.Rng"/>,
        /// same seeded/deterministic source every other ability draw would use). Ticks regardless of
        /// where the player currently is, mirroring <see cref="TickPicnicEnemyDamage"/>'s own
        /// player-position-agnostic cadence.</summary>
        private void TickPicnicPickupSpawn(AbilityTierDefinition tierDefinition, float dt)
        {
            if (_picnicPatch == null)
                return;
            if (AbilityChoiceSystem.GetStageForTier(tierDefinition.Tier) < 1)
                return; // stage 0 (tiers 1-2) must stay byte-identical.

            _picnicPatch.PickupSpawnRemaining -= dt;
            if (_picnicPatch.PickupSpawnRemaining > 0f)
                return;

            _picnicPatch.PickupSpawnRemaining = Math.Max(0.5f, PicnicGardenPatchPickupCadenceSeconds);
            for (int attempt = 0; attempt < PicnicGardenPatchMaxSpawnAttempts; attempt++)
            {
                AbilityPickupSpawnAttemptResult result =
                    _context.TrySpawnPickup(GetRandomPositionInsidePicnicPatch(), PickupType.Food);
                if (result != AbilityPickupSpawnAttemptResult.InvalidPlacement)
                    return;
            }
        }

        private Vector2 GetRandomPositionInsidePicnicPatch()
        {
            double angle = _context.Rng.NextDouble() * Math.PI * 2.0;
            // Math.Sqrt on the radius fraction keeps the distribution uniform over the sprout AREA
            // (not biased toward the center) -- the *Factor below just keeps every sprout comfortably
            // inside the patch's own footprint rather than right at its edge.
            double distance = Math.Sqrt(_context.Rng.NextDouble()) * (_picnicPatch.Radius * PicnicGardenPatchPickupRadiusFactor);
            var offset = new Vector2((float)(Math.Cos(angle) * distance), (float)(Math.Sin(angle) * distance));
            return _picnicPatch.Position + offset;
        }

        private Vector2 GetRouteAnchoredPosition(float distanceBehindPlayer, float sideOffset, Vector2 fallbackDirection)
        {
            Vector2 playerPosition = _context.GetPlayerLeaderPosition();
            Vector2 direction = _context.GetPlayerDirection();
            if (direction.sqrMagnitude <= 0.0001f)
                direction = fallbackDirection;

            direction = direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : Vector2.down;

            Vector2 perpendicular = new Vector2(-direction.y, direction.x);
            return playerPosition - (direction * distanceBehindPlayer) + (perpendicular * sideOffset);
        }

        private void DamageBotsInsideCircle(Vector2 center, float radius, int damage, AbilityId source, bool spawnDefeatSinkVisual = false)
        {
            if (damage <= 0)
                return;

            var bots = _context.GetBotSnapshots();
            if (bots == null || bots.Count == 0)
                return;

            _reusableHitBots.Clear();
            float radiusSquared = radius * radius;
            foreach (var bot in bots)
            {
                if (bot.HerdSize <= 0)
                    continue;

                _reusableSegmentPositions.Clear();
                _context.CopyBotSegmentPositions(bot.Handle, _reusableSegmentPositions);
                if (!AnySegmentInsideRadius(_reusableSegmentPositions, center, radiusSquared))
                    continue;
                if (!_reusableHitBots.Add(bot.Handle.Index))
                    continue;

                bool defeated = _context.DamageBotHerd(bot.Handle, damage, source, bot.LeaderPosition);
                _context.RecordAbilityHit(source, damage, defeated);

                // Use a defeat-burst variant at the sink point without affecting other callers.
                if (defeated && spawnDefeatSinkVisual)
                    AddMudPuddleSinkBurst(bot.LeaderPosition);
            }
        }

        private void AddMudPuddleSinkBurst(Vector2 position)
        {
            AddCircleEffect(
                "MudPuddleSinkBurst",
                position,
                MudPuddleSinkBurstRadius,
                new Color(0.2f, 0.14f, 0.05f, 0.3f),
                new Color(0.55f, 0.36f, 0.12f, 0.62f),
                2f,
                MudPuddleSinkBurstLifetimeSeconds);
        }

        private void SlowBotsInsideCircle(Vector2 center, float radius, float slowMultiplier)
        {
            var bots = _context.GetBotSnapshots();
            if (bots == null || bots.Count == 0)
                return;

            float radiusSquared = radius * radius;
            foreach (var bot in bots)
            {
                if (bot.HerdSize <= 0)
                    continue;

                _reusableSegmentPositions.Clear();
                _context.CopyBotSegmentPositions(bot.Handle, _reusableSegmentPositions);
                if (AnySegmentInsideRadius(_reusableSegmentPositions, center, radiusSquared))
                    _context.SetBotSpeedMultiplier(bot.Handle, slowMultiplier);
            }
        }

        private void ResetVisibleBotSpeedMultipliers()
        {
            var bots = _context.GetBotSnapshots();
            if (bots == null || bots.Count == 0)
                return;

            foreach (var bot in bots)
                _context.SetBotSpeedMultiplier(bot.Handle, 1f);
        }

        private void EmitBubbleGuardBreakPop(AbilityTierDefinition tierDefinition)
        {
            Vector2 center = _context.GetPlayerLeaderPosition();
            AddCircleEffect("BubbleGuardBreakPop", center, 82f, new Color(0.55f, 0.95f, 1f, 0.12f), new Color(0.75f, 1f, 1f, 0.55f), 3f, 0.18f);
            _context.RecordAbilityCast(AbilityId.BubbleGuard, tierDefinition.Tier, 1);
            KnockVisibleBotsInRadius(center, 82f, 72f, damage: 0, AbilityId.BubbleGuard);
            _context.GrantTimedShield(FortressPopInvulnSeconds); // Brief invulnerability after the break pop.
        }

        private void EmitHerdRoar(AbilityTierDefinition tierDefinition)
        {
            Vector2 center = _context.GetPlayerLeaderPosition();
            AddCircleEffect("HerdRoarRing", center, tierDefinition.Radius, new Color(0.9f, 0.95f, 1f, 0.05f), new Color(0.9f, 0.95f, 1f, 0.4f), 2f, 0.28f);
            _context.RecordAbilityCast(AbilityId.HerdRoar, tierDefinition.Tier, 1);
            KnockVisibleBotsInRadius(
                center,
                tierDefinition.Radius,
                tierDefinition.KnockbackDistance,
                damage: tierDefinition.Tier >= 4 ? Math.Max(0, (int)tierDefinition.Damage) : 0,
                AbilityId.HerdRoar);

            // Higher stages add the effects below.
            int stage = AbilityChoiceSystem.GetStageForTier(tierDefinition.Tier);
            if (stage >= 1)
                AddBattleCryStaggers(center, tierDefinition.Radius); // Battle Cry: fear-stagger every bot the roar reaches
            if (stage >= 2)
                _context.GrantTimedPlayerSpeedBuff(AbilityId.HerdRoar, HerdRoarStampedeSpeedMultiplier, HerdRoarStampedeSpeedDurationSeconds); // Stampede Roar: brief speed surge
        }

        /// <summary>At higher HerdRoar stages, every bot the roar's radius reaches gets a
        /// brief fear-stagger registered in <see cref="_botStaggers"/> -- a SEPARATE scan from
        /// <see cref="KnockVisibleBotsInRadius"/> (rather than adding a stage parameter there) so the
        /// existing, already-tested knockback/damage path (also used by BubbleGuard's Fortress Pop)
        /// stays untouched.</summary>
        private void AddBattleCryStaggers(Vector2 center, float radius)
        {
            var bots = _context.GetBotSnapshots();
            if (bots == null || bots.Count == 0)
                return;

            float radiusSquared = radius * radius;
            foreach (var bot in bots)
            {
                if (bot.HerdSize <= 0)
                    continue;

                _reusableSegmentPositions.Clear();
                _context.CopyBotSegmentPositions(bot.Handle, _reusableSegmentPositions);
                if (!AnySegmentInsideRadius(_reusableSegmentPositions, center, radiusSquared))
                    continue;

                AddOrRefreshBotStagger(bot.Handle, HerdRoarBattleCryStaggerMultiplier, HerdRoarBattleCryStaggerDurationSeconds);
            }
        }

        private void AddOrRefreshBotStagger(AbilityBotHandle handle, float multiplier, float durationSeconds)
        {
            for (int i = 0; i < _botStaggers.Count; i++)
            {
                if (_botStaggers[i].BotHandleIndex != handle.Index)
                    continue;

                // Refresh-not-stack: a bot staggered again before the first wears off extends/overwrites
                // it -- overlapping Battle Cry casts never compound the slow multiplicatively.
                _botStaggers[i].RemainingSeconds = durationSeconds;
                _botStaggers[i].Multiplier = multiplier;
                return;
            }

            _botStaggers.Add(new BotStagger { BotHandleIndex = handle.Index, RemainingSeconds = durationSeconds, Multiplier = multiplier });
        }

        /// <summary>Decrements every active Battle Cry stagger and re-applies it via
        /// <see cref="AbilityEffectContext.GrantTimedBotStagger"/> for as long as it remains active,
        /// clearing back to a plain 1x multiplier via the existing <see cref="AbilityEffectContext.SetBotSpeedMultiplier"/>
        /// the instant it expires. Called from <see cref="Tick"/> AFTER the per-ability foreach loop
        /// (see that call site's comment) -- the ordering, not any coupling to MudPuddle's own code, is
        /// what makes this compose correctly with <c>TickMudPuddle</c>'s unconditional
        /// <c>ResetVisibleBotSpeedMultipliers()</c> when both abilities are equipped: whichever order
        /// the two runtime states iterate in, this pass always runs last for the frame.</summary>
        private void TickBotStaggers(float dt)
        {
            for (int i = _botStaggers.Count - 1; i >= 0; i--)
            {
                var stagger = _botStaggers[i];
                stagger.RemainingSeconds -= dt;
                var handle = new AbilityBotHandle(stagger.BotHandleIndex);

                if (stagger.RemainingSeconds <= 0f)
                {
                    _botStaggers.RemoveAt(i);
                    _context.SetBotSpeedMultiplier(handle, 1f); // explicit clear -- nothing else resets a bot outside any active MudPuddle
                    continue;
                }

                _context.GrantTimedBotStagger(handle, stagger.Multiplier, stagger.RemainingSeconds);
            }
        }

        /// <summary>Mirrors <see cref="ClearMudPuddles"/>/<see cref="ClearSnackProjectiles"/>/<see cref="ClearPicnicPatch"/>'s
        /// own explicit-reset-then-clear shape: every currently-staggered bot is set back to a plain 1x
        /// multiplier (by its own stored handle, not a blanket <see cref="AbilityEffectContext.SetAllBotSpeedMultipliers"/>
        /// sweep -- staggering is HerdRoar's own effect and shouldn't touch a bot MudPuddle is
        /// independently slowing) before the list itself is cleared.</summary>
        private void ClearBotStaggers()
        {
            for (int i = 0; i < _botStaggers.Count; i++)
                _context.SetBotSpeedMultiplier(new AbilityBotHandle(_botStaggers[i].BotHandleIndex), 1f);

            _botStaggers.Clear();
        }

        private void EmitSnackToss(AbilityRuntimeState runtimeState, AbilityTierDefinition tierDefinition)
        {
            var target = FindNearestVisibleBot(_context.GetPlayerLeaderPosition());
            if (target == null)
                return;

            Vector2 origin = _context.GetPlayerLeaderPosition();
            Vector2 toTarget = target.Value.LeaderPosition - origin;
            if (toTarget.sqrMagnitude <= 0.0001f)
                toTarget = Vector2.down;

            Vector2 direction = toTarget.normalized;
            int projectileCount = Math.Max(0, tierDefinition.ProjectileCount);
            int activeCap = tierDefinition.MaxActiveEffects;
            int availableSlots = activeCap > 0
                ? Math.Max(0, activeCap - runtimeState.ActiveEffectCount)
                : projectileCount;
            int spawnCount = Math.Min(projectileCount, availableSlots);
            if (spawnCount <= 0)
                return;

            for (int i = 0; i < spawnCount; i++)
            {
                float spread = spawnCount == 1
                    ? 0f
                    : ((i - ((spawnCount - 1) * 0.5f)) * 9f) * Mathf.Deg2Rad;
                Vector2 shotDirection = RotateVector2(direction, spread).normalized;
                AddSnackProjectile(runtimeState, tierDefinition, origin, shotDirection);
            }
            _context.RecordAbilityCast(AbilityId.SnackToss, tierDefinition.Tier, spawnCount);
        }

        private AbilityBotSnapshot? FindNearestVisibleBot(Vector2 origin)
        {
            var bots = _context.GetBotSnapshots();
            if (bots == null || bots.Count == 0)
                return null;

            AbilityBotSnapshot? nearest = null;
            float nearestDistanceSquared = float.MaxValue;
            foreach (var bot in bots)
            {
                if (bot.HerdSize <= 0)
                    continue;

                float distanceSquared = (bot.LeaderPosition - origin).sqrMagnitude;
                if (distanceSquared >= nearestDistanceSquared)
                    continue;

                nearest = bot;
                nearestDistanceSquared = distanceSquared;
            }

            return nearest;
        }

        private void AddSnackProjectile(AbilityRuntimeState runtimeState, AbilityTierDefinition tierDefinition, Vector2 origin, Vector2 direction)
        {
            float speed = Math.Max(1f, tierDefinition.ProjectileSpeed);
            float lifetimeSeconds = 1.35f;
            var projectile = new SnackProjectile
            {
                Position = origin,
                Direction = direction,
                Speed = speed,
                Damage = Math.Max(0, (int)tierDefinition.Damage),
                LifetimeRemaining = lifetimeSeconds,
                Radius = 18f,
            };

            projectile.Visual = CreateSnackProjectileVisual(origin, lifetimeSeconds);
            _snackProjectiles.Add(projectile);
            runtimeState.ActiveEffectCount++;
        }

        private GameObject CreateSnackProjectileVisual(Vector2 origin, float lifetimeSeconds)
        {
            if (!_context.CreateVisualEffectNodes)
            {
                _context.AddEffectNode(null);
                return null;
            }

            var template = GetOrBuildSnackProjectileTemplate();
            var instance = _context.AcquireEffectVisual(template, origin, lifetimeSeconds + SnackProjectileSafetyMarginSeconds);
            if (instance == null)
                return null;

            var sr = instance.GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                // Reuse the SAME food icon Sprite the Food pickup prefab already carries (Decision
                // Log: no new bespoke VFX authoring) — fall back to the procedural soft-circle dot if
                // unwired (e.g. a degraded test context with no PickupPool).
                var foodSprite = _context.GetFoodIconSprite();
                if (foodSprite != null)
                {
                    sr.sprite = foodSprite;
                    sr.color = new Color(1f, 0.95f, 0.62f, 1f);
                }
                else
                {
                    sr.sprite = AbilityVisualFactory.SoftCircleSprite;
                    sr.color = new Color(1f, 0.85f, 0.35f, 1f);
                }
                AbilityVisualFactory.ScaleSpriteToRadius(sr, SnackProjectileVisualRadiusUnits);
            }

            instance.name = "SnackTossProjectile";
            _context.AddEffectNode(instance);
            return instance;
        }

        private static GameObject GetOrBuildSnackProjectileTemplate()
        {
            if (_snackProjectileTemplate != null)
                return _snackProjectileTemplate;

            var root = new GameObject("SnackTossProjectileTemplate");
            root.SetActive(false);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sortingOrder = EffectFillSortingOrder;

            root.AddComponent<AbilityEffectLifetime>();

            _snackProjectileTemplate = root;
            return _snackProjectileTemplate;
        }

        private void TickSnackProjectiles(AbilityRuntimeState runtimeState, float dt)
        {
            for (int i = _snackProjectiles.Count - 1; i >= 0; i--)
            {
                var projectile = _snackProjectiles[i];
                projectile.LifetimeRemaining -= dt;
                projectile.Position += projectile.Direction * projectile.Speed * dt;
                if (projectile.Visual != null)
                    _context.RepositionEffectVisual(projectile.Visual, projectile.Position);

                if (TryDamageBotWithSnackProjectile(projectile) || projectile.LifetimeRemaining <= 0f)
                {
                    // Higher stages leave a brief crumb zone at the expiry point.
                    if (AbilityChoiceSystem.GetStageForTier(runtimeState.Tier) >= 2)
                        AddSnackCrumbZone(projectile.Position);

                    FreeProjectileVisual(projectile);
                    _snackProjectiles.RemoveAt(i);
                    runtimeState.ActiveEffectCount = Math.Max(0, runtimeState.ActiveEffectCount - 1);
                }
            }

            TickSnackCrumbZones(dt);
        }

        private void AddSnackCrumbZone(Vector2 position)
        {
            var crumb = new SnackCrumbZone
            {
                Position = position,
                Radius = SnackCrumbZoneRadius,
                LifetimeRemaining = SnackCrumbZoneLifetimeSeconds,
                TickRemaining = SnackCrumbZoneTickSeconds,
                Damage = SnackCrumbZoneDamage,
            };

            crumb.Visual = CreateCircleZoneVisual(
                "SnackCrumbZone",
                crumb.Position,
                crumb.Radius,
                new Color(0.98f, 0.86f, 0.42f, 0.22f),
                new Color(1f, 0.94f, 0.6f, 0.55f),
                1.5f);

            _snackCrumbZones.Add(crumb);
        }

        private void TickSnackCrumbZones(float dt)
        {
            for (int i = _snackCrumbZones.Count - 1; i >= 0; i--)
            {
                var crumb = _snackCrumbZones[i];
                crumb.LifetimeRemaining -= dt;
                if (crumb.LifetimeRemaining <= 0f)
                {
                    FreeEffectVisual(crumb.Visual);
                    _snackCrumbZones.RemoveAt(i);
                    continue;
                }

                crumb.TickRemaining -= dt;
                if (crumb.TickRemaining <= 0f)
                {
                    DamageBotsInsideCircle(crumb.Position, crumb.Radius, crumb.Damage, AbilityId.SnackToss);
                    crumb.TickRemaining = Math.Max(0.05f, SnackCrumbZoneTickSeconds);
                }
            }
        }

        private void ClearSnackCrumbZones()
        {
            for (int i = 0; i < _snackCrumbZones.Count; i++)
                FreeEffectVisual(_snackCrumbZones[i].Visual);

            _snackCrumbZones.Clear();
        }

        private bool TryDamageBotWithSnackProjectile(SnackProjectile projectile)
        {
            if (projectile.Damage <= 0)
                return false;

            var bots = _context.GetBotSnapshots();
            if (bots == null || bots.Count == 0)
                return false;

            float radiusSquared = projectile.Radius * projectile.Radius;
            foreach (var bot in bots)
            {
                if (bot.HerdSize <= 0)
                    continue;

                _reusableSegmentPositions.Clear();
                _context.CopyBotSegmentPositions(bot.Handle, _reusableSegmentPositions);
                if (!AnySegmentInsideRadius(_reusableSegmentPositions, projectile.Position, radiusSquared))
                    continue;

                bool defeated = _context.DamageBotHerd(bot.Handle, projectile.Damage, AbilityId.SnackToss, projectile.Position);
                _context.RecordAbilityHit(AbilityId.SnackToss, projectile.Damage, defeated);
                return true;
            }

            return false;
        }

        private void ClearSnackProjectiles()
        {
            for (int i = 0; i < _snackProjectiles.Count; i++)
                FreeProjectileVisual(_snackProjectiles[i]);

            _snackProjectiles.Clear();
        }

        private void ClearMudPuddles(bool resetBotSpeed)
        {
            for (int i = 0; i < _mudPuddles.Count; i++)
                FreeEffectVisual(_mudPuddles[i].Visual);

            _mudPuddles.Clear();
            if (resetBotSpeed)
                _context.SetAllBotSpeedMultipliers(1f);
        }

        private void ClearPicnicPatch()
        {
            if (_picnicPatch?.Visual != null)
                FreeEffectVisual(_picnicPatch.Visual);

            _picnicPatch = null;
        }

        private static void FreeProjectileVisual(SnackProjectile projectile)
        {
            ReleaseVisual(projectile?.Visual);
        }

        private static void FreeEffectVisual(GameObject visual)
        {
            ReleaseVisual(visual);
        }

        // AbilitySystem's pure per-tick lists (SnackProjectile/MudPuddleEffect/
        // PicnicPatchEffect) decide the EXACT tick a visual must disappear (hit detection, tracked
        // LifetimeRemaining expiry, patch relocation, round reset) — so release happens immediately via
        // the visual's own AbilityEffectLifetime component (ReleaseNow), rather than waiting on that
        // component's independent real-time countdown, which exists for one-shots the system no longer
        // tracks. When visual creation is disabled, `visual` is null and this is a no-op. Falls back
        // to a plain Destroy for a visual without a lifetime component, so nothing pooled leaks.
        private static void ReleaseVisual(GameObject visual)
        {
            if (visual == null)
                return;

            var lifetime = visual.GetComponent<AbilityEffectLifetime>();
            if (lifetime != null)
                lifetime.ReleaseNow();
            else
                UnityEngine.Object.Destroy(visual);
        }

        private void EmitThunderLash(AbilityTierDefinition tierDefinition, Vector2 direction)
        {
            Vector2 origin = _context.GetPlayerLeaderPosition();
            Vector2 normalized = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.down;
            // The stage selects AddThunderLashEffect's charge-up crackle tint.
            int stage = AbilityChoiceSystem.GetStageForTier(tierDefinition.Tier);
            AddThunderLashEffect(origin, normalized, tierDefinition.Range, tierDefinition.Radius, stage);
            _context.RecordAbilityCast(AbilityId.ThunderLash, tierDefinition.Tier, 1);
            DamageBotsInLash(origin, normalized, tierDefinition.Range, tierDefinition.Radius, Math.Max(0, (int)tierDefinition.Damage));
        }

        private void DamageBotsInLash(Vector2 origin, Vector2 direction, float range, float radius, int damage)
        {
            if (damage <= 0)
                return;

            var bots = _context.GetBotSnapshots();
            if (bots == null || bots.Count == 0)
                return;

            _reusableHitBots.Clear();
            foreach (var bot in bots)
            {
                if (bot.HerdSize <= 0)
                    continue;

                _reusableSegmentPositions.Clear();
                _context.CopyBotSegmentPositions(bot.Handle, _reusableSegmentPositions);
                if (!AnySegmentInsideLash(_reusableSegmentPositions, origin, direction, range, radius))
                    continue;
                if (!_reusableHitBots.Add(bot.Handle.Index))
                    continue;

                bool defeated = _context.DamageBotHerd(bot.Handle, damage, AbilityId.ThunderLash, bot.LeaderPosition);
                _context.RecordAbilityHit(AbilityId.ThunderLash, damage, defeated);
            }
        }

        private void AddThunderLashEffect(Vector2 origin, Vector2 direction, float range, float radius, int stage)
        {
            if (!_context.CreateVisualEffectNodes)
            {
                _context.AddEffectNode(null);
                return;
            }

            var template = GetOrBuildThunderLashTemplate(_context.AbilityLineMaterial);
            var instance = _context.AcquireEffectVisual(template, origin, ThunderLashLifetimeSeconds);
            if (instance == null)
                return;

            var line = instance.GetComponentInChildren<LineRenderer>();
            if (line != null)
            {
                line.sharedMaterial = _context.AbilityLineMaterial;

                // Gameplay-pixel direction (+Y down) -> Unity view direction (+Y up): negate Y, the
                // same convention HerdView.ViewDirToGameplay/its inverse already establishes. Position
                // (origin) already went through the full px->units affine map via AcquireEffectVisual;
                // a raw DIRECTION only needs the axis flip, no bounds-relative translation.
                Vector3 endLocal = new Vector3(direction.x, -direction.y, 0f) * ViewScale.PxToUnits(range);
                float widthUnits = ViewScale.PxToUnits(Math.Max(4f, radius * 0.34f));
                if (stage >= 1)
                    widthUnits *= ThunderLashEvolvedWidthMultiplier; // Higher stages use a thicker crackle.

                line.SetPosition(0, Vector3.zero);
                line.SetPosition(1, endLocal);
                line.startWidth = widthUnits;
                line.endWidth = widthUnits;

                var color = stage >= 1
                    ? new Color(0.98f, 1f, 0.55f, 0.92f) // Higher-stage charge-up crackle tint.
                    : new Color(0.92f, 0.97f, 1f, 0.88f);
                line.startColor = color;
                line.endColor = color;
            }

            instance.name = "ThunderLash";
            _context.AddEffectNode(instance);
        }

        private static GameObject GetOrBuildThunderLashTemplate(Material lineMaterial)
        {
            if (_thunderLashTemplate != null)
            {
                var cachedLine = _thunderLashTemplate.GetComponentInChildren<LineRenderer>(true);
                if (cachedLine != null)
                    cachedLine.sharedMaterial = lineMaterial;
                return _thunderLashTemplate;
            }

            var root = new GameObject("ThunderLashTemplate");
            root.SetActive(false);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var line = visual.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.numCapVertices = 4;
            line.sortingOrder = EffectFillSortingOrder;
            line.sharedMaterial = lineMaterial;

            root.AddComponent<AbilityEffectLifetime>();

            _thunderLashTemplate = root;
            return _thunderLashTemplate;
        }

        private void KnockVisibleBotsInRadius(Vector2 center, float radius, float knockbackDistance, int damage, AbilityId source)
        {
            var bots = _context.GetBotSnapshots();
            if (bots == null || bots.Count == 0)
                return;

            _reusableHitBots.Clear();
            float radiusSquared = radius * radius;

            foreach (var bot in bots)
            {
                if (bot.HerdSize <= 0)
                    continue;

                _reusableSegmentPositions.Clear();
                _context.CopyBotSegmentPositions(bot.Handle, _reusableSegmentPositions);
                if (!AnySegmentInsideRadius(_reusableSegmentPositions, center, radiusSquared))
                    continue;
                if (!_reusableHitBots.Add(bot.Handle.Index))
                    continue;

                Vector2 fromCenter = bot.LeaderPosition - center;
                Vector2 direction = fromCenter.sqrMagnitude > 0.001f
                    ? fromCenter.normalized
                    : Vector2.right;
                Vector2 targetPosition = bot.LeaderPosition + direction * knockbackDistance;

                _context.NudgeBotHerd(bot.Handle, targetPosition);

                if (damage > 0)
                {
                    bool defeated = _context.DamageBotHerd(bot.Handle, damage, source, bot.LeaderPosition);
                    _context.RecordAbilityHit(source, damage, defeated);
                }
            }
        }

        private static bool AnySegmentInsideRadius(List<Vector2> segmentPositions, Vector2 center, float radiusSquared)
        {
            for (int i = 0; i < segmentPositions.Count; i++)
            {
                if ((segmentPositions[i] - center).sqrMagnitude <= radiusSquared)
                    return true;
            }

            return false;
        }

        private static bool AnySegmentInsideLash(List<Vector2> segmentPositions, Vector2 origin, Vector2 direction, float range, float radius)
        {
            float radiusSquared = radius * radius;
            for (int i = 0; i < segmentPositions.Count; i++)
            {
                Vector2 offset = segmentPositions[i] - origin;
                float forward = Vector2.Dot(offset, direction);
                if (forward < 0f || forward > range)
                    continue;

                Vector2 closestPoint = origin + (direction * forward);
                if ((segmentPositions[i] - closestPoint).sqrMagnitude <= radiusSquared)
                    return true;
            }

            return false;
        }

        // Standard two-dimensional rotation: (x*cos - y*sin, x*sin + y*cos).
        private static Vector2 RotateVector2(Vector2 v, float radians)
        {
            float sine = Mathf.Sin(radians);
            float cosine = Mathf.Cos(radians);
            return new Vector2(
                (v.x * cosine) - (v.y * sine),
                (v.x * sine) + (v.y * cosine));
        }

        private sealed class SnackProjectile
        {
            public Vector2 Position { get; set; }
            public Vector2 Direction { get; set; }
            public float Speed { get; set; }
            public int Damage { get; set; }
            public float LifetimeRemaining { get; set; }
            public float Radius { get; set; }
            public GameObject Visual { get; set; }
        }

        // A brief, lingering hazard left where a snack projectile expired. It shares MudPuddleEffect's
        // position/radius/lifetime/tick/damage shape
        // but has no slow component and a much shorter lifetime.
        private sealed class SnackCrumbZone
        {
            public Vector2 Position { get; set; }
            public float Radius { get; set; }
            public float LifetimeRemaining { get; set; }
            public float TickRemaining { get; set; }
            public int Damage { get; set; }
            public GameObject Visual { get; set; }
        }

        private sealed class MudPuddleEffect
        {
            public Vector2 Position { get; set; }
            public float Radius { get; set; }
            public float LifetimeRemaining { get; set; }
            public float TickRemaining { get; set; }
            public int Damage { get; set; }
            public float SlowMultiplier { get; set; } = 1f;
            public GameObject Visual { get; set; }
        }

        private sealed class PicnicPatchEffect
        {
            public Vector2 Position { get; set; }
            public float Radius { get; set; }
            public float RelocateRemaining { get; set; }
            public float PlayerFeedRemaining { get; set; }
            public float EnemyTickRemaining { get; set; }
            public int FeedCount { get; set; }
            public GameObject Visual { get; set; }
            public float PickupSpawnRemaining { get; set; }
        }

        // One entry per currently-staggered bot. See
        // AddOrRefreshBotStagger/TickBotStaggers for the compose-with-MudPuddle rationale.
        private sealed class BotStagger
        {
            public int BotHandleIndex { get; set; }
            public float RemainingSeconds { get; set; }
            public float Multiplier { get; set; }
        }

        // NOTE (both AddCircleEffect and CreateCircleZoneVisual below): outlineWidth is intentionally
        // unused. RingSprite (AbilityVisualFactory) bakes a fixed ~28%-of-radius band ratio rather than
        // a variable-thickness ring per call.
        private void AddCircleEffect(string name, Vector2 position, float radius, Color fillColor, Color outlineColor, float outlineWidth, float lifetimeSeconds)
        {
            if (!_context.CreateVisualEffectNodes)
            {
                _context.AddEffectNode(null);
                return;
            }

            var template = GetOrBuildCircleEffectTemplate();
            float safeLifetime = Math.Max(0.05f, lifetimeSeconds);
            var instance = _context.AcquireEffectVisual(template, position, safeLifetime);
            if (instance == null)
                return;

            float radiusUnits = ViewScale.PxToUnits(radius);
            ConfigureCircleInstance(instance, radiusUnits, fillColor, outlineColor, out var outlineBaseScale);

            // Static ring. The pulse/expand animation is
            // intentionally NOT wired here — GetOrBuildCircleEffectTemplate builds its template with
            // withPulse:false, so no AbilityPulseAnimator is attached and this is a safe no-op. The
            // AbilityPulseAnimator class itself is kept intact as the revert lever: flip that one bool
            // back to true to re-attach it, no other code changes needed.
            var pulse = instance.GetComponentInChildren<AbilityPulseAnimator>();
            pulse?.Begin(safeLifetime, CircleEffectPulseStartScale, CircleEffectPulseEndScale, outlineBaseScale);

            instance.name = name;
            _context.AddEffectNode(instance);
        }

        private GameObject CreateCircleZoneVisual(string name, Vector2 position, float radius, Color fillColor, Color outlineColor, float outlineWidth)
        {
            if (!_context.CreateVisualEffectNodes)
            {
                _context.AddEffectNode(null);
                return null;
            }

            var template = GetOrBuildCircleZoneTemplate();
            var instance = _context.AcquireEffectVisual(template, position, CircleZoneSafetyNetLifetimeSeconds);
            if (instance == null)
                return null;

            float radiusUnits = ViewScale.PxToUnits(radius);
            ConfigureCircleInstance(instance, radiusUnits, fillColor, outlineColor, out _);

            instance.name = name;
            _context.AddEffectNode(instance);
            return instance;
        }

        /// <summary>Shared configuration for both circle-shaped templates (Fill + optional Outline
        /// children, see <see cref="BuildCircleTemplate"/>): tints each to the caller's color and
        /// scales each to the ability's gameplay-pixel radius (converted once, here, to view units).</summary>
        private static void ConfigureCircleInstance(GameObject instance, float radiusUnits, Color fillColor, Color outlineColor, out Vector3 outlineBaseScale)
        {
            outlineBaseScale = Vector3.one;

            var fillTransform = instance.transform.Find("Fill");
            var fillSr = fillTransform != null ? fillTransform.GetComponent<SpriteRenderer>() : null;
            if (fillSr != null)
            {
                fillSr.color = fillColor;
                AbilityVisualFactory.ScaleSpriteToRadius(fillSr, radiusUnits);
            }

            var outlineTransform = instance.transform.Find("Outline");
            var outlineSr = outlineTransform != null ? outlineTransform.GetComponent<SpriteRenderer>() : null;
            if (outlineSr != null)
            {
                outlineSr.color = outlineColor;
                AbilityVisualFactory.ScaleSpriteToRadius(outlineSr, radiusUnits);
                outlineBaseScale = outlineTransform.localScale;
            }
        }

        private static GameObject GetOrBuildCircleZoneTemplate()
        {
            if (_circleZoneTemplate != null)
                return _circleZoneTemplate;

            _circleZoneTemplate = BuildCircleTemplate("CircleZoneTemplate", withPulse: false);
            return _circleZoneTemplate;
        }

        private static GameObject GetOrBuildCircleEffectTemplate()
        {
            if (_circleEffectTemplate != null)
                return _circleEffectTemplate;

            // withPulse:true makes HerdRoar's ring expand and BubbleGuard's break pop scale.
            _circleEffectTemplate = BuildCircleTemplate("CircleEffectTemplate", withPulse: true);
            return _circleEffectTemplate;
        }

        /// <summary>Both shared circle stubs (<see cref="CreateCircleZoneVisual"/> for MudPuddle/
        /// PicnicPatch, <see cref="AddCircleEffect"/> for HerdRoar/BubbleGuard break-pop) render as a
        /// translucent Fill (<see cref="AbilityVisualFactory.SoftCircleSprite"/>) plus a more-visible
        /// Outline (<see cref="AbilityVisualFactory.RingSprite"/>).</summary>
        private static GameObject BuildCircleTemplate(string name, bool withPulse)
        {
            var root = new GameObject(name);
            root.SetActive(false);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(root.transform, false);
            var fillSr = fillGo.AddComponent<SpriteRenderer>();
            fillSr.sprite = AbilityVisualFactory.SoftCircleSprite;
            fillSr.sortingOrder = EffectFillSortingOrder;

            var outlineGo = new GameObject("Outline");
            outlineGo.transform.SetParent(root.transform, false);
            var outlineSr = outlineGo.AddComponent<SpriteRenderer>();
            outlineSr.sprite = AbilityVisualFactory.RingSprite;
            outlineSr.sortingOrder = EffectOutlineSortingOrder;

            if (withPulse)
                outlineGo.AddComponent<AbilityPulseAnimator>();

            root.AddComponent<AbilityEffectLifetime>();
            return root;
        }
    }

    public readonly struct AbilityDebugSnapshot
    {
        public AbilityDebugSnapshot(
            AbilityId id,
            int tier,
            int stage,
            float cooldownRemaining,
            int chargeCount,
            float rechargeRemaining,
            int activeEffectCount)
        {
            Id = id;
            Tier = tier;
            Stage = stage;
            CooldownRemaining = cooldownRemaining;
            ChargeCount = chargeCount;
            RechargeRemaining = rechargeRemaining;
            ActiveEffectCount = activeEffectCount;
        }

        public AbilityId Id { get; }
        public int Tier { get; }
        public int Stage { get; }
        public float CooldownRemaining { get; }
        public int ChargeCount { get; }
        public float RechargeRemaining { get; }
        public int ActiveEffectCount { get; }
    }
}
