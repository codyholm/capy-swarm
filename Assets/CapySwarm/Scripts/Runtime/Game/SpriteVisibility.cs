using UnityEngine;

namespace CapySwarm.Game
{
    /// <summary>
    /// Shared renderer visibility for spawned world content (<see cref="HerdView"/> herds,
    /// <see cref="Pickup"/> bodies — anything composed of child SpriteRenderers).
    ///
    /// Hiding is a PRESENTATION concern only: it never touches simulation state, so a hidden object
    /// keeps its position, size, and timers and can be revealed later without being respawned. It is
    /// deliberately plain and instant in both directions.
    ///
    /// Spawn-in treatment — fade, spawn protection — is NOT part of this seam. Callers that want an
    /// object to *arrive* rather than merely become visible layer that on top; see
    /// <c>BotManager.ActivateBot</c>, which composes this with a fade and a protection window.
    /// Keeping the two separate is what lets content with no arrival animation (pickups) reuse the
    /// same visibility primitive without inheriting behaviour that does not apply to it.
    /// </summary>
    internal static class SpriteVisibility
    {
        /// <summary>Enables or disables every SpriteRenderer under <paramref name="root"/>,
        /// inactive children included.</summary>
        internal static void SetVisible(Component root, bool visible)
        {
            if (root == null)
                return;

            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
                renderer.enabled = visible;
        }
    }
}
