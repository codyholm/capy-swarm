using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using CapySwarm.Game;
using CapySwarm.Services;

namespace CapySwarm.UI
{
    /// <summary>
    /// The joystick facade <see cref="GameController"/> polls. Two native Unity Input System
    /// <see cref="OnScreenStick"/> instances (Fixed:
    /// <see cref="OnScreenStick.Behaviour.RelativePositionWithStaticOrigin"/>; Dynamic:
    /// <see cref="OnScreenStick.Behaviour.ExactPositionWithDynamicOrigin"/>) are the sole movement
    /// authority behind a narrow Capy-owned integration layer. This class computes no
    /// direction/clamp/dead-zone math of its own -- <see cref="Direction"/> only reads the active
    /// stick's already-processed, bounded analog control value.
    ///
    /// Owns: applying persisted mode/size (same <see cref="GlobalState"/> + <c>SettingsChanged</c>
    /// pattern the old component used), visibility (CanvasGroup alphas on the two mode roots),
    /// eligibility (<see cref="SetGameplayActive"/>, driven event-wise from <see cref="GameController"/>
    /// because <c>Time.timeScale = 0</c> during pause means <c>FixedUpdate</c> cannot poll it),
    /// interaction cancellation, the Dynamic edge nudge (<see cref="JoystickNudgeMath"/>),
    /// <see cref="OnApplicationFocus"/>/<see cref="OnApplicationPause"/>/<see cref="OnDisable"/>
    /// cancellation, and destroying the stock <c>DynamicOriginClickable</c> auto-child (its circular
    /// hit area is not wanted -- <see cref="JoystickActivationSurface"/> owns activation instead).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TouchJoystick : MonoBehaviour
    {
        [Header("Safe viewport (nudge bounds)")]
        [SerializeField] private RectTransform _safeRegion;

        [Header("Fixed mode")]
        [SerializeField] private JoystickActivationSurface _fixedSurface;
        [SerializeField] private CanvasGroup _fixedCanvasGroup;
        [SerializeField] private RectTransform _fixedBase;
        [SerializeField] private RectTransform _fixedKnob;
        [SerializeField] private OnScreenStick _fixedStick;

        [Header("Dynamic mode")]
        [SerializeField] private JoystickActivationSurface _dynamicSurface;
        [SerializeField] private RectTransform _dynamicVisualRoot;
        [SerializeField] private CanvasGroup _dynamicCanvasGroup;
        [SerializeField] private RectTransform _dynamicBase;
        [SerializeField] private RectTransform _dynamicKnob;
        [SerializeField] private OnScreenStick _dynamicStick;

        private VirtualJoystickMode _mode = VirtualJoystickMode.Dynamic;
        private bool _dynamicOriginClickableRemoved;

        private InputControl _fixedControlSourceCache;
        private InputControl<Vector2> _fixedControlCache;
        private InputControl _dynamicControlSourceCache;
        private InputControl<Vector2> _dynamicControlCache;

        // Reused across Dynamic acquisitions to avoid allocating a corner array per press.
        private readonly Vector3[] _safeRegionCornersScratch = new Vector3[4];

        // Lets InputOrchestratorWiringTests isolate GameController's FixedUpdate forwarding.
        private bool? _testOverrideActive;
        private Vector2 _testOverrideDirection;

        /// <summary>True while an owning pointer is currently held on the selected mode's surface.</summary>
        public bool IsActive
        {
            get
            {
                if (_testOverrideActive.HasValue)
                    return _testOverrideActive.Value;

                JoystickActivationSurface surface = _mode == VirtualJoystickMode.Fixed ? _fixedSurface : _dynamicSurface;
                return surface != null && surface.HasOwner;
            }
        }

        /// <summary>View-space (+Y up), native-processed bounded analog vector. Reads only the active
        /// stick's already-computed <see cref="OnScreenControl.control"/> value -- zero when the
        /// control is missing/disabled, never a synthesized fallback. Its magnitude is preserved for
        /// player movement; callers that need a gameplay heading normalize separately.
        ///
        /// This is gated on <see cref="IsActive"/> first. Unity's own
        /// <see cref="OnScreenControl.SendValueToControl{TValue}"/> (called by
        /// <see cref="OnScreenStick"/>'s <c>EndInteraction</c> on release/cancellation) writes through
        /// <c>InputSystem.QueueEvent</c>, not <c>InputState.Change</c> -- the package's own source
        /// literally flags this "FIXME: this gives us a one-frame lag" ahead of the write we depend on
        /// for zeroing. A synchronous cancellation (e.g. <see cref="SetGameplayActive"/> during pause)
        /// therefore can't guarantee the underlying control has actually reached zero by the time this
        /// getter is read the same frame. <see cref="IsActive"/> is a plain, synchronous C# ownership
        /// check with no such lag, so gating on it makes Direction trustworthy the instant ownership
        /// ends -- the exact invariant <c>InputOrchestrator</c> already applies at its own boundary
        /// (ExternalDirection is only read when ExternalActive is true). This is a declaration that the
        /// control's value is only meaningful during an owning interaction, not a synthesized fallback:
        /// it computes nothing, it only refuses to trust a value with no live owner behind it.
        /// </summary>
        public Vector2 Direction
        {
            get
            {
                if (_testOverrideActive.HasValue)
                    return _testOverrideDirection;

                if (!IsActive)
                    return Vector2.zero;

                if (_mode == VirtualJoystickMode.Fixed)
                {
                    InputControl source = _fixedStick != null ? _fixedStick.control : null;
                    if (!object.ReferenceEquals(source, _fixedControlSourceCache))
                    {
                        _fixedControlSourceCache = source;
                        _fixedControlCache = source as InputControl<Vector2>;
                    }
                    return _fixedControlCache != null ? _fixedControlCache.ReadValue() : Vector2.zero;
                }

                InputControl dynamicSource = _dynamicStick != null ? _dynamicStick.control : null;
                if (!object.ReferenceEquals(dynamicSource, _dynamicControlSourceCache))
                {
                    _dynamicControlSourceCache = dynamicSource;
                    _dynamicControlCache = dynamicSource as InputControl<Vector2>;
                }
                return _dynamicControlCache != null ? _dynamicControlCache.ReadValue() : Vector2.zero;
            }
        }

        internal VirtualJoystickMode Mode => _mode;
        internal bool IsEligible { get; private set; }

        private void Awake()
        {
            ApplySettingsFromGlobalState();
            if (GlobalState.Instance != null)
                GlobalState.Instance.SettingsChanged += OnSettingsChanged;
        }

        private void OnDestroy()
        {
            if (GlobalState.Instance != null)
                GlobalState.Instance.SettingsChanged -= OnSettingsChanged;
        }

        private void OnDisable()
        {
            CancelActiveInteraction();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                CancelActiveInteraction();
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused)
                CancelActiveInteraction();
        }

