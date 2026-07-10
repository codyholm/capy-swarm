using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Converts positions from a top-down pixel authoring canvas into Unity-local coordinates.
    /// Arena builders use this only while generating prefabs; runtime coordinate mapping remains
    /// the responsibility of <see cref="Rendering.CoordinateMap"/>.
    /// </summary>
    internal static class AuthoredCoordinateConverter
    {
        /// <summary>Convert a +Y-down authored position into +Y-up Unity-local units.</summary>
        public static Vector3 PosToUnity(
            Vector2 authoredPosition,
            Vector2 authoredCenter,
            float pixelsPerUnit)
            => new Vector3(
                (authoredPosition.x - authoredCenter.x) / pixelsPerUnit,
                -(authoredPosition.y - authoredCenter.y) / pixelsPerUnit,
                0f);

        /// <summary>Calculate per-axis layout stretch without shrinking the authored layout.</summary>
        public static Vector2 ComputeStretch(
            Vector2 authoredHalfSize,
            float worldSizePx,
            float maxStretch)
            => new Vector2(
                Mathf.Clamp(worldSizePx / (authoredHalfSize.x * 2f), 1f, maxStretch),
                Mathf.Clamp(worldSizePx / (authoredHalfSize.y * 2f), 1f, maxStretch));

        /// <summary>Convert an authored position after stretching its offset from center.</summary>
        public static Vector3 PosToUnityStretched(
            Vector2 authoredPosition,
            Vector2 authoredCenter,
            Vector2 stretch,
            float pixelsPerUnit)
        {
            Vector2 offset = authoredPosition - authoredCenter;
            return new Vector3(
                (offset.x * stretch.x) / pixelsPerUnit,
                -(offset.y * stretch.y) / pixelsPerUnit,
                0f);
        }

        /// <summary>Push an obstacle outside the protected spawn radius when needed.</summary>
        public static Vector3 ApplySpawnSafety(
            Vector3 localUnits,
            float radiusPx,
            float minClearancePx,
            float pixelsPerUnit)
        {
            float distancePx = new Vector2(localUnits.x, localUnits.y).magnitude * pixelsPerUnit;
            float safeDistancePx = minClearancePx + radiusPx;
            if (distancePx >= safeDistancePx)
                return localUnits;

            Vector3 direction = distancePx > 0.001f
                ? new Vector3(localUnits.x, localUnits.y, 0f).normalized
                : Vector3.right;
            return direction * (safeDistancePx / pixelsPerUnit);
        }

        /// <summary>Convert a +Y-down authored offset into +Y-up Unity-local units.</summary>
        public static Vector3 OffsetToUnity(Vector2 offsetPx, float pixelsPerUnit)
            => new Vector3(offsetPx.x / pixelsPerUnit, -offsetPx.y / pixelsPerUnit, 0f);

        /// <summary>Preserve visual rotation across the authoring and Unity coordinate systems.</summary>
        public static float RotationToUnityDegrees(float radians)
            => -radians * Mathf.Rad2Deg;
    }
}
