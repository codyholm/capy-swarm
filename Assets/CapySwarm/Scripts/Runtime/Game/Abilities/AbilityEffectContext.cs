using UnityEngine;
using System;
using System.Collections.Generic;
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
            Action<AbilityId, int> recordAbilityChargeAbsorbed = null)
        {
            Rng = rng ?? new System.Random();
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
    }
}
