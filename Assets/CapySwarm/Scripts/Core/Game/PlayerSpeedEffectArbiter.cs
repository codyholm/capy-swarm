using System.Collections.Generic;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    /// <summary>
    /// Composes independently timed player-speed effects without depending on engine time.
    /// </summary>
    public sealed class PlayerSpeedEffectArbiter
    {
        private const float BaselineMultiplier = 1f;

        private readonly Dictionary<AbilityId, ActiveEffect> _effects =
            new Dictionary<AbilityId, ActiveEffect>(2);
        private readonly List<AbilityId> _expiredSources = new List<AbilityId>(2);

        /// <summary>
        /// Gets the strongest active effect without allowing temporary buffs to reduce baseline speed.
        /// </summary>
        public float CurrentMultiplier
        {
            get
            {
                float current = BaselineMultiplier;
                foreach (KeyValuePair<AbilityId, ActiveEffect> pair in _effects)
                {
                    if (pair.Value.Multiplier > current)
                        current = pair.Value.Multiplier;
                }

                return current;
            }
        }

        /// <summary>
        /// Replaces the effect from <paramref name="source"/>. A finite non-positive duration removes
        /// only that source, while any non-finite input leaves existing state unchanged.
        /// </summary>
        public void Grant(AbilityId source, float multiplier, float durationSeconds)
        {
            if (!IsFinite(multiplier) || !IsFinite(durationSeconds))
                return;

            if (durationSeconds <= 0f)
            {
                _effects.Remove(source);
                return;
            }

            if (_effects.TryGetValue(source, out ActiveEffect effect))
            {
                effect.Multiplier = multiplier;
                effect.RemainingSeconds = durationSeconds;
                return;
            }

            _effects.Add(source, new ActiveEffect(multiplier, durationSeconds));
        }

        /// <summary>
        /// Advances every active source by the same injected duration. Invalid or negative deltas are
        /// treated as zero.
        /// </summary>
        public void Tick(float dt)
        {
            if (!IsFinite(dt) || dt <= 0f)
                return;

            _expiredSources.Clear();
            foreach (KeyValuePair<AbilityId, ActiveEffect> pair in _effects)
            {
                pair.Value.RemainingSeconds -= dt;
                if (pair.Value.RemainingSeconds <= 0f)
                    _expiredSources.Add(pair.Key);
            }

            for (int i = 0; i < _expiredSources.Count; i++)
                _effects.Remove(_expiredSources[i]);
        }

        /// <summary>
        /// Removes every active source and restores the baseline multiplier.
        /// </summary>
        public void Reset()
        {
            _effects.Clear();
            _expiredSources.Clear();
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private sealed class ActiveEffect
        {
            public ActiveEffect(float multiplier, float remainingSeconds)
            {
                Multiplier = multiplier;
                RemainingSeconds = remainingSeconds;
            }

            public float Multiplier { get; set; }
            public float RemainingSeconds { get; set; }
        }
    }
}