        private void Update()
        {
            // The Dynamic stick's stock circular "DynamicOriginClickable" child is not wanted because
            // JoystickActivationSurface owns
            // activation instead. All Start calls of a frame precede its first Update, so the child
            // deterministically exists by the time this runs; the found-flag makes the lookup run once.
            if (_dynamicOriginClickableRemoved || _dynamicStick == null)
                return;

            Transform clickable = _dynamicStick.transform.Find("DynamicOriginClickable");
            if (clickable != null)
            {
                if (Application.isPlaying) Destroy(clickable.gameObject);
                else DestroyImmediate(clickable.gameObject);
            }

            _dynamicOriginClickableRemoved = true;
        }

        private void OnSettingsChanged()
        {
            ApplySettingsFromGlobalState();
        }

        private void ApplySettingsFromGlobalState()
        {
            float size = 1f;
            VirtualJoystickMode mode = VirtualJoystickMode.Dynamic;
            if (GlobalState.Instance != null)
            {
                size = GlobalState.Instance.State.JoystickSize;
                mode = (VirtualJoystickMode)GlobalState.Instance.State.JoystickMode;
            }

            ApplyModeAndSize(mode, size);
        }

        /// <summary>Mode or size changes cancel any active interaction before applying, so a fresh
        /// press is required afterward.</summary>
        private void ApplyModeAndSize(VirtualJoystickMode mode, float sizeScale)
        {
            CancelActiveInteraction();

            _mode = mode;

            // Movement range and visual bounds scale together with the selected joystick size.
            ApplyScale(_fixedBase, sizeScale);
            ApplyScale(_fixedKnob, sizeScale);
            ApplyScale(_fixedSurface != null ? (RectTransform)_fixedSurface.transform : null, sizeScale);
            if (_fixedStick != null) _fixedStick.movementRange = JoystickGeometry.MovementRangePx * sizeScale;

            ApplyScale(_dynamicBase, sizeScale);
            ApplyScale(_dynamicKnob, sizeScale);
            // Size changes affect the art and movement range, not the activation region.
            if (_dynamicStick != null) _dynamicStick.movementRange = JoystickGeometry.MovementRangePx * sizeScale;

            ApplyIdleVisibility();
        }

