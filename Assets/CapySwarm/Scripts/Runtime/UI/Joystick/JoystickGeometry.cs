namespace CapySwarm.UI
{
    /// <summary>
    /// Single source of truth for virtual-joystick geometry, in reference-canvas pixels at the Medium
    /// size bucket. The runtime facade (<see cref="TouchJoystick"/>) and the scene builder both consume
    /// these values, so the visible base, the Fixed circular acquisition surface, the Dynamic edge-nudge
    /// envelope, and the native stick movement range cannot silently drift apart when one is tuned or the
    /// base art is swapped.
    ///
    /// The Fixed activation surface diameter and the Dynamic nudge half-extent are deliberately absent:
    /// they <em>derive</em> from the base geometry (the surface inscribes a circle of
    /// <see cref="BaseDiameterPx"/> via <see cref="CircularHitFilter"/>; the nudge follows the live base
    /// RectTransform), which is the alignment this type exists to guarantee -- restating either as its
    /// own constant would reintroduce the drift.
    ///
    /// The pixel values (128 base / 64 knob / 100 movement range at Medium) and the Fixed placement
    /// (centered 50% across and 20% above the safe-area bottom) are approved player-facing controls
    /// behavior; change them only as a deliberate product decision, not as part of a refactor.
    /// </summary>
    public static class JoystickGeometry
    {
        /// <summary>Base art diameter, and by derivation the Fixed activation surface diameter.</summary>
        public const float BaseDiameterPx = 128f;

        /// <summary>Knob art diameter.</summary>
        public const float KnobDiameterPx = 64f;

        /// <summary>Native OnScreenStick movement range at the Medium size bucket.</summary>
        public const float MovementRangePx = 100f;

        /// <summary>Fixed base center as a safe-viewport anchor fraction: 50% across.</summary>
        public const float FixedAnchorX = 0.5f;

        /// <summary>Fixed base center as a safe-viewport anchor fraction: 20% above the safe bottom.</summary>
        public const float FixedAnchorY = 0.2f;

        /// <summary>Top edge of the Dynamic activation region as a safe-viewport height fraction:
        /// the lower third.</summary>
        public const float DynamicRegionTopFraction = 1f / 3f;
    }
}
