using UnityEngine;
using UnityEngine.EventSystems;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("Joystick Settings")]
        [SerializeField] private VirtualJoystickMode _mode = VirtualJoystickMode.Dynamic;
        [SerializeField] private float _deadZone = 0.1f;
        [SerializeField] private float _maxDistance = 100f;

        [Header("Node References")]
        [SerializeField] private RectTransform _background;
        [SerializeField] private RectTransform _knob;

        private RectTransform _area;
        private Vector2 _center;
        private Vector2 _backgroundDefaultPosition;
        private Vector2 _knobDefaultPosition;
        private bool _isPressed;
        private Vector2 _currentDirection;

        /// <summary>Current dead-zone-applied direction (Vector2.zero when released or within the dead zone).</summary>
        public Vector2 Direction => _currentDirection;

        /// <summary>True while a pointer/touch is actively driving the joystick.</summary>
        public bool IsActive => _isPressed;

        public VirtualJoystickMode Mode
        {
            get => _mode;
            set { _mode = value; ApplyVisibilityForMode(); }
        }

        private void Awake()
        {
            _area = transform as RectTransform;
            if (_background != null) _backgroundDefaultPosition = _background.localPosition;
            if (_knob != null) _knobDefaultPosition = _knob.localPosition;
            _center = GetBaseCenter();
            ApplyVisibilityForMode();
        }

        // ==================== EventSystem callbacks ====================

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_isPressed || _area == null)
                return;

            if (!TryScreenToLocal(eventData, out Vector2 localPoint))
                return;

            if (!VirtualJoystickMath.IsInsideBase(localPoint, GetBaseCenter(), GetBaseRadius(), _mode))
                return;

            _isPressed = true;

            if (_mode == VirtualJoystickMode.Dynamic || _mode == VirtualJoystickMode.Following)
            {
                if (_background != null)
                    _background.localPosition = localPoint;
            }

            _center = GetBaseCenter();
            ApplyVisibilityForMode();
            ApplySample(localPoint);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_isPressed)
                return;

            if (!TryScreenToLocal(eventData, out Vector2 localPoint))
                return;

            ApplySample(localPoint);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_isPressed)
                return;

            _isPressed = false;
            _currentDirection = Vector2.zero;

            if (_background != null) _background.localPosition = _backgroundDefaultPosition;
            if (_knob != null) _knob.localPosition = _knobDefaultPosition;

            _center = GetBaseCenter();
            ApplyVisibilityForMode();
        }

        // ==================== internals ====================

        private bool TryScreenToLocal(PointerEventData eventData, out Vector2 localPoint)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _area, eventData.position, eventData.pressEventCamera, out localPoint);
        }

        private void ApplySample(Vector2 localPoint)
        {
            var result = VirtualJoystickMath.ComputeUpdate(localPoint, _center, _maxDistance, _deadZone, _mode);

            if (_background != null && result.BaseDelta != Vector2.zero)
            {
                _background.localPosition += (Vector3)result.BaseDelta;
                _center = GetBaseCenter();
            }

            if (_knob != null)
                _knob.localPosition = _center + result.KnobOffset;

            _currentDirection = result.Direction;
        }

        private Vector2 GetBaseCenter() => _background != null ? (Vector2)_background.localPosition : Vector2.zero;

        private float GetBaseRadius()
        {
            if (_background == null)
                return _maxDistance;
            Rect rect = _background.rect;
            return Mathf.Max(rect.width, rect.height) * 0.5f;
        }

        /// <summary>Dynamic mode hides Background/Knob until the first touch; Fixed/Following stay visible.</summary>
        private void ApplyVisibilityForMode()
        {
            bool shouldHide = _mode == VirtualJoystickMode.Dynamic && !_isPressed;
            if (_background != null) _background.gameObject.SetActive(!shouldHide);
            if (_knob != null) _knob.gameObject.SetActive(!shouldHide);
        }
    }
}
