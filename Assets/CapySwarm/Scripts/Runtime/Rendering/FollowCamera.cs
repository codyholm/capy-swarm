using UnityEngine;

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

        public Camera Camera => _camera;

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
            transform.position = new Vector3(t.x, t.y, transform.position.z);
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
                transform.position = new Vector3(target.x, target.y, current.z);
                return;
            }

            float t = Mathf.Clamp01(_smoothSpeed * Time.deltaTime);
            Vector3 lerped = Vector3.Lerp(current, new Vector3(target.x, target.y, current.z), t);
            transform.position = new Vector3(lerped.x, lerped.y, current.z);
        }

        private void ApplyResponsiveZoom()
        {
            ApplyResponsiveZoom(Screen.width, Screen.height);
        }

        /// <summary>
        /// Capture seam: applies the responsive zoom for an EXPLICIT viewport size instead of the live
        /// <c>Screen</c>, letting the demo capture path frame a shot at the design-res mobile viewport
        /// rather than batchmode's small landscape game-view Screen. The next <see cref="LateUpdate"/>
        /// re-applies the Screen-derived zoom, so callers need no restore step.
        /// </summary>
        public void ApplyResponsiveZoom(float screenWidth, float screenHeight)
        {
            if (_camera == null)
                return;

            ResponsiveZoomResult result = ResponsiveZoomMath.Compute(screenWidth, screenHeight);
            float visibleHeightFactor = result.VisibleHeight / ResponsiveZoomMath.DesignHeight;
            _camera.orthographicSize = _referenceOrthographicSize * visibleHeightFactor / result.Zoom;
        }
    }
}
