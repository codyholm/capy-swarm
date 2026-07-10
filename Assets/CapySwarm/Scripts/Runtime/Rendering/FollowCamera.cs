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

        [Tooltip("Half the visible height in world UNITS at zoom=1 (= 1920px design height / 2 / 96 PPU).")]
        [SerializeField] private float _referenceOrthographicSize = 10f;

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
            if (_camera == null)
                return;

            ResponsiveZoomResult result = ResponsiveZoomMath.Compute(Screen.width, Screen.height);
            float visibleHeightFactor = result.VisibleHeight / ResponsiveZoomMath.DesignHeight;
            _camera.orthographicSize = _referenceOrthographicSize * visibleHeightFactor / result.Zoom;
        }
    }
}