        private void ApplyIdleVisibility()
        {
            // FixedSurface is a child of FixedRoot, so gating only alpha would leave it raycast-active
            // while hidden. With FixedRoot drawn
            // after (on top of) DynamicSurface in sibling order, an invisible Fixed circle inside
            // the lower third silently ate Dynamic presses landing there (CircularHitFilter passes,
            // JoystickActivationSurface rejects on mode, uGUI never re-dispatches to the surface
            // underneath). blocksRaycasts/interactable must mirror alpha exactly.
            bool fixedVisible = IsEligible && _mode == VirtualJoystickMode.Fixed;
            if (_fixedCanvasGroup != null)
            {
                _fixedCanvasGroup.alpha = fixedVisible ? 1f : 0f;
                _fixedCanvasGroup.blocksRaycasts = fixedVisible;
                _fixedCanvasGroup.interactable = fixedVisible;
            }
            // Dynamic art stays hidden until a press regardless of eligibility or mode. This must be
            // actively enforced here, not merely assumed
            // from the builder's authored initial alpha=0 plus NotifyReleased's reset. Every call site
            // of ApplyIdleVisibility runs either right after CancelActiveInteraction or in a state
            // where no interaction can be live, so the Dynamic art is definitionally idle at this
            // point -- unconditional is safe. Its raycast flags are untouched (left authored false):
            // DynamicSurface, a separate sibling, owns Dynamic's activation raycasting, never this
            // CanvasGroup.
            if (_dynamicCanvasGroup != null)
                _dynamicCanvasGroup.alpha = 0f;
        }

