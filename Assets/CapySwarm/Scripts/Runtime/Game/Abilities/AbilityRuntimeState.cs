using System.Collections.Generic;
using CapySwarm.Types;
using UnityEngine;

namespace CapySwarm.Game.Abilities
{
    /// <summary>
    /// Mutable per-run state for one battle ability.
    /// </summary>
    public sealed class AbilityRuntimeState
    {
        private readonly Dictionary<string, float> _counters = new();

        public AbilityRuntimeState(AbilityId id)
        {
            Id = id;
        }

        public AbilityId Id { get; }
        public int Tier { get; internal set; }
        public float CooldownRemaining { get; internal set; }
        public int ChargeCount { get; internal set; }
        public float RechargeRemaining { get; internal set; }
        public int ActiveEffectCount { get; internal set; }
        internal Vector2 LastDirection { get; set; } = Vector2.down;
        internal Vector2 PendingExtraCastDirection { get; set; } = Vector2.down;
        internal float PendingExtraCastDelay { get; set; }
        public IReadOnlyDictionary<string, float> Counters => _counters;

        internal void SetCounter(string key, float value)
        {
            _counters[key] = value;
        }

        internal bool TryGetCounter(string key, out float value)
        {
            return _counters.TryGetValue(key, out value);
        }
    }
}
