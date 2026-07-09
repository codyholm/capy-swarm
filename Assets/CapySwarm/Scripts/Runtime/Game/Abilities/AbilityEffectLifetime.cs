using UnityEngine;

namespace CapySwarm.Game.Abilities
{
    [DisallowMultipleComponent]
    public sealed class AbilityEffectLifetime : MonoBehaviour
    {
        private AbilityEffectPool _pool;
        private float _remainingSeconds;
        private bool _released;

        /// <summary>(Re)configure this rented instance: how long until it self-releases, and which
        /// pool to return to. Call every time an instance is (re-)rented — the component is reused
        /// across Acquire/Release cycles, never destroyed.</summary>
        public void Begin(AbilityEffectPool pool, float lifetimeSeconds)
        {
            _pool = pool;
            _remainingSeconds = Mathf.Max(0f, lifetimeSeconds);
            _released = false;
            enabled = true;
        }

        /// <summary>Release this effect back to its pool NOW, regardless of remaining lifetime.
        /// Idempotent: a second call (or the natural Update timeout racing an already-explicit early
        /// release) is a safe no-op.</summary>
        public void ReleaseNow()
        {
            if (_released)
                return;

            _released = true;
            enabled = false;
            _pool?.Release(gameObject);
        }

        private void Update()
        {
            _remainingSeconds -= Time.deltaTime;
            if (_remainingSeconds <= 0f)
                ReleaseNow();
        }
    }
}