        private static void ApplyScale(RectTransform rectTransform, float scale)
        {
            if (rectTransform != null)
                rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>
        /// Event-driven eligibility gate. <see cref="GameController"/> calls
        /// this through round bootstrap and pause ownership: gated or paused play is inactive,
        /// immediate or resumed live play is active, and an ended round is inactive.
        /// Going ineligible cancels any active interaction and hides both modes' art; becoming
        /// eligible restores only the selected mode's idle visibility (Fixed visible, Dynamic hidden
        /// until pressed). A resumed round never re-acquires a held finger -- ownership was cleared,
        /// so a fresh eligible pointer-down is required.
        /// </summary>
        public void SetGameplayActive(bool active)
        {
            if (IsEligible == active)
                return;

            IsEligible = active;

            if (!active)
                CancelActiveInteraction();

            ApplyIdleVisibility();
        }

        private void CancelActiveInteraction()
        {
            _fixedSurface?.ForceRelease();
            _dynamicSurface?.ForceRelease();
        }

        /// <summary>Called by the owning <see cref="JoystickActivationSurface"/> the moment a press is
        /// accepted -- Dynamic keeps the native stick's coordinate parent fixed at its authored origin,
        /// then places both pieces of art at the real press plus the one-time edge nudge. Fixed needs no
        /// per-press visual change because it is already visible whenever eligible.</summary>
        internal void NotifyAcquired(VirtualJoystickMode mode, PointerEventData eventData)
        {
            if (mode != VirtualJoystickMode.Dynamic)
                return;
            if (_dynamicVisualRoot == null || _dynamicBase == null)
                return;

            _dynamicVisualRoot.anchoredPosition = Vector2.zero;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _dynamicVisualRoot, eventData.position, eventData.pressEventCamera, out Vector2 pressLocal);

            Vector2 nudge = Vector2.zero;
            if (_safeRegion != null)
            {
                Rect safeRect = ComputeSafeRectInDynamicLocalSpace(eventData.pressEventCamera);
                nudge = JoystickNudgeMath.ComputeNudge(pressLocal, _dynamicBase.rect.width * 0.5f * _dynamicBase.localScale.x, safeRect);
            }
            _dynamicBase.anchoredPosition = pressLocal + nudge;
            if (_dynamicKnob != null)
                _dynamicKnob.anchoredPosition = nudge;

            if (_dynamicCanvasGroup != null)
                _dynamicCanvasGroup.alpha = 1f;
        }

        /// <summary>Called by either <see cref="JoystickActivationSurface"/> on release (real
        /// pointer-up or a forced cancellation) -- Dynamic resets its art to hidden/neutral; Fixed's
        /// idle visibility never changes on release (it recenters, but stays visible while eligible).</summary>
        internal void NotifyReleased(VirtualJoystickMode mode)
        {
            if (mode != VirtualJoystickMode.Dynamic)
                return;

            if (_dynamicCanvasGroup != null) _dynamicCanvasGroup.alpha = 0f;
            if (_dynamicVisualRoot != null) _dynamicVisualRoot.anchoredPosition = Vector2.zero;
            if (_dynamicKnob != null) _dynamicKnob.anchoredPosition = Vector2.zero;
        }

        /// <summary>Converts <see cref="_safeRegion"/>'s current world rect into
        /// <see cref="_dynamicVisualRoot"/>'s local space -- the same reference frame
        /// <see cref="OnScreenStick"/>'s own dynamic-origin math resolves internally (its parent's
        /// RectTransform), so the nudge's safe rect lines up with where the base/knob are actually
        /// drawn.</summary>
        private Rect ComputeSafeRectInDynamicLocalSpace(Camera eventCamera)
        {
            _safeRegion.GetWorldCorners(_safeRegionCornersScratch); // [0]=bottom-left, [2]=top-right.

            Vector2 min = ScreenToDynamicLocal(RectTransformUtility.WorldToScreenPoint(eventCamera, _safeRegionCornersScratch[0]), eventCamera);
            Vector2 max = ScreenToDynamicLocal(RectTransformUtility.WorldToScreenPoint(eventCamera, _safeRegionCornersScratch[2]), eventCamera);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private Vector2 ScreenToDynamicLocal(Vector2 screenPoint, Camera eventCamera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_dynamicVisualRoot, screenPoint, eventCamera, out Vector2 local);
            return local;
        }

        /// <summary>Test-only seam that forces <see cref="IsActive"/>/
        /// <see cref="Direction"/> to the given values, bypassing the real routed-input path entirely
        /// -- covers <see cref="GameController.FixedUpdate"/>'s copy-glue in isolation from the routed
        /// PlayMode acceptance suite (which proves the full real path).</summary>
        internal void SetPressedStateForTests(bool pressed, Vector2 direction)
        {
            _testOverrideActive = pressed;
            _testOverrideDirection = direction;
        }
    }
}
