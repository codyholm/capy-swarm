using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CapySwarm.UI
{
    /// <summary>
    /// Shared press/release/hover/focus feedback for a uGUI <see cref="Button"/> — scale-down on
    /// press, an overshoot-and-settle bounce on release, a light haptic tap, and hover/focus
    /// restyling via <see cref="GlowPanel"/>. Additive only: attaches beside an existing
    /// <see cref="Button"/> (never subclasses it, never touches <see cref="Button.onClick"/>), so a
    /// screen keeps its own click wiring untouched and only gains feel.
    ///
    /// Drives its own scale animation from <see cref="Update"/> using
    /// <see cref="Time.unscaledDeltaTime"/> (menus must keep animating while the game is paused, and
    /// this avoids a coroutine-per-press) instead of a tweening package. Every duration is resolved
    /// through <see cref="AnimationSettings.GetDuration"/> per press, so Reduced Motion collapses
    /// every step to an instant snap while still touching the pressed/hover style — motion is what's
    /// eliminated, not the visual feedback.
    /// </summary>
    [RequireComponent(typeof(Button))]
    [DisallowMultipleComponent]
    public sealed class AnimatedButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler, ISubmitHandler
    {
        [Header("Style")]
        [Tooltip("Optional — auto-found on this GameObject at Awake when left unset. A plain " +
            "image/label button with no GlowPanel still gets scale + haptics.")]
        [SerializeField] private GlowPanel _glowPanel;

        [Tooltip("Set true for buttons whose GlowPanel must not be touched by AnimatedButton's own " +
            "state restyling. Two cases: (1) an owner restyles that same button's GlowPanel itself " +
            "(e.g. BottomNavBar's tab panels, SkinCard's action button, ModeToggle's pills), or " +
            "(2) the button is authored with a non-default style family StyleFactory.ButtonStyle " +
            "doesn't know (e.g. the cyan btn_secondary buttons — ConfirmModal's Cancel, " +
            "TutorialOverlay's Prev/Next, SettingsModal's dev-menu row, SkinsShop's Back — " +
            "ButtonStyle only maps the gold btn_normal/hover/pressed/disabled family, so it would " +
            "otherwise stomp their authored style on the very next hover/press/enable). " +
            "AnimatedButton then drives scale and haptics only and never calls GlowPanel.ApplyStyle, " +
            "so it can't fight the authored style either way.")]
        [SerializeField] private bool _ownerStyled;

        [Header("Feel")]
        [SerializeField] private float _pressScale = 0.95f;
        [SerializeField] private float _pressDuration = 0.05f;
        [SerializeField] private float _releaseOvershootScale = 1.05f;
        [SerializeField] private float _releaseOvershootDuration = 0.09f;
        [SerializeField] private float _releaseSettleDuration = 0.06f;

        private enum ScalePhase
        {
            Idle,
            Press,
            Overshoot,
            Settle,
        }

        private Button _button;
        private Vector3 _baseScale;
        private float _currentMultiplier = 1f;
        private Graphic _raycastGraphic;
        private Vector4 _baseRaycastPadding;

        private ScalePhase _scalePhase = ScalePhase.Idle;
        private float _scaleElapsed;
        private float _scaleDuration;
        private float _scaleStartValue;
        private float _scaleEndValue;

        private bool _isPressed;
        private bool _isPointerOver;
        private bool _isSelected;
        private bool _wasInteractable = true;

        private bool IsInteractable => _button != null && _button.interactable;

        private void Awake()
        {
            _button = GetComponent<Button>();
            if (_glowPanel == null)
                _glowPanel = GetComponent<GlowPanel>();
            _baseScale = transform.localScale;
            CaptureRaycastPadding();
        }

        private void OnEnable()
        {
            _scalePhase = ScalePhase.Idle;
            _isPressed = false;
            _isPointerOver = false;
            _isSelected = false;
            ApplyScale(1f);

            _wasInteractable = IsInteractable;
            ApplyVisualState(_wasInteractable ? ButtonVisualState.Normal : ButtonVisualState.Disabled);
        }

        /// <summary>Resets scale/style/state instantly — a modal closing (or any owner disabling
        /// this GameObject) mid-press must never leave a button stuck shrunken or pressed-styled.</summary>
        private void OnDisable()
        {
            _scalePhase = ScalePhase.Idle;
            _isPressed = false;
            _isPointerOver = false;
            _isSelected = false;
            ApplyScale(1f);
            ApplyVisualState(ButtonVisualState.Normal);
        }

        /// <summary>Re-captures the base scale from the current <see cref="Transform.localScale"/> —
        /// call after an owner rescales this GameObject outside of AnimatedButton's own animation
        /// (e.g. a recycled carousel card reused at a different size). Assumes it is called while at
        /// rest (no press/release in flight); calling mid-animation would bake the in-flight offset
        /// in as the new base.</summary>
        public void RefreshBaseScale()
        {
            _scalePhase = ScalePhase.Idle;
            _currentMultiplier = 1f;
            _baseScale = transform.localScale;
            CaptureRaycastPadding();
        }

        private void Update()
        {
            TrackInteractableChanges();

            if (_scalePhase == ScalePhase.Idle)
                return;

            _scaleElapsed += Time.unscaledDeltaTime;
            float t = _scaleDuration > 0f ? Mathf.Clamp01(_scaleElapsed / _scaleDuration) : 1f;

            if (t >= 1f)
            {
                FinishTween();
            }
            else
            {
                float eased = Ease(_scalePhase, t);
                ApplyScale(Mathf.LerpUnclamped(_scaleStartValue, _scaleEndValue, eased));
            }
        }

        /// <summary>Polls <see cref="Button.interactable"/> once a frame (a cheap comparison, not an
        /// event uGUI's <see cref="Selectable"/> exposes) so a button disabled mid-press — by any
        /// owner, not just this component's own handlers — cancels cleanly to the disabled style
        /// instead of leaving a stale pressed/hover look behind.</summary>
        private void TrackInteractableChanges()
        {
            bool interactable = IsInteractable;
            if (interactable == _wasInteractable)
                return;
            _wasInteractable = interactable;

            if (!interactable)
            {
                // Clears pointer-over/selected too, not just pressed: OnPointerExit/OnDeselect both
                // early-return while !IsInteractable (same guard as every other handler here), so a
                // pointer that leaves — or a focus that moves on — WHILE this button is disabled would
                // otherwise never clear these flags. Left stale, they would make ResolveRestingVisualState
                // resolve back to Hover the instant this button re-enables, even though nothing is
                // actually still over/focusing it.
                _isPressed = false;
                _isPointerOver = false;
                _isSelected = false;
                _scalePhase = ScalePhase.Idle;
                ApplyScale(1f);
                ApplyVisualState(ButtonVisualState.Disabled);
            }
            else
            {
                ApplyVisualState(ResolveRestingVisualState());
            }
        }

        /// <summary>Left-button only: on editor/desktop, right/middle clicks still reach uGUI's
        /// pointer handlers (unlike Button.onClick, which uGUI itself already gates to left), so
        /// without this guard a right-click would scale/haptic/restyle a button it isn't clicking.</summary>
        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable || eventData.button != PointerEventData.InputButton.Left)
                return;
            _isPointerOver = true;
            BeginPress(autoRelease: false);
        }

        /// <summary>Left-button only — see <see cref="OnPointerDown"/>'s doc. Guards the matching
        /// release so a right/middle-button up (e.g. releasing a second held button mid left-press)
        /// can't end a press it didn't start.</summary>
        public void OnPointerUp(PointerEventData eventData)
        {
            if (!IsInteractable || eventData.button != PointerEventData.InputButton.Left)
                return;
            EndPress();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsInteractable)
                return;
            _isPointerOver = true;
            if (!_isPressed)
                ApplyVisualState(ButtonVisualState.Hover);
        }

        /// <summary>The no-stuck-state case: dragging off a held button cancels the press to Normal
        /// immediately rather than waiting for a PointerUp that may never target this object.</summary>
        public void OnPointerExit(PointerEventData eventData)
        {
            if (!IsInteractable)
                return;
            _isPointerOver = false;
            if (_isPressed)
                EndPress();
            else
                ApplyVisualState(ResolveRestingVisualState());
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!IsInteractable)
                return;
            _isSelected = true;
            if (!_isPressed)
                ApplyVisualState(ButtonVisualState.Hover);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            if (!IsInteractable)
                return;
            _isSelected = false;
            if (!_isPressed)
                ApplyVisualState(ResolveRestingVisualState());
        }

        /// <summary>Keyboard/gamepad activation — a full press-then-release pulse so Enter/Space/
        /// gamepad Submit feels identical to a touch tap, not just an instant restyle.</summary>
        public void OnSubmit(BaseEventData eventData)
        {
            if (!IsInteractable)
                return;
            BeginPress(autoRelease: true);
        }

        /// <param name="autoRelease">False for a real pointer hold (a later PointerUp/PointerExit
        /// ends it): the press scale parks and holds until that event arrives. True for a submit
        /// pulse with no real hold: the release chain starts on its own the moment the press tween
        /// finishes, so the pressed style is still visible for the press duration before it lets go.</param>
        private void BeginPress(bool autoRelease)
        {
            _isPressed = !autoRelease;
            HapticsHelper.Light();
            ApplyVisualState(ButtonVisualState.Pressed);
            StartScaleTween(ScalePhase.Press, _pressScale, AnimationSettings.GetDuration(_pressDuration));
        }

        private void EndPress()
        {
            if (!_isPressed)
                return;
            _isPressed = false;
            ApplyVisualState(ResolveRestingVisualState());

            // If the press tween already finished (a held press parks at press-scale with no active
            // phase), the release chain has to be kicked off here — Update has nothing left to drive
            // it. If the press tween is still in flight, the Press-complete branch below chains into
            // it automatically once _isPressed reads false.
            if (_scalePhase == ScalePhase.Idle)
                StartScaleTween(ScalePhase.Overshoot, _releaseOvershootScale, AnimationSettings.GetDuration(_releaseOvershootDuration));
        }

        private void StartScaleTween(ScalePhase phase, float targetMultiplier, float duration)
        {
            _scalePhase = phase;
            _scaleElapsed = 0f;
            _scaleDuration = duration;
            _scaleStartValue = _currentMultiplier;
            _scaleEndValue = targetMultiplier;

            if (duration <= 0f)
                FinishTween();
        }

        private void FinishTween()
        {
            ApplyScale(_scaleEndValue);

            switch (_scalePhase)
            {
                case ScalePhase.Press:
                    _scalePhase = ScalePhase.Idle;
                    if (!_isPressed)
                    {
                        ApplyVisualState(ResolveRestingVisualState());
                        StartScaleTween(ScalePhase.Overshoot, _releaseOvershootScale, AnimationSettings.GetDuration(_releaseOvershootDuration));
                    }
                    break;

                case ScalePhase.Overshoot:
                    _scalePhase = ScalePhase.Idle;
                    StartScaleTween(ScalePhase.Settle, 1f, AnimationSettings.GetDuration(_releaseSettleDuration));
                    break;

                case ScalePhase.Settle:
                    _scalePhase = ScalePhase.Idle;
                    break;
            }
        }

        private static float Ease(ScalePhase phase, float t)
        {
            switch (phase)
            {
                case ScalePhase.Overshoot:
                    return 1f - (1f - t) * (1f - t); // ease-out (quadratic).
                case ScalePhase.Settle:
                    return t < 0.5f ? 2f * t * t : 1f - ((-2f * t + 2f) * (-2f * t + 2f)) / 2f; // ease-in-out (quadratic).
                default:
                    return t; // Press has no named easing curve — linear.
            }
        }

        private void ApplyScale(float multiplier)
        {
            _currentMultiplier = multiplier;
            transform.localScale = _baseScale * multiplier;
            ApplyRaycastPadding(multiplier);
        }

        /// <summary>Captures the target graphic's authored padding at rest. Scaling the same
        /// RectTransform that uGUI raycasts would otherwise shrink its clickable area during a
        /// press, so each animated scale is paired with inverse padding below.</summary>
        private void CaptureRaycastPadding()
        {
            _raycastGraphic = _button != null ? _button.targetGraphic : null;
            if (_raycastGraphic != null)
                _baseRaycastPadding = _raycastGraphic.raycastPadding;
        }

        /// <summary>Keeps the target graphic's original padded edges fixed relative to its pivot
        /// while the visual RectTransform scales. Rect bounds already encode an arbitrary pivot,
        /// and authored positive or negative padding is preserved rather than replaced.</summary>
        private void ApplyRaycastPadding(float multiplier)
        {
            if (_raycastGraphic == null)
                return;

            float safeMultiplier = Mathf.Max(multiplier, 0.0001f);
            Rect rect = _raycastGraphic.rectTransform.rect;
            _raycastGraphic.raycastPadding = new Vector4(
                (rect.xMin + _baseRaycastPadding.x) / safeMultiplier - rect.xMin,
                (rect.yMin + _baseRaycastPadding.y) / safeMultiplier - rect.yMin,
                rect.xMax - (rect.xMax - _baseRaycastPadding.z) / safeMultiplier,
                rect.yMax - (rect.yMax - _baseRaycastPadding.w) / safeMultiplier);
        }

        private ButtonVisualState ResolveRestingVisualState()
        {
            if (!IsInteractable)
                return ButtonVisualState.Disabled;
            return _isPointerOver || _isSelected ? ButtonVisualState.Hover : ButtonVisualState.Normal;
        }

        private void ApplyVisualState(ButtonVisualState state)
        {
            if (_ownerStyled || _glowPanel == null)
                return;
            _glowPanel.ApplyStyle(StyleFactory.ButtonStyle(state));
        }
    }
}
