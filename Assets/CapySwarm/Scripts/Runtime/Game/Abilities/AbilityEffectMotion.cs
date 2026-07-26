using System;
using CapySwarm.UI;
using UnityEngine;

namespace CapySwarm.Game.Abilities
{
    /// <summary>
    /// Pooled, decorative-only motion driver for ability effect visuals: a continuous spin, a
    /// continuous-or-decaying scale pulse (the same primitive covers a persistent "surface churn" and
    /// a one-shot "spawn pop", depending on whether a decay rate is supplied), a linear scale collapse,
    /// and a time-windowed alpha fade — composed from a single <see cref="Configure"/> call so a
    /// rented instance never carries state left over from a previous cast.
    ///
    /// Reduced Motion (<see cref="AnimationSettings.ShouldAnimate"/>) is read ONCE, at
    /// <see cref="Configure"/> time: when it is off, every animated aspect snaps immediately to a
    /// static informational pose (full opacity, base scale, zero rotation) and <see cref="Update"/>
    /// does no further work for the rest of this rental. Every animated property here is purely
    /// cosmetic (never consulted by simulation/damage/targeting), so driving it from
    /// <see cref="Time.deltaTime"/> rather than the fixed gameplay step is safe and matches the
    /// existing <see cref="AbilityPulseAnimator"/>/<see cref="CapySwarm.Rendering.GlowPulse"/>
    /// precedent.
    ///
    /// Safe to Acquire/Release repeatedly from a pool: every field is reset by <see cref="Configure"/>,
    /// which every caller invokes immediately after acquiring/re-tinting a rented instance (the same
    /// convention <see cref="AbilityPulseAnimator.Begin"/> already establishes) -- nothing here relies
    /// on a freshly-instantiated default.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AbilityEffectMotion : MonoBehaviour
    {
        /// <summary>A fade never drives an effect all the way to invisible. This driver runs on the
        /// cosmetic real-time clock while the rules that decide an effect is still ALIVE run on the
        /// fixed simulation step, and the two diverge whenever frame time is clamped under load. If a
        /// fade were allowed to reach zero it could therefore blank a puddle that is still damaging,
        /// or a snack that is still in flight, while the player has no way to know either is there.
        /// Holding a floor keeps a live effect readable no matter how far the two clocks drift; the
        /// effect still disappears exactly when the simulation releases it.</summary>
        private const float MinimumVisibleAlphaFactor = 0.2f;

        private Transform _motionTarget;
        private Vector3 _baseScale = Vector3.one;

        private SpriteRenderer[] _fadeSprites = Array.Empty<SpriteRenderer>();
        private Color[] _fadeSpriteBaseColors = Array.Empty<Color>();
        private LineRenderer _fadeLine;
        private Color _fadeLineBaseColor;

        private float _elapsedSeconds;
        private float _durationSeconds = 1f;
        private float _fadeStartFraction = 1f; // 1 = never fades within this rental's duration
        private float _spinDegreesPerSecond;
        private float _pulseAmplitude;
        private float _pulseFrequencyHz;
        private float _pulseDecayPerSecond;
        private float _collapseToScale = 1f; // 1 = no collapse
        private bool _staticPose;

        /// <summary>(Re)configure every animated aspect of this rented instance. Call once per
        /// Acquire, immediately after tinting/sizing whichever renderers this instance drives --
        /// resets ALL state, so a reused pooled instance never carries over a previous cast's timers,
        /// targets or fade renderers. Copies (rather than retains) <paramref name="fadeSprites"/>' own
        /// element references into private storage, so callers may safely reuse ONE scratch array
        /// across back-to-back Configure calls for different simultaneously-alive instances (e.g.
        /// several sink bursts spawned in the same tick) without them aliasing each other.</summary>
        public void Configure(
            Transform motionTarget,
            float durationSeconds,
            float fadeStartFraction = 1f,
            float spinDegreesPerSecond = 0f,
            float pulseAmplitude = 0f,
            float pulseFrequencyHz = 0f,
            float pulseDecayPerSecond = 0f,
            float collapseToScale = 1f,
            SpriteRenderer[] fadeSprites = null,
            LineRenderer fadeLine = null)
        {
            _motionTarget = motionTarget != null ? motionTarget : transform;
            _baseScale = _motionTarget.localScale;
            _durationSeconds = Mathf.Max(0.01f, durationSeconds);
            _fadeStartFraction = Mathf.Clamp01(fadeStartFraction);
            _spinDegreesPerSecond = spinDegreesPerSecond;
            _pulseAmplitude = pulseAmplitude;
            _pulseFrequencyHz = pulseFrequencyHz;
            _pulseDecayPerSecond = Mathf.Max(0f, pulseDecayPerSecond);
            _collapseToScale = collapseToScale;
            _elapsedSeconds = 0f;

            int fadeCount = fadeSprites?.Length ?? 0;
            if (_fadeSprites.Length != fadeCount)
            {
                _fadeSprites = fadeCount > 0 ? new SpriteRenderer[fadeCount] : Array.Empty<SpriteRenderer>();
                _fadeSpriteBaseColors = fadeCount > 0 ? new Color[fadeCount] : Array.Empty<Color>();
            }
            for (int i = 0; i < fadeCount; i++)
            {
                _fadeSprites[i] = fadeSprites[i];
                _fadeSpriteBaseColors[i] = fadeSprites[i] != null ? fadeSprites[i].color : Color.white;
            }

            _fadeLine = fadeLine;
            _fadeLineBaseColor = _fadeLine != null ? _fadeLine.startColor : Color.white;

            _staticPose = !AnimationSettings.ShouldAnimate;
            ApplyFrame(alphaFactor: 1f, scaleMultiplier: 1f, spinDegrees: 0f);
        }

        private void OnDisable()
        {
            // Release returns a pooled instance mid-animation, so the transform keeps whatever pose the
            // last animated frame left it in. Configure captures the CURRENT scale as its base, so
            // without this restore a collapsing or continuously-pulsing effect would fold that
            // shrunken/offset pose into the next rental's baseline and compound it on every reuse.
            // Effects whose target is re-scaled on acquire were unaffected; ones driven from the
            // rented root were not, so the reset lives here rather than at each call site.
            if (_motionTarget != null)
            {
                _motionTarget.localScale = _baseScale;
                _motionTarget.localRotation = Quaternion.identity;
            }

            _staticPose = true; // nothing animates again until the next Configure
        }

        private void Update()
        {
            if (_staticPose)
                return; // static informational pose already applied in Configure; no per-frame work.

            _elapsedSeconds += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsedSeconds / _durationSeconds);

            float pulseMultiplier = 1f;
            if (_pulseAmplitude != 0f)
            {
                // A decay rate of 0 keeps the oscillation running for this rental's whole life (a
                // persistent "churn"); a positive decay rate damps it to a stop after a couple of
                // cycles (a "pop that settles").
                float decay = _pulseDecayPerSecond > 0f ? Mathf.Exp(-_pulseDecayPerSecond * _elapsedSeconds) : 1f;
                pulseMultiplier = 1f + (_pulseAmplitude * decay * Mathf.Sin(_elapsedSeconds * _pulseFrequencyHz * Mathf.PI * 2f));
            }

            float collapseMultiplier = Mathf.Lerp(1f, _collapseToScale, t);
            float spinDegrees = _spinDegreesPerSecond * _elapsedSeconds;

            float alphaFactor = 1f;
            if (_fadeStartFraction < 1f && t > _fadeStartFraction)
            {
                float fadeT = (t - _fadeStartFraction) / (1f - _fadeStartFraction);
                alphaFactor = Mathf.Max(MinimumVisibleAlphaFactor, 1f - Mathf.Clamp01(fadeT));
            }

            ApplyFrame(alphaFactor, pulseMultiplier * collapseMultiplier, spinDegrees);
        }

        private void ApplyFrame(float alphaFactor, float scaleMultiplier, float spinDegrees)
        {
            if (_motionTarget != null)
            {
                _motionTarget.localScale = _baseScale * scaleMultiplier;
                _motionTarget.localRotation = Quaternion.Euler(0f, 0f, spinDegrees);
            }

            for (int i = 0; i < _fadeSprites.Length; i++)
            {
                var sprite = _fadeSprites[i];
                if (sprite == null)
                    continue;

                var baseColor = _fadeSpriteBaseColors[i];
                sprite.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * alphaFactor);
            }

            if (_fadeLine != null)
            {
                var lineColor = new Color(_fadeLineBaseColor.r, _fadeLineBaseColor.g, _fadeLineBaseColor.b, _fadeLineBaseColor.a * alphaFactor);
                _fadeLine.startColor = lineColor;
                _fadeLine.endColor = lineColor;
            }
        }
    }
}
