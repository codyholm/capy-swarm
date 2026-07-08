using UnityEngine;

namespace CapySwarm.UI
{
    public enum VirtualJoystickMode
    {
        /// <summary>The base stays at its authored position; a press outside the base circle is ignored.</summary>
        Fixed,
        /// <summary>The base is hidden until touched, then appears centered on the first touch.</summary>
        Dynamic,
        /// <summary>The base is always visible and "chases" the finger once dragged past MaxDistance.</summary>
        Following
    }

    /// <summary>Result of one joystick pointer sample (see <see cref="VirtualJoystickMath.ComputeUpdate"/>).</summary>
    public readonly struct VirtualJoystickUpdate
    {
        /// <summary>Dead-zone-applied direction, magnitude in [0,1]. Fed to InputOrchestrator.ExternalDirection.</summary>
        public readonly Vector2 Direction;

        /// <summary>Clamped offset from the base center — where the knob should be drawn (center + this).</summary>
        public readonly Vector2 KnobOffset;

        /// <summary>Following-mode "chase" overflow the base should be moved by this sample. Zero outside Following mode or within range.</summary>
        public readonly Vector2 BaseDelta;

        public VirtualJoystickUpdate(Vector2 direction, Vector2 knobOffset, Vector2 baseDelta)
        {
            Direction = direction;
            KnobOffset = knobOffset;
            BaseDelta = baseDelta;
        }
    }

    public static class VirtualJoystickMath
    {
        public static bool IsInsideBase(Vector2 localPoint, Vector2 baseCenter, float baseRadius, VirtualJoystickMode mode)
        {
            if (mode != VirtualJoystickMode.Fixed)
                return true;
            if (baseRadius <= 0f)
                return true;

            Vector2 diff = localPoint - baseCenter;
            return diff.sqrMagnitude <= baseRadius * baseRadius;
        }

        public static VirtualJoystickUpdate ComputeUpdate(Vector2 localPoint, Vector2 center, float maxDistance,
            float deadZone, VirtualJoystickMode mode)
        {
            Vector2 diff = localPoint - center;
            float distance = diff.magnitude;
            Vector2 baseDelta = Vector2.zero;

            // Following mode: move base when dragged beyond the clamp zone.
            if (mode == VirtualJoystickMode.Following && maxDistance > 0f && distance > maxDistance)
            {
                Vector2 clampedDiff = diff.normalized * maxDistance;
                baseDelta = diff - clampedDiff;
                diff = clampedDiff;
                distance = maxDistance;
            }

            // Clamp to max distance (also covers Fixed/Dynamic, and Following after the chase above).
            if (maxDistance > 0f && distance > maxDistance)
            {
                diff = diff.normalized * maxDistance;
                distance = maxDistance;
            }

            // Normalized input (-1..1 on each axis).
            Vector2 normalized = maxDistance > 0f ? diff / maxDistance : Vector2.zero;

            // Dead zone.
            Vector2 direction = normalized.magnitude < deadZone ? Vector2.zero : normalized;

            return new VirtualJoystickUpdate(direction, diff, baseDelta);
        }
    }
}
