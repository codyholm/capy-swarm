using CapySwarm.UI;
using UnityEngine;

namespace CapySwarm.Game.Abilities
{
    [DisallowMultipleComponent]
    public sealed class AbilityPulseAnimator : MonoBehaviour
    {
        private float _elapsed;
        private float _duration = 1f;
        private float _startScale = 1f;
        private float _endScale = 1f;
        private Vector3 _baseScale = Vector3.one;
        private bool _running;

        /// <summary>(Re)start the pulse: <paramref name="baseScale"/> is the caller's already-computed
        /// "final radius" scale (e.g. from <see cref="CapySwarm.Rendering.AbilityVisualFactory.ScaleSpriteToRadius"/>);
        /// this component animates a MULTIPLIER on top of it from <paramref name="startScale"/> to
        /// <paramref name="endScale"/> across <paramref name="durationSeconds"/>.</summary>
        public void Begin(float durationSeconds, float startScale, float endScale, Vector3 baseScale)
        {
            _duration = Mathf.Max(0.01f, durationSeconds);
            _startScale = startScale;
            _endScale = endScale;
            _baseScale = baseScale;
            _elapsed = 0f;
            _running = true;

            // Reduced Motion removes the decorative expand only; the ring's informational presence
            // (it reached its final radius) still has to survive, so snap straight there instead of
            // hiding it or leaving it at the smaller start scale.
            if (!AnimationSettings.ShouldAnimate)
            {
                transform.localScale = _baseScale * _endScale;
                _running = false;
                return;
            }

            transform.localScale = _baseScale * _startScale;
        }

        private void Update()
        {
            if (!_running)
                return;

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            transform.localScale = _baseScale * Mathf.Lerp(_startScale, _endScale, t);

            if (t >= 1f)
                _running = false;
        }
    }
}
