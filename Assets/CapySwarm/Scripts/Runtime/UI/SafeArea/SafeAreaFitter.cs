using UnityEngine;

namespace CapySwarm.UI
{
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("Capy Swarm/UI/Safe Area Fitter")]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rect;
        private Vector2 _baseOffsetMin;
        private Vector2 _baseOffsetMax;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;
        private bool _initialized;

        private void Awake()
        {
            _rect = (RectTransform)transform;
        }

        private void OnEnable()
        {
            CaptureBaseOffsets();
            Apply();
        }

        private void Update()
        {
            if (!_initialized || HasSafeAreaChanged())
                Apply();
        }

        /// <summary>Snapshots this RectTransform's CURRENT offsetMin/offsetMax as the "un-inset"
        /// base — call again explicitly if you deliberately re-author this panel's base padding at
        /// runtime and want the next <see cref="Apply"/> to build insets on top of the new base.</summary>
        public void CaptureBaseOffsets()
        {
            if (_rect == null)
                _rect = (RectTransform)transform;

            _baseOffsetMin = _rect.offsetMin;
            _baseOffsetMax = _rect.offsetMax;
            _initialized = true;
        }

        public void Apply()
        {
            if (_rect == null)
                _rect = (RectTransform)transform;
            if (!_initialized)
                CaptureBaseOffsets();

            _lastSafeArea = Screen.safeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);

            var insets = SafeAreaMath.ComputeInsets(_lastSafeArea, _lastScreenSize.x, _lastScreenSize.y);
            (Vector2 offsetMin, Vector2 offsetMax) = SafeAreaMath.ApplyInsets(_baseOffsetMin, _baseOffsetMax, insets);
            _rect.offsetMin = offsetMin;
            _rect.offsetMax = offsetMax;
        }

        private bool HasSafeAreaChanged()
        {
            return Screen.safeArea != _lastSafeArea
                || Screen.width != _lastScreenSize.x
                || Screen.height != _lastScreenSize.y;
        }
    }
}
