using System;
using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    [DisallowMultipleComponent]
    public sealed class Pickup : MonoBehaviour
    {
        public const string IconChildName = "Icon";
        public const string ShadowChildName = "Shadow";
        public const string GlowChildName = "Glow";

        [SerializeField] private PickupType _type;
        [SerializeField] private SpriteRenderer _icon;
        [SerializeField] private SpriteRenderer _shadow;
        [SerializeField] private SpriteRenderer _glow;

        [Tooltip("Food-only: variant icons GameRng-selects among on every Acquire (authored " +
                 "ambient Food factory + PickupIconFactory.GetFoodVariantIcon intent — see the " +
                 "earlier requirement Decision Log for why real authored never actually shows the variety). Left empty " +
                 "on the Coin/Shield/Energy prefabs.")]
        [SerializeField] private Sprite[] _foodVariantIcons = Array.Empty<Sprite>();

        [Header("Glow pulse (default speed 2.0, amount 0.2)")]
        [SerializeField] private float _glowPulseSpeed = 2.0f;
        [SerializeField] private float _glowPulseAmount = 0.2f;

        private Vector3 _glowBaseScale = Vector3.one;
        private float _pulseTime;
        private bool _glowBaseScaleCaptured;

        public PickupType Type => _type;

        /// <summary>Lifecycle provenance assigned on every pool acquisition.</summary>
        public PickupSource Source { get; private set; }

        /// <summary>
        /// Deterministic per-round identity for this acquisition. A pooled object receives a fresh
        /// value every time it is rented, so object identity cannot make two distinct lifecycles
        /// look like the same pickup.
        /// </summary>
        public int AcquisitionId { get; private set; }

        /// <summary>Last position this pickup was placed at, in GAMEPLAY PIXELS (corner-origin, +Y
        /// down) — the space SpawnController/SpawnHelper produce. Set by <see cref="PickupPool"/>.</summary>
        public Vector2 PositionPx { get; private set; }

        /// <summary>Accumulated gameplay lifetime in seconds. SpawningOrchestrator advances this with
        /// injected simulation dt; it is intentionally independent of the cosmetic glow animation.</summary>
        public float AgeSeconds { get; internal set; }

        public SpriteRenderer Icon => _icon;
        public SpriteRenderer Shadow => _shadow;
        public SpriteRenderer Glow => _glow;

        // ---- presentation visibility (mirrors HerdView.Visible) ----
        private bool _visible = true;

        /// <summary>
        /// Renderer visibility, via the shared <see cref="SpriteVisibility"/> seam. A hidden pickup
        /// keeps its acquisition identity, position, age and pool membership — only the
        /// SpriteRenderers toggle. Unlike an enemy, a pickup has no arrival treatment, so unlike
        /// <c>BotManager.ActivateBot</c> this returns instantly in both directions.
        /// </summary>
        public bool Visible
        {
            get => _visible;
            set
            {
                _visible = value;
                SpriteVisibility.SetVisible(this, value);
            }
        }

        private void Awake()
        {
            CacheChildren();
            CaptureGlowBaseScale();
        }

        private void CacheChildren()
        {
            if (_icon == null) _icon = FindChildRenderer(IconChildName);
            if (_shadow == null) _shadow = FindChildRenderer(ShadowChildName);
            if (_glow == null) _glow = FindChildRenderer(GlowChildName);
        }

        private SpriteRenderer FindChildRenderer(string childName)
        {
            var t = transform.Find(childName);
            return t != null ? t.GetComponent<SpriteRenderer>() : null;
        }

        private void CaptureGlowBaseScale()
        {
            if (_glowBaseScaleCaptured)
                return;
            if (_glow != null)
                _glowBaseScale = _glow.transform.localScale;
            _glowBaseScaleCaptured = true;
        }

        public void SetIcon(Sprite icon)
        {
            if (_icon != null)
                _icon.sprite = icon;
        }

        /// <summary>
        /// Called by <see cref="PickupPool.Acquire"/>: places the pickup (gameplay px in, view units
        /// out — same affine map as ArenaLoader/HerdView), rolls a fresh food-variant icon if this
        /// instance carries variants, and resets the glow pulse phase/scale and visibility so a
        /// reused pooled instance doesn't inherit stale presentation state from its previous life.
        /// </summary>
        internal void OnAcquired(
            PickupSource source,
            Vector2 positionPx,
            Vector3 positionUnits,
            int acquisitionId)
        {
            CacheChildren();
            CaptureGlowBaseScale();

            PositionPx = positionPx;
            Source = source;
            AcquisitionId = acquisitionId;
            AgeSeconds = 0f;
            transform.position = positionUnits;

            if (_foodVariantIcons != null && _foodVariantIcons.Length > 0)
                SetIcon(_foodVariantIcons[GameRng.Range(0, _foodVariantIcons.Length)]);

            _pulseTime = 0f;
            if (_glow != null)
                _glow.transform.localScale = _glowBaseScale;

            // A pooled instance must not inherit presentation state from its previous life: a pickup
            // released while hidden (e.g. a restart during the round-start guidance gate) would
            // otherwise be rented back invisible.
            Visible = true;
        }

        private void Update()
        {
            if (_glow == null)
                return;

            // Glow pulse behavior: pulseTime += delta * PulseSpeed; scale = base * (1 + sin(pulseTime * tau) * PulseAmount).
            _pulseTime += Time.deltaTime * _glowPulseSpeed;
            float pulse = 1f + Mathf.Sin(_pulseTime * Mathf.PI * 2f) * _glowPulseAmount;
            _glow.transform.localScale = _glowBaseScale * pulse;
        }
    }
}
