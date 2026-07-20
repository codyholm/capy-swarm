using UnityEngine;

namespace CapySwarm.UI
{
    /// <summary>
    /// Applies <see cref="Screen.safeArea"/> insets to this RectTransform and re-applies whenever the
    /// safe area, screen size, or root Canvas scale factor changes.
    ///
    /// Math lives in <see cref="SafeAreaMath"/> (EditMode-testable); this component is just the
    /// MonoBehaviour lifecycle shell around it — capture this RectTransform's original offsets once
    /// (<see cref="CaptureBaseOffsets"/>), then re-derive offsetMin/offsetMax every time the safe area
    /// changes (polled cheaply in <see cref="Update"/> via a plain equality check — Unity has no
    /// portable safe-area-changed event to subscribe to instead).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("Capy Swarm/UI/Safe Area Fitter")]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rect;
        private Canvas _rootCanvas;
        private Vector2 _baseOffsetMin;
        private Vector2 _baseOffsetMax;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;
        private float _lastCanvasScaleFactor;
        private bool _initialized;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            _rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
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

        /// <summary>Snapshots this RectTransform's current offsetMin/offsetMax as the "un-inset"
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
            _lastCanvasScaleFactor = GetEffectiveCanvasScaleFactor();

            var insets = SafeAreaMath.ComputeInsets(
                _lastSafeArea, _lastScreenSize.x, _lastScreenSize.y, _lastCanvasScaleFactor);
            (Vector2 offsetMin, Vector2 offsetMax) = SafeAreaMath.ApplyInsets(_baseOffsetMin, _baseOffsetMax, insets);
            _rect.offsetMin = offsetMin;
            _rect.offsetMax = offsetMax;
        }

        private bool HasSafeAreaChanged()
        {
            return Screen.safeArea != _lastSafeArea
                || Screen.width != _lastScreenSize.x
                || Screen.height != _lastScreenSize.y
                || GetEffectiveCanvasScaleFactor() != _lastCanvasScaleFactor;
        }

        private float GetEffectiveCanvasScaleFactor()
        {
            float scaleFactor = _rootCanvas != null ? _rootCanvas.scaleFactor : 1f;
            return scaleFactor > 0f ? scaleFactor : 1f;
        }
    }
}
