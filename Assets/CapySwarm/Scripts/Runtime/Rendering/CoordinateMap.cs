using UnityEngine;

namespace CapySwarm.Rendering
{
    /// <summary>
    /// The single, parameterized affine map between VIEW UNITS (centered, +Y up) and GAMEPLAY PIXELS
    /// (corner-origin, +Y down) — consolidates the identical formula that <see cref="Game.ArenaLoader"/>,
    /// <see cref="Game.HerdView"/>, <see cref="Game.Orchestrators.GameContext"/>,
    /// <see cref="Game.PickupPool"/>, and <see cref="Game.Orchestrators.AbilitiesOrchestrator"/> each
    /// implemented separately before this class existed. The duplication ran five deep, not the three
    /// it first appeared to be — PickupPool and AbilitiesOrchestrator each carried their own copy too
    /// (both PxToUnits-only, Vector3-returning variants) — and all five now delegate here.
    ///
    /// <c>boundsUnits</c> is caller-supplied rather than a field here because the call sites read it
    /// from DIFFERENT transform spaces:
    ///   • ArenaLoader converts arena-root-LOCAL space (<c>Transform.InverseTransformPoint</c>) — it
    ///     reads prefab geometry before/without regard to where the root ends up parented.
    ///   • HerdView/GameContext/PickupPool/AbilitiesOrchestrator all convert WORLD space — they read
    ///     live Transform positions (or a context's stored WORLD bounds) after the arena has been
    ///     parented under the Game scene's "World" mount.
    ///
    /// These two conversions are ONLY equivalent (i.e. it's safe to treat root-local and world
    /// positions as interchangeable inputs to the SAME affine map) while both the World mount and the
    /// loaded arena root sit at WORLD-IDENTITY (position zero, rotation identity, scale one) — see
    /// <c>GameSceneTests.WorldMount_IsAtWorldIdentity</c> /
    /// <c>GameSceneTests.ArenaRoot_AfterLoadAndParenting_IsAtWorldIdentity</c>, which remain the
    /// regression guard for that invariant. This class does NOT relax or hide that invariant — it only
    /// removes the (quintuplicated) arithmetic; the identity requirement is still enforced by those
    /// tests and must be kept green by every future arena (never "fix" a failure there by loosening the
    /// guard — escalate instead).
    /// </summary>
    public static class CoordinateMap
    {
        /// <summary>View units (centered, +Y up) → gameplay pixels (corner-origin, +Y down).</summary>
        public static Vector2 UnitsToPx(Vector2 units, Rect boundsUnits, float pixelsPerUnit)
            => new Vector2(
                (units.x - boundsUnits.xMin) * pixelsPerUnit,
                (boundsUnits.yMax - units.y) * pixelsPerUnit);

        /// <summary>Gameplay pixels (corner-origin, +Y down) → view units (centered, +Y up).</summary>
        public static Vector2 PxToUnits(Vector2 px, Rect boundsUnits, float pixelsPerUnit)
            => new Vector2(
                px.x / pixelsPerUnit + boundsUnits.xMin,
                boundsUnits.yMax - px.y / pixelsPerUnit);
    }
}
