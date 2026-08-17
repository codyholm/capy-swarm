using UnityEngine;
using CapySwarm.Game;

namespace CapySwarm.Rendering
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private float _smoothSpeed = 5f;
        [SerializeField] private bool _instantFollow;

        [Tooltip("Half the visible height in world UNITS at zoom=1: the authored framing baseline " +
            "(0.75 × the 1920px / 2 / 96 PPU design fit), tightened after playtest feedback that " +
            "sprites read too small at phone size.")]
        [SerializeField] private float _referenceOrthographicSize = ResponsiveZoomMath.ReferenceOrthographicSize;

        private Camera _camera;
        private Rect _arenaBounds = ArenaDefinition.DefaultWorldBoundsUnits;

        public Camera Camera => _camera;

        /// <summary>Sets the authored arena bounds used to keep the visible viewport on the arena.</summary>
        public void SetBounds(Rect bounds)
        {
            _arenaBounds = bounds.width > 0f && bounds.height > 0f
                ? bounds
                : ArenaDefinition.DefaultWorldBoundsUnits;
            ClampCurrentPosition();
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            ApplyResponsiveZoom();
        }

        /// <summary>Set the follow target (the player's hero body). Snaps to it immediately.</summary>
        public void SetTarget(Transform target)
        {
            _target = target;
            if (_target != null)
                SnapToTarget();
        }

        private void SnapToTarget()
        {
            Vector3 t = _target.position;
            if (_camera == null)
            {
                transform.position = new Vector3(t.x, t.y, transform.position.z);
                return;
            }

            Vector2 clamped = ClampCenterToBounds(
                _arenaBounds,
                new Vector2(t.x, t.y),
                _camera.orthographicSize,
                _camera.aspect);
            transform.position = new Vector3(clamped.x, clamped.y, transform.position.z);
        }

        private void LateUpdate()
        {
            ApplyResponsiveZoom();

            if (_target == null)
                return;

            Vector3 target = _target.position;
            Vector3 current = transform.position;

            if (_instantFollow)
            {
                Vector2 clamped = ClampCenterToBounds(
                    _arenaBounds,
                    new Vector2(target.x, target.y),
                    _camera.orthographicSize,
                    _camera.aspect);
                transform.position = new Vector3(clamped.x, clamped.y, current.z);
                return;
            }

            float t = Mathf.Clamp01(_smoothSpeed * Time.deltaTime);
            Vector3 lerped = Vector3.Lerp(current, new Vector3(target.x, target.y, current.z), t);
            Vector2 clampedLerped = ClampCenterToBounds(
                _arenaBounds,
                new Vector2(lerped.x, lerped.y),
                _camera.orthographicSize,
                _camera.aspect);
            transform.position = new Vector3(clampedLerped.x, clampedLerped.y, current.z);
        }

        private void ApplyResponsiveZoom()
        {
            ApplyResponsiveZoom(Screen.width, Screen.height);
        }

        /// <summary>
        /// Capture seam: applies the responsive zoom for an EXPLICIT viewport size instead of the live
        /// <c>Screen</c>, letting the demo capture path frame a shot at the design-res mobile viewport
        /// rather than batchmode's small landscape game-view Screen. The next <see cref="LateUpdate"/>
        /// re-applies the Screen-derived zoom; capture callers that render synchronously should use
        /// <see cref="PrepareCaptureViewport"/>/<see cref="RestoreProductionViewport"/> instead.
        /// </summary>
        public void ApplyResponsiveZoom(float screenWidth, float screenHeight)
        {
            if (_camera == null)
                return;

            ResponsiveZoomResult result = ResponsiveZoomMath.Compute(screenWidth, screenHeight);
            float visibleHeightFactor = result.VisibleHeight / ResponsiveZoomMath.DesignHeight;
            _camera.orthographicSize = _referenceOrthographicSize * visibleHeightFactor / result.Zoom;
        }

        /// <summary>
        /// Prepares this camera for an explicit capture viewport. The capture aspect must be applied
        /// before clamping so the visible portrait rectangle stays inside the arena.
        /// </summary>
        public void PrepareCaptureViewport(float screenWidth, float screenHeight)
        {
            if (_camera == null)
                return;

            if (screenWidth > 0f && screenHeight > 0f)
                _camera.aspect = screenWidth / screenHeight;
            ApplyResponsiveZoom(screenWidth, screenHeight);
            ClampCurrentPosition();
        }

        /// <summary>Restores the production Screen-derived framing after an explicit capture.</summary>
        public void RestoreProductionViewport()
        {
            if (_camera == null)
                return;

            _camera.ResetAspect();
            ApplyResponsiveZoom();
            ClampCurrentPosition();
        }

        internal static Vector2 ClampCenterToBounds(
            Rect bounds,
            Vector2 desiredCenter,
            float orthographicSize,
            float aspect)
        {
            if (float.IsNaN(orthographicSize) || float.IsInfinity(orthographicSize) || orthographicSize < 0f ||
                float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect < 0f)
                return bounds.center;

            float halfHeight = orthographicSize;
            float halfWidth = orthographicSize * aspect;
            float x = ClampAxis(desiredCenter.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth, bounds.center.x);
            float y = ClampAxis(desiredCenter.y, bounds.yMin + halfHeight, bounds.yMax - halfHeight, bounds.center.y);
            return new Vector2(x, y);
        }

        private static float ClampAxis(float value, float min, float max, float fallback)
        {
            return min <= max ? Mathf.Clamp(value, min, max) : fallback;
        }

        private void ClampCurrentPosition()
        {
            if (_camera == null)
                return;

            Vector2 clamped = ClampCenterToBounds(
                _arenaBounds,
                transform.position,
                _camera.orthographicSize,
                _camera.aspect);
            transform.position = new Vector3(clamped.x, clamped.y, transform.position.z);
        }
    }
}
