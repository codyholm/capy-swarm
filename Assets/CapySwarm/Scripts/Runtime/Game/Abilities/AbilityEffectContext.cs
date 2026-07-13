using UnityEngine;
using System;
using System.Collections.Generic;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.Game.Abilities
{
    public readonly struct AbilityBotHandle
    {
        internal AbilityBotHandle(int index)
        {
            Index = index;
        }

        internal int Index { get; }
    }

    public readonly struct AbilityBotSnapshot
    {
        public AbilityBotSnapshot(AbilityBotHandle handle, Vector2 leaderPosition, int herdSize)
        {
            Handle = handle;
            LeaderPosition = leaderPosition;
            HerdSize = herdSize;
        }

        public AbilityBotHandle Handle { get; }
        public Vector2 LeaderPosition { get; }
        public int HerdSize { get; }
    }

    /// <summary>
    /// Narrow bridge from ability runtime code back into round/gameplay services.
    /// </summary>
    public sealed class AbilityEffectContext
    {
        public AbilityEffectContext(
            System.Random rng,
            Func<Vector2> getPlayerLeaderPosition,
            Func<Vector2> getPlayerDirection,
            Func<int> getPlayerHerdSize,
            Func<IReadOnlyList<AbilityBotSnapshot>> getBotSnapshots,
            Action<AbilityBotHandle, List<Vector2>> copyBotSegmentPositions,
            Func<int> getCurrentBattleScore,
            Action<GameObject> addEffectNode,
            Action<Vector2, string, Color> spawnPopup,
            Action<Vector2, string> applyPlayerFoodTick,
            Func<AbilityBotHandle, int, AbilityId, Vector2, bool> damageBotHerd,
            Action<AbilityBotHandle, Vector2> nudgeBotHerd,
            Action<float> grantTimedShield,
            Action refreshShieldVisual,
            bool createVisualEffectNodes = true,
            Action<AbilityBotHandle, float> setBotSpeedMultiplier = null,
            Action<float> setAllBotSpeedMultipliers = null,
            Func<Vector2, float, Vector2> clampArenaPosition = null,
            Action<AbilityId, int, int> recordAbilityCast = null,
            Action<AbilityId, int, bool> recordAbilityHit = null,
            Action<AbilityId, int> recordAbilityChargeAbsorbed = null,
            Func<GameObject, Vector2, float, GameObject> acquireEffectVisual = null,
            Action<GameObject, Vector2> repositionEffectVisual = null,
            Func<Sprite> getFoodIconSprite = null,
            Action<Vector2, PickupType> spawnPickup = null,
            Action<float, float> grantTimedPlayerSpeedBuff = null,
            Action<AbilityBotHandle, float, float> grantTimedBotStagger = null)
        {
            // wave) used to mint a FRESH, unseeded System.Random per context instance here — breaking
            // --seed determinism the moment an ability actually consumed context.Rng. Route through the
            // one shared DemoRng-aware source instead (GameRng.Shared: DemoRng.Shared when initialized,
            // else the same lazily-created fallback GameRng itself uses).
            Rng = rng ?? GameRng.Shared;
            GetPlayerLeaderPosition = getPlayerLeaderPosition ?? (() => Vector2.zero);
            GetPlayerDirection = getPlayerDirection ?? (() => Vector2.zero);
            GetPlayerHerdSize = getPlayerHerdSize ?? (() => 0);
            GetBotSnapshots = getBotSnapshots ?? (() => Array.Empty<AbilityBotSnapshot>());
            CopyBotSegmentPositions = copyBotSegmentPositions ?? ((_, results) => results?.Clear());
            GetCurrentBattleScore = getCurrentBattleScore ?? (() => 0);
            AddEffectNode = addEffectNode ?? (_ => { });
            SpawnPopup = spawnPopup ?? ((_, _, _) => { });
            ApplyPlayerFoodTick = applyPlayerFoodTick ?? ((_, _) => { });
            DamageBotHerd = damageBotHerd ?? ((_, _, _, _) => false);
            NudgeBotHerd = nudgeBotHerd ?? ((_, _) => { });
            GrantTimedShield = grantTimedShield ?? (_ => { });
            RefreshShieldVisual = refreshShieldVisual ?? (() => { });
            CreateVisualEffectNodes = createVisualEffectNodes;
            SetBotSpeedMultiplier = setBotSpeedMultiplier ?? ((_, _) => { });
            SetAllBotSpeedMultipliers = setAllBotSpeedMultipliers ?? (_ => { });
            ClampArenaPosition = clampArenaPosition ?? ((position, _) => position);
            RecordAbilityCast = recordAbilityCast ?? ((_, _, _) => { });
            RecordAbilityHit = recordAbilityHit ?? ((_, _, _) => { });
            RecordAbilityChargeAbsorbed = recordAbilityChargeAbsorbed ?? ((_, _) => { });

            // every other callback above) — AbilitySystem's Create*/Add*Effect bodies rent pooled
            // visuals through these rather than reaching for AssetDatabase/Resources (neither is
            // available to a plain C# class with no scene presence). Defaulting acquireEffectVisual to
            // "always returns null" and getFoodIconSprite to "always returns null" keeps every existing
            // caller that doesn't wire these (all 29 AbilitySystem rules tests construct a context with
            // CreateVisualEffectNodes:false, so these are never invoked there) unaffected.
            AcquireEffectVisual = acquireEffectVisual ?? ((_, _, _) => null);
            RepositionEffectVisual = repositionEffectVisual ?? ((_, _) => { });
            GetFoodIconSprite = getFoodIconSprite ?? (() => null);

            // callback above. PicnicPatch's Garden Patch/Grand Picnic and HerdRoar's Battle Cry/
            SpawnPickup = spawnPickup ?? ((_, _) => { });
            GrantTimedPlayerSpeedBuff = grantTimedPlayerSpeedBuff ?? ((_, _) => { });
            GrantTimedBotStagger = grantTimedBotStagger ?? ((_, _, _) => { });
        }

        public System.Random Rng { get; }
        public Func<Vector2> GetPlayerLeaderPosition { get; }
        public Func<Vector2> GetPlayerDirection { get; }
        public Func<int> GetPlayerHerdSize { get; }
        public Func<IReadOnlyList<AbilityBotSnapshot>> GetBotSnapshots { get; }
        public Action<AbilityBotHandle, List<Vector2>> CopyBotSegmentPositions { get; }
        public Func<int> GetCurrentBattleScore { get; }
        public Action<GameObject> AddEffectNode { get; }
        public Action<Vector2, string, Color> SpawnPopup { get; }
        public Action<Vector2, string> ApplyPlayerFoodTick { get; }
        public Func<AbilityBotHandle, int, AbilityId, Vector2, bool> DamageBotHerd { get; }
        public Action<AbilityBotHandle, Vector2> NudgeBotHerd { get; }
        public Action<float> GrantTimedShield { get; }
        public Action RefreshShieldVisual { get; }
        public bool CreateVisualEffectNodes { get; }
        public Action<AbilityBotHandle, float> SetBotSpeedMultiplier { get; }
        public Action<float> SetAllBotSpeedMultipliers { get; }
        public Func<Vector2, float, Vector2> ClampArenaPosition { get; }
        public Action<AbilityId, int, int> RecordAbilityCast { get; }
        public Action<AbilityId, int, bool> RecordAbilityHit { get; }
        public Action<AbilityId, int> RecordAbilityChargeAbsorbed { get; }

        /// positioned (px→view-units, the ONE conversion AbilitySystem itself can't perform without
        /// GameContext.BoundsUnits) and lifetime-configured instance, or null when visuals are off /
        /// unwired. The returned instance already carries a configured <c>AbilityEffectLifetime</c>
        /// instead of falling back to <c>Destroy</c>.</summary>
        public Func<GameObject, Vector2, float, GameObject> AcquireEffectVisual { get; }

        /// <see cref="AcquireEffectVisual"/> converts its initial position) — SnackToss's projectile
        /// needs this every tick; effects that never move (zones, one-shot rings) never call it.</summary>
        public Action<GameObject, Vector2> RepositionEffectVisual { get; }

        /// Food pickup prefab already carries (Decision Log: no new bespoke VFX authoring) rather than
        /// a procedurally-baked stand-in; null when unwired/unavailable (procedural fallback).</summary>
        public Func<Sprite> GetFoodIconSprite { get; }

        /// position, subject to whatever per-type cap the caller's spawning machinery already
        /// enforces (e.g. <c>ArenaConfig.MaxFoodCount</c>) -- a no-op past the cap, same contract as
        /// every existing spawn path. First caller: PicnicPatch's Garden Patch (stage &gt;= 1), which
        /// occasionally sprouts a food pickup inside its own radius.</summary>
        public Action<Vector2, PickupType> SpawnPickup { get; }

        /// multiplier, refreshing (not stacking) if already active -- mirrors <see cref="GrantTimedShield"/>'s
        /// one-shot-grant contract (the receiving side owns the expiry timer). A caller that wants a
        /// continuous while-present aura (PicnicPatch's Grand Picnic) simply re-grants every tick the
        /// player stays in range with a short duration; a caller that wants a one-shot surge (HerdRoar's
        /// Stampede Roar) grants once per cast with a longer duration.</summary>
        public Action<float, float> GrantTimedPlayerSpeedBuff { get; }

        /// one bot as part of an active stagger effect. Unlike <see cref="SetBotSpeedMultiplier"/> (a
        /// plain, one-off set with no notion of duration), the caller re-invokes this every tick for the stagger's remaining
        /// call can happen AFTER MudPuddle's per-tick <c>ResetVisibleBotSpeedMultipliers</c>, letting a
        /// HerdRoar Battle Cry stagger survive being equipped alongside MudPuddle (plan Decision Log
        /// RISK note). First/only caller today: HerdRoar's Battle Cry (stage &gt;= 1).</summary>
        public Action<AbilityBotHandle, float, float> GrantTimedBotStagger { get; }
    }
}
