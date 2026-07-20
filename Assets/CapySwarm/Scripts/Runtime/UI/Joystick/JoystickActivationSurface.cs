using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;

namespace CapySwarm.UI
{
    /// <summary>
    /// Per-mode pointer ownership and routing for an invisible activation surface. Direction,
    /// clamping, and dead-zone behavior remain the wired <see cref="OnScreenStick"/>'s responsibility.
    /// A pointer down is accepted only while the facade is enabled and eligible, this mode is selected,
    /// and no pointer already owns the surface. Accepted events are forwarded to the native stick;
    /// drag and release remain exclusive to the owning pointer ID.
    ///
    /// The Fixed instance additionally carries a <see cref="CircularHitFilter"/> on the same
    /// GameObject -- Unity's raycaster consults it BEFORE dispatching <see cref="OnPointerDown"/> at
    /// all, so a press outside the circular base never reaches this class; no duplicate check needed
    /// here.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class JoystickActivationSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private VirtualJoystickMode _mode;
        [SerializeField] private TouchJoystick _touchJoystick;
        [SerializeField] private OnScreenStick _stick;

        private int? _ownerPointerId;
        private PointerEventData _cancellationEventData;

        internal bool HasOwner => _ownerPointerId.HasValue;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_touchJoystick == null || _stick == null || eventData == null)
                return;
            if (_ownerPointerId.HasValue)
                return;
            if (!_touchJoystick.isActiveAndEnabled || !_touchJoystick.IsEligible || _touchJoystick.Mode != _mode)
                return;

            _ownerPointerId = eventData.pointerId;
            _touchJoystick.NotifyAcquired(_mode, eventData);
            _stick.OnPointerDown(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_stick == null || eventData == null || _ownerPointerId != eventData.pointerId)
                return;

            _stick.OnDrag(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_stick == null || eventData == null || _ownerPointerId != eventData.pointerId)
                return;

            _ownerPointerId = null;
            _stick.OnPointerUp(eventData);
            _touchJoystick?.NotifyReleased(_mode);
        }

        /// <summary>
        /// Cancellation entry point used by <see cref="TouchJoystick"/> (eligibility loss, mode/size
        /// change mid-drag, application focus/pause loss, disable) -- forwards a pointer-up to the
        /// wired stick to double as cancellation. Reuses one lazily-created <see cref="PointerEventData"/>
        /// across every cancellation on this surface (rather than passing null) so this doesn't depend
        /// on <see cref="OnScreenStick.OnPointerUp"/> never dereferencing its argument, while still
        /// allocating at most once per surface for the lifetime of the component. No-op if this
        /// surface currently has no owner.
        /// </summary>
        internal void ForceRelease()
        {
            if (!_ownerPointerId.HasValue)
                return;

            _ownerPointerId = null;
            _cancellationEventData ??= new PointerEventData(EventSystem.current);
            _stick?.OnPointerUp(_cancellationEventData);
            _touchJoystick?.NotifyReleased(_mode);
        }
    }
}
