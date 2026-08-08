using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Rendering;
using CapySwarm.Services;
using CapySwarm.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Routed joystick coverage from a simulated pointer or touch device through
    /// <see cref="InputSystemUIInputModule"/> -&gt;
    /// <see cref="JoystickActivationSurface"/> -&gt;
    /// <see cref="UnityEngine.InputSystem.OnScreen.OnScreenStick"/> -&gt; <see cref="GameController"/>
    /// -&gt; <see cref="CapySwarm.Game.Orchestrators.InputOrchestrator"/> -&gt; real herd movement, with no
    /// reflection-set joystick state anywhere in this file. Models setup/teardown on
    /// <see cref="ArenaSelectPlayModeTests"/> (simulated Mouse, AllDeviceInputAlwaysGoesToGameView,
    /// IgnoreFocus, temp save dir) and the Game-scene load/unload convention
    /// <see cref="InputOrchestratorWiringTests"/> already established for this exact scene (Additive
    /// load, explicit unload by path -- Game.unity is never the sole loaded scene here, so the
    /// ArenaSelect precedent's scratch-scene dance is unnecessary).
    ///
    /// Every press/drag point is computed from the LOADED SCENE's real RectTransforms via
    /// <see cref="LocalToScreenPoint"/> -- never a hardcoded pixel, and never by adding a raw pixel
    /// delta to an already-converted screen point either (a Screen-Space-Overlay canvas's local-to-
    /// screen scale factor depends on the actual Game View resolution at test-run time, which this
    /// suite doesn't control). Every drag step tracks its position as a LOCAL offset from a reference
    /// rect and converts to a screen point only at the moment it's queued -- see the
    /// <c>*Local</c> pointer-simulation helpers -- so Direction-magnitude assertions below hold
    /// regardless of the real screen size.
    /// </summary>
    [TestFixture]
    public sealed class JoystickRoutedInputTests
    {
        private const string GameScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        // Bounded wait window for uGUI Button.onClick delivery (see WaitUntilOrFail's doc comment) --
        // generous relative to the single-frame race it exists to absorb.
        private const int ClickDeliveryMaxFrames = 10;

        // Bounded wait window for a target to become raycast-topmost (see
        // WaitUntilRaycastTopmostOrFail's doc comment) -- generous for layout/intro-animation settling
        // in the first frames after a scene load, at unthrottled batchmode frame speed.
        private const int RaycastSettleMaxFrames = 60;

        private Mouse _mouse;
        private Mouse _previousMouse;
        private Touchscreen _touchscreen;
        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _previousBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _previousEditorInputBehaviorInPlayMode;
        private string _tempDir;
        private GameObject _globalStateGo;

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            _previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            _previousEditorInputBehaviorInPlayMode = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;

            _previousMouse = Mouse.current;
            _mouse = InputSystem.AddDevice<Mouse>();
            _mouse.MakeCurrent();
            _touchscreen = InputSystem.AddDevice<Touchscreen>();

            // A foreign Pointer left behind
            // by an earlier fixture in the same batchmode run -- a held button, a stale position, an
            // extra Mouse/Touchscreen never removed -- can influence InputSystemUIInputModule's own
            // pointer bookkeeping for OUR presses even though it isn't OUR device. Reset every Pointer
            // that isn't the one we just created, explicitly neutralize our own Mouse too (belt-and-
            // suspenders over AddDevice's already-default state), and settle one frame before any test
            // body queues its first real event.
            foreach (InputDevice device in InputSystem.devices)
            {
                if (device is UnityEngine.InputSystem.Pointer pointer && pointer != _mouse && pointer != _touchscreen)
                    InputSystem.ResetDevice(pointer);
            }
            InputSystem.QueueStateEvent(_mouse, new MouseState());

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_joystick_routed_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            // GameController.SetPaused(true) sets Time.timeScale = 0. Any test in
            // this fixture that ends paused (happy path or, worse, a failure path that throws between
            // pausing and unpausing) would otherwise leak timeScale = 0 into every later test in the
            // whole gate run -- the NEXT fixture that loads a scene and waits on WaitForFixedUpdate
            // then hangs forever, since FixedUpdate's accumulator never advances at timeScale = 0.
            // Restored first, unconditionally, before anything else in this teardown.
            Time.timeScale = 1f;

            if (_mouse != null && _mouse.added)
            {
                InputSystem.ResetDevice(_mouse);
                InputSystem.RemoveDevice(_mouse);
            }
            if (_previousMouse != null && _previousMouse.added)
                _previousMouse.MakeCurrent();
            _mouse = null;
            _previousMouse = null;

            if (_touchscreen != null && _touchscreen.added)
            {
                InputSystem.ResetDevice(_touchscreen);
                InputSystem.RemoveDevice(_touchscreen);
            }
            _touchscreen = null;

            if (_keyboard != null && _keyboard.added)
            {
                InputSystem.ResetDevice(_keyboard);
                InputSystem.RemoveDevice(_keyboard);
            }
            _keyboard = null;

            InputSystem.settings.backgroundBehavior = _previousBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _previousEditorInputBehaviorInPlayMode;

            Scene gameScene = SceneManager.GetSceneByPath(GameScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);

            if (_globalStateGo != null) UnityEngine.Object.Destroy(_globalStateGo);
            if (GlobalState.Instance != null) UnityEngine.Object.Destroy(GlobalState.Instance.gameObject);
            yield return null;
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }

        // ==================== scene load ====================

        /// <summary>
        /// Creates a live <see cref="GlobalState"/> BEFORE loading Game.unity (so
        /// <see cref="TouchJoystick.Awake"/> finds a non-null <see cref="GlobalState.Instance"/> and
        /// subscribes to <see cref="GlobalState.SettingsChanged"/> -- a GlobalState created AFTER the
        /// scene loads would never be heard by a joystick that already finished its own Awake), sets
        /// the persisted mode/size directly on its state (mirrors the EditMode
        /// <c>CreateGlobalStateWithJoystickSettings</c> convention -- not through the setters, which
        /// would fire a premature save/SettingsChanged before anything exists to hear it), then loads
        /// the scene Additively and waits one frame for GameController.Start()/StartRound() to run.
        /// </summary>
        private IEnumerator LoadGame(VirtualJoystickMode mode = VirtualJoystickMode.Dynamic, float size = 1f)
        {
            _globalStateGo = new GameObject("JoystickRoutedInputTests_GlobalState");
            var globalState = _globalStateGo.AddComponent<GlobalState>();
            _ = globalState.State; // force EnsureInitialized (see GlobalState.State's own doc comment).
            globalState.State.JoystickMode = (int)mode;
            globalState.State.JoystickSize = size;
            // Keep these input tests on the immediate-play route. The one onboarding routing case
            // presents the panel manually, which must remain separate from automatic gate ownership.
            globalState.State.HasSeenInGameOnboarding = true;

            var load = SceneManager.LoadSceneAsync(GameScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {GameScenePath}");
            yield return load;
            yield return null; // let GameController.Start() run (StartRound bootstraps the round + arms the joystick).

            Assert.IsNotNull(EventSystem.current?.currentInputModule as InputSystemUIInputModule,
                "Game.unity must drive uGUI through an active InputSystemUIInputModule.");
        }

        private static GameController FindGameController()
        {
            var controller = UnityEngine.Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(controller, "the loaded Game scene must contain a GameController.");
            return controller;
        }

        private static TouchJoystick FindTouchJoystick()
        {
            var joystick = UnityEngine.Object.FindFirstObjectByType<TouchJoystick>();
            Assert.IsNotNull(joystick, "the loaded Game scene must contain a TouchJoystick.");
            return joystick;
        }

        // ==================== geometry helpers (never hardcoded pixels, never raw screen-pixel arithmetic) ====================

        /// <summary>Converts a point expressed as a LOCAL offset from <paramref name="reference"/>'s
        /// own rect center into a SCREEN point -- robust to whatever the real Game View
        /// resolution/CanvasScaler scale factor is at test time. Every press/drag/release position in
        /// this suite goes through this conversion at the moment it's queued -- never by adding a raw
        /// pixel delta to an already-converted screen point, since a Screen-Space-Overlay canvas's
        /// local-to-screen scale factor is NOT guaranteed to be 1:1 at the test runner's actual Game
        /// View resolution.</summary>
        private static Vector2 LocalToScreenPoint(RectTransform reference, Vector2 localOffsetFromCenter)
        {
            Vector2 localPoint = reference.rect.center + localOffsetFromCenter;
            Vector3 worldPoint = reference.TransformPoint(localPoint);
            return RectTransformUtility.WorldToScreenPoint(null, worldPoint);
        }

        private static Vector2 ScreenPointOf(Transform t) =>
            LocalToScreenPoint((RectTransform)t, Vector2.zero);

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} must exist for this test seam.");
            return (T)field.GetValue(target);
        }

        private static RectTransform FixedSurfaceRect(TouchJoystick joystick) =>
            (RectTransform)GetPrivateField<JoystickActivationSurface>(joystick, "_fixedSurface").transform;

        private static RectTransform DynamicSurfaceRect(TouchJoystick joystick) =>
            (RectTransform)GetPrivateField<JoystickActivationSurface>(joystick, "_dynamicSurface").transform;

        private static RectTransform SafeRegionRect(TouchJoystick joystick) =>
            GetPrivateField<RectTransform>(joystick, "_safeRegion");

        private static RectTransform DynamicBaseRect(TouchJoystick joystick) =>
            GetPrivateField<RectTransform>(joystick, "_dynamicBase");

        private static RectTransform DynamicKnobRect(TouchJoystick joystick) =>
            GetPrivateField<RectTransform>(joystick, "_dynamicKnob");

        private static RectTransform DynamicVisualRootRect(TouchJoystick joystick) =>
            GetPrivateField<RectTransform>(joystick, "_dynamicVisualRoot");

        private static OnScreenStick ActiveStick(TouchJoystick joystick, VirtualJoystickMode mode)
        {
            string fieldName = mode == VirtualJoystickMode.Fixed ? "_fixedStick" : "_dynamicStick";
            return GetPrivateField<OnScreenStick>(joystick, fieldName);
        }

        private static RectTransform ActiveSurface(TouchJoystick joystick, VirtualJoystickMode mode) =>
            mode == VirtualJoystickMode.Fixed ? FixedSurfaceRect(joystick) : DynamicSurfaceRect(joystick);

        private static RectTransform CanvasRect(TouchJoystick joystick)
        {
            Canvas canvas = joystick.GetComponentInParent<Canvas>();
            Assert.IsNotNull(canvas, "the routed joystick must live under a Canvas.");
            return (RectTransform)canvas.transform;
        }

        private static Vector2 ScreenToCanvasLocal(RectTransform canvas, Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screenPoint, null, out Vector2 canvasPoint);
            return canvasPoint;
        }

        private static Vector2 CanvasLocalToScreenPoint(RectTransform canvas, Vector2 canvasPoint) =>
            RectTransformUtility.WorldToScreenPoint(null, canvas.TransformPoint(canvasPoint));

        // ==================== pointer simulation (LOCAL-offset-first: never raw screen arithmetic) ====================

        private void QueueMouse(Vector2 screenPoint, bool pressed)
        {
            var state = new MouseState { position = screenPoint };
            if (pressed) state = state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(_mouse, state);
        }

        private IEnumerator MousePressLocal(RectTransform reference, Vector2 localOffset)
        {
            Vector2 point = LocalToScreenPoint(reference, localOffset);
            QueueMouse(point, pressed: false);
            yield return null;
            QueueMouse(point, pressed: true);
            yield return null;
        }

        /// <summary>
        /// Steps the held pointer from <paramref name="fromLocalOffset"/> to
        /// <paramref name="toLocalOffset"/> over several intermediate frames rather than one single
        /// jump. A single jump gets consumed entirely by uGUI's own
        /// drag-threshold crossing -- <see cref="InputSystemUIInputModule"/> treats the move that first
        /// exceeds <c>EventSystem.pixelDragThreshold</c> as the begin-drag signal and does not ALSO
        /// deliver a same-frame <see cref="IDragHandler.OnDrag"/> call for it, and
        /// <see cref="JoystickActivationSurface"/> doesn't implement <c>IBeginDragHandler</c> (nothing
        /// in this codebase needs it), so that first move produced no observable effect at all. Only
        /// the SECOND-and-later queued moves in a drag gesture actually reach <c>OnDrag</c> -&gt;
        /// <c>OnScreenStick.MoveStick</c> -&gt; <c>SendValueToControl</c>. The final step lands exactly
        /// on <paramref name="toLocalOffset"/>, so the delta <see cref="OnScreenStick"/> computes
        /// (position - press position, an ABSOLUTE calculation, never cumulative) is correct regardless
        /// of how many intermediate steps preceded it.
        /// </summary>
        private IEnumerator MouseDragToLocal(RectTransform reference, Vector2 fromLocalOffset, Vector2 toLocalOffset, int steps = 4)
        {
            for (int i = 1; i <= steps; i++)
            {
                Vector2 stepOffset = Vector2.Lerp(fromLocalOffset, toLocalOffset, (float)i / steps);
                Vector2 point = LocalToScreenPoint(reference, stepOffset);
                QueueMouse(point, pressed: true);
                yield return null;
            }
            // OnScreenControl.SendValueToControl -- called from OnScreenStick's
            // OnDrag/MoveStick -- writes through InputSystem.QueueEvent, so the last queued
            // move (t=1.0, exactly toLocalOffset) is therefore not guaranteed to have its resulting
            // control write observable via ReadValue() the instant this loop's own yield returns --
            // one more settled frame is needed before a caller reads Direction.
            yield return null;
        }

        private IEnumerator MouseReleaseLocal(RectTransform reference, Vector2 localOffset)
        {
            Vector2 point = LocalToScreenPoint(reference, localOffset);
            QueueMouse(point, pressed: false);
            yield return null;
        }

        private IEnumerator MousePressCanvasLocal(RectTransform canvas, Vector2 canvasPoint)
        {
            Vector2 point = CanvasLocalToScreenPoint(canvas, canvasPoint);
            QueueMouse(point, pressed: false);
            yield return null;
            QueueMouse(point, pressed: true);
            yield return null;
        }

        /// <summary>
        /// Canvas-local counterpart of <see cref="MouseDragToLocal"/>. OnScreenStick derives raw
        /// stick magnitude from this canvas-local drag delta divided by its live movementRange, so
        /// this deliberately does not treat FixedSurface local units as canvas units.
        /// </summary>
        private IEnumerator MouseDragToCanvasLocal(RectTransform canvas, Vector2 fromCanvasPoint, Vector2 toCanvasPoint, int steps = 4)
        {
            for (int i = 1; i <= steps; i++)
            {
                Vector2 stepPoint = Vector2.Lerp(fromCanvasPoint, toCanvasPoint, (float)i / steps);
                QueueMouse(CanvasLocalToScreenPoint(canvas, stepPoint), pressed: true);
                yield return null;
            }
            yield return null;
        }

        private IEnumerator MouseReleaseCanvasLocal(RectTransform canvas, Vector2 canvasPoint)
        {
            QueueMouse(CanvasLocalToScreenPoint(canvas, canvasPoint), pressed: false);
            yield return null;
        }

        /// <summary>Full press-and-release with no drag in between, at a fixed local offset (used for
        /// "just landed, then let go" acceptance/rejection checks).</summary>
        private IEnumerator MouseTapLocal(RectTransform reference, Vector2 localOffset)
        {
            yield return MousePressLocal(reference, localOffset);
            yield return MouseReleaseLocal(reference, localOffset);
        }

        private void QueueTouch(int touchId, TouchPhase phase, Vector2 screenPoint)
        {
            var state = new TouchState { touchId = touchId, phase = phase, position = screenPoint };
            InputSystem.QueueStateEvent(_touchscreen, state);
        }

        /// <summary>Touch counterpart of <see cref="MouseDragToLocal"/> -- same multi-step rationale
        /// (a single-jump Moved phase would be entirely consumed by uGUI's drag-threshold crossing).</summary>
        private IEnumerator TouchMoveStepsLocal(int touchId, RectTransform reference, Vector2 fromLocalOffset, Vector2 toLocalOffset, int steps = 4)
        {
            for (int i = 1; i <= steps; i++)
            {
                Vector2 stepOffset = Vector2.Lerp(fromLocalOffset, toLocalOffset, (float)i / steps);
                Vector2 point = LocalToScreenPoint(reference, stepOffset);
                QueueTouch(touchId, TouchPhase.Moved, point);
                yield return null;
            }
            // Same one-frame-lag settling as MouseDragToLocal (see its doc comment) -- the underlying
            // OnScreenControl write is queued regardless of pointer source.
            yield return null;
        }

        private static IEnumerator WaitFixedFrames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        /// <summary>Frame-bounded wait for uGUI click delivery to actually land, rather than assuming
        /// one yielded frame after a queued release is always enough. Delivery can lag the release
        /// event without any product state being incorrect.
        /// Used only where an assertion depends on <c>Button.onClick</c> having fired; the joystick's
        /// own <c>OnPointerUp</c>-driven state (ownership clearing, Direction zeroing) is unaffected by
        /// this race and stays on the single-yield pattern used throughout the rest of this file.
        /// Fails with an explicit "delivery" message if the condition never becomes true within the
        /// window, so a genuine regression still reads as a real failure, not a silent pass.</summary>
        private static IEnumerator WaitUntilOrFail(Func<bool> condition, int maxFrames, string timeoutMessage)
        {
            for (int i = 0; i < maxFrames; i++)
            {
                if (condition())
                    yield break;
                yield return null;
            }
            Assert.Fail(timeoutMessage);
        }

        /// <summary>Frame-bounded wait until <paramref name="target"/> (or one of its children) is the
        /// TOPMOST raycast hit at its own CURRENT screen position -- recomputed every iteration, so
        /// this self-corrects for either a transient raycastable element briefly covering the target
        /// (an intro-animating HUD element crossing it) OR the target's own position not having
        /// settled yet (e.g. a HorizontalLayoutGroup still relaying out TopBar's siblings in the first
        /// frames after a scene load) -- both are legitimate, timing-sensitive product behavior a real
        /// player can't outrun either, so the test must wait them out rather than pressing blind. On
        /// timeout, fails naming whatever WAS topmost on the final probe, so any recurrence is
        /// immediately diagnostic instead of a bare "onClick never fired."</summary>
        private static IEnumerator WaitUntilRaycastTopmostOrFail(RectTransform target, int maxFrames, string label)
        {
            var raycastResults = new List<RaycastResult>();
            string lastTopmostName = "<no hits>";

            for (int i = 0; i < maxFrames; i++)
            {
                Vector2 screenPoint = LocalToScreenPoint(target, Vector2.zero);
                var probeEventData = new PointerEventData(EventSystem.current) { position = screenPoint };
                raycastResults.Clear();
                EventSystem.current.RaycastAll(probeEventData, raycastResults);

                if (raycastResults.Count > 0)
                {
                    GameObject topmost = raycastResults[0].gameObject;
                    lastTopmostName = topmost != null ? topmost.name : "<null>";
                    if (topmost != null && topmost.transform.IsChildOf(target))
                        yield break;
                }
                else
                {
                    lastTopmostName = "<no hits>";
                }

                yield return null;
            }

            Assert.Fail($"{label}: never became raycast-topmost within {maxFrames} frames -- " +
                $"last topmost hit at its screen point was '{lastTopmostName}'.");
        }

        // ==================== 1. Dynamic mode ====================

        [UnityTest]
        public IEnumerator Dynamic_Idle_IsHiddenAndInactive()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var joystick = FindTouchJoystick();

            Assert.IsFalse(joystick.IsActive);
            Assert.AreEqual(Vector2.zero, joystick.Direction);
        }

        [UnityTest]
        public IEnumerator Dynamic_PressDragRelease_FullLifecycle_MovesTheRealHerd()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var controller = FindGameController();
            var joystick = FindTouchJoystick();
            RectTransform dynamicSurface = DynamicSurfaceRect(joystick);
            RectTransform dynamicBase = DynamicBaseRect(joystick);

            yield return MousePressLocal(dynamicSurface, Vector2.zero);

            Assert.IsTrue(joystick.IsActive, "a press comfortably inside the lower third must activate Dynamic.");
            Assert.AreEqual(Vector2.zero, joystick.Direction, "the first sample after a press must be neutral.");

            Vector2 pressScreenPoint = LocalToScreenPoint(dynamicSurface, Vector2.zero);
            Vector2 dynamicBaseScreenPos = RectTransformUtility.WorldToScreenPoint(null, dynamicBase.position);
            Assert.Less(Vector2.Distance(dynamicBaseScreenPos, pressScreenPoint), 5f,
                "DynamicBase art must appear at the press point.");

            Vector2 startPx = controller.PlayerHerd.LeaderPosition;

            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, new Vector2(80f, 0f));
            Assert.Greater(joystick.Direction.x, 0.5f, "an 80/100 local drag along +X must produce a strongly positive Direction.x.");
            Assert.AreEqual(0f, joystick.Direction.y, 0.05f);

            yield return WaitFixedFrames(30);
            Vector2 deltaPx = controller.PlayerHerd.LeaderPosition - startPx;
            Assert.Greater(deltaPx.x, 5f, "a held rightward drag must move the real player herd in +X gameplay-px.");

            yield return MouseReleaseLocal(dynamicSurface, new Vector2(80f, 0f));
            Assert.IsFalse(joystick.IsActive);
            Assert.AreEqual(Vector2.zero, joystick.Direction);
        }

        [UnityTest]
        public IEnumerator Dynamic_PressAtLeftAndRightOfLowerThird_BothAccepted()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var joystick = FindTouchJoystick();
            RectTransform dynamicSurface = DynamicSurfaceRect(joystick);
            float halfWidth = dynamicSurface.rect.width / 2f;

            var leftOffset = new Vector2(-halfWidth * 0.8f, 0f);
            yield return MousePressLocal(dynamicSurface, leftOffset);
            Assert.IsTrue(joystick.IsActive, "a press near the left of the lower third must be accepted.");
            yield return MouseReleaseLocal(dynamicSurface, leftOffset);
            Assert.IsFalse(joystick.IsActive);

            var rightOffset = new Vector2(halfWidth * 0.8f, 0f);
            yield return MousePressLocal(dynamicSurface, rightOffset);
            Assert.IsTrue(joystick.IsActive, "a press near the right of the lower third must be accepted.");
            yield return MouseReleaseLocal(dynamicSurface, rightOffset);
            Assert.IsFalse(joystick.IsActive);
        }

        [UnityTest]
        public IEnumerator Dynamic_PressClearlyAboveLowerThird_Rejected()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var joystick = FindTouchJoystick();
            RectTransform safeRegion = SafeRegionRect(joystick);

            // SafeRegion's own geometric center sits at the middle of the FULL safe viewport, clearly
            // above the lower third (0-33%) -- comfortably outside, never sampling the exact boundary
            // row.
            yield return MouseTapLocal(safeRegion, Vector2.zero);

            Assert.IsFalse(joystick.IsActive, "a press clearly above the lower third must never activate Dynamic.");
        }

        // ==================== 2. Fixed mode ====================

        [UnityTest]
        public IEnumerator Fixed_PressAtCenterAndBothEdges_AcceptedAndNeutral()
        {
            yield return LoadGame(VirtualJoystickMode.Fixed);
            var joystick = FindTouchJoystick();
            RectTransform fixedSurface = FixedSurfaceRect(joystick);
            float radius = fixedSurface.rect.width / 2f;

            yield return MousePressLocal(fixedSurface, Vector2.zero);
            Assert.IsTrue(joystick.IsActive);
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            yield return MouseReleaseLocal(fixedSurface, Vector2.zero);

            var leftEdge = new Vector2(-radius * 0.9f, 0f);
            yield return MousePressLocal(fixedSurface, leftEdge);
            Assert.IsTrue(joystick.IsActive, "a press near the left edge of the circular base must be accepted.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            yield return MouseReleaseLocal(fixedSurface, leftEdge);

            var rightEdge = new Vector2(radius * 0.9f, 0f);
            yield return MousePressLocal(fixedSurface, rightEdge);
            Assert.IsTrue(joystick.IsActive, "a press near the right edge of the circular base must be accepted.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            yield return MouseReleaseLocal(fixedSurface, rightEdge);
        }

        [UnityTest]
        public IEnumerator Fixed_PressJustOutsideCircle_Rejected()
        {
            yield return LoadGame(VirtualJoystickMode.Fixed);
            var joystick = FindTouchJoystick();
            RectTransform fixedSurface = FixedSurfaceRect(joystick);

            // (60,60) is inside the 128x128 square (half-width 64) but outside the 64px inscribed
            // circle (distance ~84.9) -- exactly the region CircularHitFilter exists to reject, which
            // the old rectangular VirtualJoystick hit test would have accepted.
            yield return MouseTapLocal(fixedSurface, new Vector2(60f, 60f));

            Assert.IsFalse(joystick.IsActive, "a press outside the circular base but inside the old square bounds must be rejected.");
        }

        [UnityTest]
        public IEnumerator Fixed_DragFromOffCenterPress_ProducesDirection_ContinuesOutsideActivationBounds_ReleaseRecentersButStaysVisible()
        {
            yield return LoadGame(VirtualJoystickMode.Fixed);
            var joystick = FindTouchJoystick();
            RectTransform fixedSurface = FixedSurfaceRect(joystick);

            var pressOffset = new Vector2(20f, 0f);
            yield return MousePressLocal(fixedSurface, pressOffset);
            Assert.IsTrue(joystick.IsActive);

            // Fixed mode's delta is measured from the PRESS point, not the base's geometric center --
            // dragging from local (20,0) to local (60,0) is a 40-unit delta, not a 60-unit one.
            var dragOffset = new Vector2(60f, 0f);
            yield return MouseDragToLocal(fixedSurface, pressOffset, dragOffset);
            Assert.Greater(joystick.Direction.x, 0.3f, "a 40/100 local delta from the press must produce a clearly positive Direction.x.");

            // FixedSurface is only a 128x128 circular hit region (64px half-extent), so local (300,0)
            // is well outside it -- but uGUI delivers OnDrag to whichever object was originally
            // pressed (IPointerDownHandler/IDragHandler pointer capture), regardless of where the
            // pointer currently sits, so the drag must stay live and Direction must stay clamped to
            // unit length rather than going stale or unbounded.
            var farOutsideOffset = new Vector2(300f, 0f);
            yield return MouseDragToLocal(fixedSurface, dragOffset, farOutsideOffset);
            Assert.IsTrue(joystick.IsActive,
                "a drag continuing past the activation surface's own hit region must stay live via uGUI's pointer capture.");
            Assert.Greater(joystick.Direction.x, 0.3f, "Direction must stay live once the drag is outside the activation surface.");
            Assert.LessOrEqual(joystick.Direction.magnitude, 1.05f,
                "Direction must stay bounded (clamped to unit length) even far outside the activation surface.");

            yield return MouseReleaseLocal(fixedSurface, farOutsideOffset);
            Assert.IsFalse(joystick.IsActive);
            Assert.AreEqual(Vector2.zero, joystick.Direction);

            var fixedCanvasGroup = GetPrivateField<CanvasGroup>(joystick, "_fixedCanvasGroup");
            Assert.AreEqual(1f, fixedCanvasGroup.alpha, "Fixed mode's base/knob must stay visible after release -- only Dynamic hides.");
        }

        // ==================== 2b. Native processed analog boundary + size matrix ====================

        private sealed class NativeProcessedAnalogCase
        {
            private readonly string _name;

            public NativeProcessedAnalogCase(VirtualJoystickMode mode, float size, string name)
            {
                Mode = mode;
                Size = size;
                _name = name;
            }

            public VirtualJoystickMode Mode { get; }
            public float Size { get; }

            public override string ToString() => _name;
        }

        private static readonly NativeProcessedAnalogCase[] NativeProcessedAnalogCases =
        {
            new NativeProcessedAnalogCase(VirtualJoystickMode.Fixed, 0.75f, "FixedSmall_0.75"),
            new NativeProcessedAnalogCase(VirtualJoystickMode.Fixed, 1f, "FixedMedium_1.0"),
            new NativeProcessedAnalogCase(VirtualJoystickMode.Fixed, 1.25f, "FixedLarge_1.25"),
            new NativeProcessedAnalogCase(VirtualJoystickMode.Dynamic, 0.75f, "DynamicSmall_0.75"),
            new NativeProcessedAnalogCase(VirtualJoystickMode.Dynamic, 1f, "DynamicMedium_1.0"),
            new NativeProcessedAnalogCase(VirtualJoystickMode.Dynamic, 1.25f, "DynamicLarge_1.25"),
        };

        [UnityTest]
        public IEnumerator NativeProcessedAnalog_PreservesBoundaryAndMagnitude(
            [ValueSource(nameof(NativeProcessedAnalogCases))] object value)
        {
            var testCase = (NativeProcessedAnalogCase)value;
            yield return VerifyNativeProcessedAnalogRoute(testCase.Mode, testCase.Size);
        }

        private IEnumerator VerifyNativeProcessedAnalogRoute(VirtualJoystickMode mode, float size)
        {
            yield return LoadGame(mode, size);

            var controller = FindGameController();
            var joystick = FindTouchJoystick();
            RectTransform canvas = CanvasRect(joystick);
            RectTransform surface = ActiveSurface(joystick, mode);
            OnScreenStick stick = ActiveStick(joystick, mode);
            var heroBody = controller.PlayerHerd.HeroTransform.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(heroBody);

            float nativeMinimum = InputSystem.settings.defaultDeadzoneMin;
            float nativeMaximum = InputSystem.settings.defaultDeadzoneMax;
            Assert.Greater(nativeMinimum, 0f, "the configured native minimum must permit a strict below-min sample.");
            Assert.Greater(nativeMaximum, nativeMinimum, "the configured native range must be non-empty.");
            Assert.Greater(stick.movementRange, 0f, "the selected live stick must expose a positive movementRange.");

            // Derive all raw throws from Unity's current processor and this loaded stick's range.
            // 0.05 is an already-processed sample below the removed Capy 0.1 cutoff, not a new threshold.
            const float lowProcessedMagnitude = 0.05f;
            const float highProcessedMagnitude = 0.6f;
            float belowMinimumRawMagnitude = nativeMinimum * 0.9f;
            float lowRawMagnitude = nativeMinimum + lowProcessedMagnitude * (nativeMaximum - nativeMinimum);
            float highRawMagnitude = nativeMinimum + highProcessedMagnitude * (nativeMaximum - nativeMinimum);
            Assert.Less(belowMinimumRawMagnitude, nativeMinimum);

            Vector2 pressCanvasPoint = ScreenToCanvasLocal(canvas, LocalToScreenPoint(surface, Vector2.zero));
            Vector2 belowMinimumCanvasPoint = pressCanvasPoint + Vector2.up * (belowMinimumRawMagnitude * stick.movementRange);
            Vector2 lowCanvasPoint = pressCanvasPoint + Vector2.up * (lowRawMagnitude * stick.movementRange);
            Vector2 highCanvasPoint = pressCanvasPoint + Vector2.up * (highRawMagnitude * stick.movementRange);

            yield return MousePressCanvasLocal(canvas, pressCanvasPoint);
            Assert.IsTrue(joystick.IsActive, $"{mode} size {size} must own the fresh press.");

            // uGUI consumes the move that first crosses its drag threshold as BeginDrag without
            // forwarding OnDrag. Establish pointer drag with multiple moves to the already-derived
            // high endpoint before sampling the smaller absolute deltas below.
            yield return MouseDragToCanvasLocal(canvas, pressCanvasPoint, highCanvasPoint);
            Assert.Greater(joystick.Direction.y, 0f,
                $"{mode} size {size}: setup must deliver an OnDrag event before small-sample assertions.");

            yield return MouseDragToCanvasLocal(canvas, highCanvasPoint, belowMinimumCanvasPoint);
            yield return WaitFixedFrames(3);
            Assert.That(joystick.Direction, Is.EqualTo(Vector2.zero),
                $"{mode} size {size}: a strict below-min native throw must process to exact zero.");
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                $"{mode} size {size}: below-min native input must stop Rigidbody velocity.");
            Assert.That(controller.PlayerHerd.TargetDirection, Is.EqualTo(Vector2.zero),
                $"{mode} size {size}: below-min native input must publish an exact zero heading.");

            yield return MouseDragToCanvasLocal(canvas, belowMinimumCanvasPoint, lowCanvasPoint);
            yield return WaitFixedFrames(3);
            Assert.That(joystick.Direction.y, Is.EqualTo(lowProcessedMagnitude).Within(0.02f),
                $"{mode} size {size}: native processing must produce the requested low analog magnitude.");
            Assert.That(joystick.Direction.x, Is.EqualTo(0f).Within(0.02f));
            Assert.That(joystick.Direction.magnitude, Is.EqualTo(lowProcessedMagnitude).Within(0.02f));
            float maximumSpeedUnits = controller.PlayerHerd.EffectiveMoveSpeedPx / ViewScale.PixelsPerUnit;
            float lowSpeed = heroBody.linearVelocity.magnitude;
            Assert.That(lowSpeed, Is.EqualTo(maximumSpeedUnits * lowProcessedMagnitude).Within(0.02f),
                $"{mode} size {size}: low native analog input must preserve proportional Rigidbody speed.");
            Assert.That(Vector2.Distance(controller.PlayerHerd.TargetDirection, Vector2.down), Is.LessThan(1e-4f),
                $"{mode} size {size}: positive view Y must publish negative gameplay Y heading.");
            Assert.That(controller.PlayerHerd.TargetDirection.magnitude, Is.EqualTo(1f).Within(1e-4f),
                $"{mode} size {size}: state must expose a unit heading instead of analog magnitude.");

            yield return MouseDragToCanvasLocal(canvas, lowCanvasPoint, highCanvasPoint);
            yield return WaitFixedFrames(3);
            Assert.That(joystick.Direction.y, Is.EqualTo(highProcessedMagnitude).Within(0.02f),
                $"{mode} size {size}: native processing must produce the requested high analog magnitude.");
            Assert.That(joystick.Direction.magnitude, Is.EqualTo(highProcessedMagnitude).Within(0.02f));
            float highSpeed = heroBody.linearVelocity.magnitude;
            Assert.That(highSpeed, Is.EqualTo(maximumSpeedUnits * highProcessedMagnitude).Within(0.02f),
                $"{mode} size {size}: high native analog input must preserve proportional Rigidbody speed.");
            Assert.Greater(highSpeed, lowSpeed,
                $"{mode} size {size}: low and high native magnitudes must not collapse to full speed.");

            yield return MouseReleaseCanvasLocal(canvas, highCanvasPoint);
            Assert.IsFalse(joystick.IsActive, $"{mode} size {size}: release must clear pointer ownership.");
            Assert.That(joystick.Direction, Is.EqualTo(Vector2.zero),
                $"{mode} size {size}: release must synchronously clear the trusted direction.");
            yield return WaitFixedFrames(1);
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                $"{mode} size {size}: release must stop Rigidbody velocity on the first fixed step.");
            Assert.That(controller.PlayerHerd.TargetDirection, Is.EqualTo(Vector2.zero),
                $"{mode} size {size}: release must clear the gameplay heading.");
        }

        // ==================== 3. Owning touch ====================

        [UnityTest]
        public IEnumerator OwningTouch_TouchAOwnsAndDrags_TouchBNeitherStealsNorRecenters_BReleaseDoesNotEndA()
        {
            yield return LoadGame(VirtualJoystickMode.Fixed);
            var joystick = FindTouchJoystick();
            RectTransform fixedSurface = FixedSurfaceRect(joystick);
            Vector2 centerScreenPoint = LocalToScreenPoint(fixedSurface, Vector2.zero);
            Vector2 draggedScreenPoint = LocalToScreenPoint(fixedSurface, new Vector2(30f, 0f));

            const int touchA = 1;
            const int touchB = 2;

            QueueTouch(touchA, TouchPhase.Began, centerScreenPoint);
            yield return null;
            Assert.IsTrue(joystick.IsActive, "touch A must acquire the stick.");
            // Extra settling frame -- mirrors MousePressLocal's own two-frame press sequence
            // (unpressed positioning, then pressed) before any drag step begins.
            yield return null;

            yield return TouchMoveStepsLocal(touchA, fixedSurface, Vector2.zero, new Vector2(30f, 0f));
            float directionAfterA = joystick.Direction.x;
            Assert.Greater(directionAfterA, 0.2f, "touch A's drag must produce a positive Direction.x.");

            // Touch B lands in the same region while A still owns it -- must be rejected outright, and
            // must not perturb A's already-active interaction in any way.
            QueueTouch(touchB, TouchPhase.Began, centerScreenPoint);
            yield return null;
            Assert.AreEqual(directionAfterA, joystick.Direction.x, 0.01f,
                "touch B landing in the same region must neither steal ownership nor recenter A's drag.");

            QueueTouch(touchB, TouchPhase.Ended, centerScreenPoint);
            yield return null;
            Assert.IsTrue(joystick.IsActive, "B's release must not end A's still-active interaction.");
            Assert.AreEqual(directionAfterA, joystick.Direction.x, 0.01f);

            QueueTouch(touchA, TouchPhase.Ended, draggedScreenPoint);
            yield return null;
            Assert.IsFalse(joystick.IsActive, "A's own release must end A's interaction.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);
        }

        // ==================== 4. UI priority ====================

        [UnityTest]
        public IEnumerator UIPriority_PressOnPauseButton_PerformsButtonOnly_NoJoystickActivation()
        {
            yield return LoadGame(VirtualJoystickMode.Fixed);
            var controller = FindGameController();
            var joystick = FindTouchJoystick();

            GameObject pauseButtonGo = GameObject.Find("PauseButton");
            Assert.IsNotNull(pauseButtonGo, "Game.unity's TopBar must contain a PauseButton.");
            var pauseButton = pauseButtonGo.GetComponent<Button>();
            Assert.IsNotNull(pauseButton);
            var pauseButtonRect = (RectTransform)pauseButton.transform;

            // Click delivery through InputSystemUIInputModule is not guaranteed within the single
            // frame a queued release event settles in -- wait bounded for onClick itself rather than
            // asserting the click's side effect immediately after release.
            bool onClickFired = false;
            pauseButton.onClick.AddListener(() => onClickFired = true);

            // This press is the FIRST pointer interaction of a freshly-loaded scene, aimed at a
            // TopBar target laid out by a HorizontalLayoutGroup -- wait until the button is actually
            // the raycast-topmost hit at its own current position before pressing, so this test
            // doesn't press through a transient covering element or a not-yet-settled layout position
            // (both legitimate, timing-sensitive product behavior; a real player can't tap faster than
            // the UI exists either). MousePressLocal recomputes the screen point fresh at press time,
            // so no separate "recompute after the wait" step is needed.
            yield return WaitUntilRaycastTopmostOrFail(pauseButtonRect, RaycastSettleMaxFrames,
                "the pause button");

            yield return MousePressLocal(pauseButtonRect, Vector2.zero);
            Assert.IsFalse(joystick.IsActive, "a press starting on the pause button must never activate the joystick.");

            yield return MouseReleaseLocal(pauseButtonRect, Vector2.zero);
            yield return WaitUntilOrFail(() => onClickFired, ClickDeliveryMaxFrames,
                "the pause button's onClick never fired within the delivery window -- click delivery failed.");

            Assert.IsTrue(controller.IsPaused, "the press-and-release on the pause button must have actually paused the round.");
            Assert.IsFalse(joystick.IsActive);

            // This test pauses the round for real (via the click path, not the SetPaused seam) and
            // must not leave it paused for whatever runs next -- explicit local cleanup in addition to
            // UnityTearDown's own defensive Time.timeScale reset.
            controller.SetPaused(false);
        }

        [UnityTest]
        public IEnumerator UIPriority_ManualOnboardingPresentation_DecorationActivatesMovement_DismissButtonClicksWithoutMovement()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var controller = FindGameController();
            var joystick = FindTouchJoystick();
            Assert.IsNotNull(controller.OnboardingOverlay, "GameController must expose the in-game onboarding overlay.");
            Assert.IsFalse(controller.IsRoundStartGateActive,
                "precondition: the seen-save round must not own the automatic onboarding gate.");
            Assert.IsTrue(controller.OnboardingOverlay.Show(),
                "manual presentation must report that the panel is actually visible.");
            Assert.IsTrue(controller.OnboardingOverlay.IsShown, "precondition: the overlay must actually be visible.");
            Assert.IsFalse(controller.IsRoundStartGateActive,
                "manual Show must remain presentation-only and must not claim gameplay ownership.");

            // Presentation-only callers can display the panel over a live round, so its decoration
            // remains non-blocking and only Got It captures input.
            RectTransform dynamicSurface = DynamicSurfaceRect(joystick);
            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            Assert.IsTrue(joystick.IsActive, "a press on the onboarding overlay's non-button decoration must still activate the joystick.");
            yield return MouseReleaseLocal(dynamicSurface, Vector2.zero);
            Assert.IsFalse(joystick.IsActive);

            GameObject gotItGo = GameObject.Find("GotItButton");
            Assert.IsNotNull(gotItGo, "Game.unity's InGameOnboarding overlay must contain a GotItButton.");
            var gotItRect = (RectTransform)gotItGo.transform;

            yield return MousePressLocal(gotItRect, Vector2.zero);
            Assert.IsFalse(joystick.IsActive, "pressing the Got It button itself must not activate the joystick.");
            yield return MouseReleaseLocal(gotItRect, Vector2.zero);

            // Same click-delivery race as the pause button (see WaitUntilOrFail's doc comment) --
            // IsShown going false IS the observable effect of the Got It button's onClick firing, so
            // waiting on it directly is equivalent to waiting on the click itself here.
            yield return WaitUntilOrFail(() => !controller.OnboardingOverlay.IsShown, ClickDeliveryMaxFrames,
                "the Got It button's onClick never fired within the delivery window -- click delivery failed.");

            Assert.IsFalse(joystick.IsActive, "dismissing via Got It must never move the herd.");
        }

        // ==================== 5. Lifecycle ====================

        [UnityTest]
        public IEnumerator Lifecycle_PauseMidDrag_ZerosImmediately_ResumeStaysZeroUntilFreshPress()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var controller = FindGameController();
            var joystick = FindTouchJoystick();
            RectTransform dynamicSurface = DynamicSurfaceRect(joystick);
            var heroBody = controller.PlayerHerd.HeroTransform.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(heroBody);

            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            var dragOffset = new Vector2(80f, 0f);
            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dragOffset);
            Assert.Greater(joystick.Direction.x, 0.5f, "precondition: the drag must be producing real movement before pausing.");
            yield return WaitFixedFrames(1);
            Assert.Greater(heroBody.linearVelocity.magnitude, 0f, "precondition: the held drag must already command Rigidbody velocity.");

            controller.SetPaused(true);
            Assert.IsFalse(joystick.IsActive, "pausing mid-drag must zero the joystick immediately.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                "pausing must clear player Rigidbody velocity while FixedUpdate is frozen.");

            controller.SetPaused(false);
            Assert.IsFalse(joystick.IsActive,
                "resuming must not re-acquire the still-physically-held pointer -- a fresh press is required.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);

            // Clean up the still-queued "pressed" mouse state so it doesn't leak into the next test.
            yield return MouseReleaseLocal(dynamicSurface, dragOffset);

            // A genuinely fresh press after resume must work normally again.
            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            Assert.IsTrue(joystick.IsActive, "a fresh press after resume must activate the joystick normally.");
            yield return MouseReleaseLocal(dynamicSurface, Vector2.zero);
        }

        [UnityTest]
        public IEnumerator Lifecycle_FocusLossAndApplicationPause_CancelActiveDragAndStopOnFirstFixedStep()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var controller = FindGameController();
            var joystick = FindTouchJoystick();
            RectTransform dynamicSurface = DynamicSurfaceRect(joystick);
            var heroBody = controller.PlayerHerd.HeroTransform.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(heroBody);
            var dragOffset = new Vector2(80f, 0f);

            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dragOffset);
            Assert.IsTrue(joystick.IsActive, "precondition: focus loss begins with an active drag.");
            yield return WaitFixedFrames(1);
            Assert.Greater(heroBody.linearVelocity.magnitude, 0f);

            joystick.gameObject.SendMessage("OnApplicationFocus", false, SendMessageOptions.RequireReceiver);
            Assert.IsFalse(joystick.IsActive, "focus loss must cancel joystick ownership immediately.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            yield return WaitFixedFrames(1);
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                "focus loss must stop Rigidbody velocity on the first fixed step.");

            // The focus callback cancels ownership, not the queued mouse state; release before the
            // fresh press required to acquire a second active drag for the pause callback.
            yield return MouseReleaseLocal(dynamicSurface, dragOffset);
            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dragOffset);
            Assert.IsTrue(joystick.IsActive, "precondition: application pause begins with a freshly acquired drag.");
            yield return WaitFixedFrames(1);
            Assert.Greater(heroBody.linearVelocity.magnitude, 0f);

            joystick.gameObject.SendMessage("OnApplicationPause", true, SendMessageOptions.RequireReceiver);
            Assert.IsFalse(joystick.IsActive, "application pause must cancel joystick ownership immediately.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            yield return WaitFixedFrames(1);
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                "application pause must stop Rigidbody velocity on the first fixed step.");

            yield return MouseReleaseLocal(dynamicSurface, dragOffset);
        }

        [UnityTest]
        public IEnumerator Lifecycle_SetGameplayActiveFalse_AndComponentDisable_RejectsFreshInputUntilReenabled()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var controller = FindGameController();
            var joystick = FindTouchJoystick();
            RectTransform dynamicSurface = DynamicSurfaceRect(joystick);
            var heroBody = controller.PlayerHerd.HeroTransform.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(heroBody);
            var dragOffset = new Vector2(50f, 0f);

            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dragOffset);
            Assert.IsTrue(joystick.IsActive);
            yield return WaitFixedFrames(1);
            Assert.Greater(heroBody.linearVelocity.magnitude, 0f);

            joystick.SetGameplayActive(false);
            Assert.IsFalse(joystick.IsActive, "SetGameplayActive(false) must clear an active interaction to zero.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            yield return WaitFixedFrames(1);
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                "cancelling joystick eligibility must stop Rigidbody velocity on the first fixed step.");

            yield return MouseReleaseLocal(dynamicSurface, dragOffset);
            joystick.SetGameplayActive(true);

            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dragOffset);
            Assert.IsTrue(joystick.IsActive, "precondition: re-armed and re-acquired before testing component disable.");
            yield return WaitFixedFrames(1);
            Assert.Greater(heroBody.linearVelocity.magnitude, 0f);

            joystick.enabled = false;
            Assert.IsFalse(joystick.IsActive, "disabling the TouchJoystick component must clear an active interaction to zero.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            yield return WaitFixedFrames(1);
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                "disabling the joystick must stop Rigidbody velocity on the first fixed step.");

            yield return MouseReleaseLocal(dynamicSurface, dragOffset);
            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            Assert.IsFalse(joystick.IsActive,
                "a fresh press must not acquire while the TouchJoystick component remains disabled.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);

            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dragOffset);
            Assert.IsFalse(joystick.IsActive,
                "dragging after a rejected press must not acquire while the TouchJoystick component remains disabled.");
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            yield return MouseReleaseLocal(dynamicSurface, dragOffset);

            joystick.enabled = true;
            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dragOffset);
            Assert.IsTrue(joystick.IsActive, "a fresh press must work after the TouchJoystick component is re-enabled.");
            Assert.Greater(joystick.Direction.x, 0.3f);
            yield return MouseReleaseLocal(dynamicSurface, dragOffset);
        }

        [UnityTest]
        public IEnumerator Lifecycle_StickHierarchiesDisableAndReenable_DirectionUsesRecreatedVirtualDevice()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var joystick = FindTouchJoystick();
            RectTransform dynamicSurface = DynamicSurfaceRect(joystick);
            OnScreenStick fixedStick = GetPrivateField<OnScreenStick>(joystick, "_fixedStick");
            OnScreenStick dynamicStick = GetPrivateField<OnScreenStick>(joystick, "_dynamicStick");
            var dragOffset = new Vector2(50f, 0f);

            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dragOffset);
            Assert.Greater(joystick.Direction.x, 0.3f,
                "the first drag must populate the cached control from the original virtual device.");
            InputControl originalControl = dynamicStick.control;
            Assert.IsNotNull(originalControl);
            yield return MouseReleaseLocal(dynamicSurface, dragOffset);

            fixedStick.gameObject.SetActive(false);
            dynamicStick.gameObject.SetActive(false);
            yield return null;

            fixedStick.gameObject.SetActive(true);
            dynamicStick.gameObject.SetActive(true);
            yield return null;

            InputControl recreatedControl = dynamicStick.control;
            Assert.IsNotNull(recreatedControl);
            Assert.IsFalse(object.ReferenceEquals(originalControl, recreatedControl),
                "disabling both stick hierarchies must recreate their shared virtual device and controls.");

            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dragOffset);
            Assert.IsTrue(joystick.IsActive);
            Assert.Greater(joystick.Direction.x, 0.3f,
                "Direction must read the live control after virtual-device recreation.");
            yield return MouseReleaseLocal(dynamicSurface, dragOffset);
        }

        // ==================== 6. Mode/size mid-drag cancel + persistence ====================

        [UnityTest]
        public IEnumerator ModeAndSize_ChangeMidDrag_CancelsFirst_AppliesImmediately_RequiresFreshPress_PersistsThroughReload()
        {
            yield return LoadGame(VirtualJoystickMode.Fixed);
            var controller = FindGameController();
            var joystick = FindTouchJoystick();
            var globalState = _globalStateGo.GetComponent<GlobalState>();
            RectTransform fixedSurface = FixedSurfaceRect(joystick);
            var heroBody = controller.PlayerHerd.HeroTransform.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(heroBody);

            yield return MousePressLocal(fixedSurface, Vector2.zero);
            var fixedDragOffset = new Vector2(40f, 0f);
            yield return MouseDragToLocal(fixedSurface, Vector2.zero, fixedDragOffset);
            Assert.IsTrue(joystick.IsActive, "precondition: an active Fixed-mode drag before the mode change.");
            yield return WaitFixedFrames(1);
            Assert.Greater(heroBody.linearVelocity.magnitude, 0f);

            globalState.SetJoystickMode(VirtualJoystickMode.Dynamic);

            Assert.IsFalse(joystick.IsActive, "a mode change mid-drag must cancel the active interaction.");
            Assert.AreEqual(VirtualJoystickMode.Dynamic, joystick.Mode, "the new mode must apply immediately.");
            Assert.AreEqual((int)VirtualJoystickMode.Dynamic, SaveService.Load().JoystickMode,
                "the mode change must persist through SaveService (fresh temp save dir).");
            yield return WaitFixedFrames(1);
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                "a mode-change cancellation must stop Rigidbody velocity on the first fixed step.");

            yield return MouseReleaseLocal(fixedSurface, fixedDragOffset);

            // A fresh press must now be required and must route through the NEW (Dynamic) surface.
            RectTransform dynamicSurface = DynamicSurfaceRect(joystick);
            yield return MousePressLocal(dynamicSurface, Vector2.zero);
            Assert.IsTrue(joystick.IsActive, "a fresh press after the mode change must activate the new mode's surface.");

            var dynamicDragOffset = new Vector2(50f, 0f);
            yield return MouseDragToLocal(dynamicSurface, Vector2.zero, dynamicDragOffset);
            Assert.IsTrue(joystick.IsActive);
            yield return WaitFixedFrames(1);
            Assert.Greater(heroBody.linearVelocity.magnitude, 0f);

            globalState.SetJoystickSize(0.75f);
            Assert.IsFalse(joystick.IsActive, "a size change mid-drag must also cancel the active interaction.");
            Assert.AreEqual(0.75f, SaveService.Load().JoystickSize, 0.001f,
                "the size change must persist through SaveService (fresh temp save dir).");
            yield return WaitFixedFrames(1);
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                "a size-change cancellation must stop Rigidbody velocity on the first fixed step.");

            yield return MouseReleaseLocal(dynamicSurface, dynamicDragOffset);
        }

        // ==================== 7. Edge nudge ====================

        [UnityTest]
        public IEnumerator EdgeNudge_PressNearLeftSafeEdge_NeutralOrigin_LogicalDragUnaffectedByTheNudge_BaseAndKnobStayWithinSafeRegion()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var joystick = FindTouchJoystick();
            RectTransform dynamicSurface = DynamicSurfaceRect(joystick);
            RectTransform dynamicBase = DynamicBaseRect(joystick);
            RectTransform dynamicKnob = DynamicKnobRect(joystick);
            RectTransform dynamicVisualRoot = DynamicVisualRootRect(joystick);
            RectTransform safeRegion = SafeRegionRect(joystick);
            float halfWidth = dynamicSurface.rect.width / 2f;

            // 20 local units in from the left edge -- well within the 64px base half-extent, so the
            // base square would clip past the safe edge without the nudge.
            var nearLeftOffset = new Vector2(-halfWidth + 20f, 0f);
            yield return MousePressLocal(dynamicSurface, nearLeftOffset);
            Assert.IsTrue(joystick.IsActive);
            Assert.AreEqual(Vector2.zero, joystick.Direction, "the origin at acquisition must be neutral even near an edge.");
            Assert.AreEqual(Vector2.zero, dynamicVisualRoot.anchoredPosition,
                "DynamicVisualRoot must remain at its authored origin so native drag conversion stays tied to the real press.");

            var safeCorners = new Vector3[4];
            safeRegion.GetWorldCorners(safeCorners);
            Rect safeScreenRect = WorldCornersToScreenRect(safeCorners);
            AssertRectStaysWithinScreenRect(dynamicBase, safeScreenRect, "DynamicBase");
            AssertRectStaysWithinScreenRect(dynamicKnob, safeScreenRect, "DynamicKnob");

            Vector2 pressScreenPoint = LocalToScreenPoint(dynamicSurface, nearLeftOffset);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                dynamicVisualRoot, pressScreenPoint, null, out Vector2 pressLocal);
            Vector2 safeLocalMin = dynamicVisualRoot.InverseTransformPoint(safeCorners[0]);
            Vector2 safeLocalMax = dynamicVisualRoot.InverseTransformPoint(safeCorners[2]);
            Rect safeLocalRect = Rect.MinMaxRect(safeLocalMin.x, safeLocalMin.y, safeLocalMax.x, safeLocalMax.y);
            float baseHalfExtent = dynamicBase.rect.width * dynamicBase.localScale.x * 0.5f;
            Vector2 nudge = JoystickNudgeMath.ComputeNudge(pressLocal, baseHalfExtent, safeLocalRect);
            Assert.Greater(nudge.x, 0f, "the test press must require an inward left-edge nudge.");

            Vector2 expectedKnobCenterLocal = pressLocal + nudge;
            Vector3 knobWorldCenter = dynamicKnob.TransformPoint(dynamicKnob.rect.center);
            Vector2 actualKnobCenterLocal = dynamicVisualRoot.InverseTransformPoint(knobWorldCenter);
            Assert.Less(Vector2.Distance(expectedKnobCenterLocal, actualKnobCenterLocal), 0.01f,
                "the knob's rendered center must receive the same constant nudge as the base at acquisition.");

            // Drag deltas must be measured from the REAL press point, unaffected by the presentation-
            // only nudge -- a 50-unit local drag along +X from the press must
            // produce the same magnitude of positive Direction.x it would from a press anywhere else.
            var dragOffset = nearLeftOffset + new Vector2(50f, 0f);
            yield return MouseDragToLocal(dynamicSurface, nearLeftOffset, dragOffset);
            Assert.Greater(joystick.Direction.x, 0.3f,
                "drag deltas must be measured from the real press, not shifted by the visual-only edge nudge.");
            Assert.AreEqual(0f, joystick.Direction.y, 0.05f);

            yield return MouseReleaseLocal(dynamicSurface, dragOffset);
            Assert.IsFalse(joystick.IsActive);
            Assert.AreEqual(Vector2.zero, joystick.Direction);
            Assert.AreEqual(Vector2.zero, dynamicVisualRoot.anchoredPosition,
                "DynamicVisualRoot must remain at its authored origin after release.");
            Assert.AreEqual(Vector2.zero, dynamicKnob.anchoredPosition,
                "release must remove the knob's presentation-only nudge.");
        }

        // ==================== 8. Keyboard/demo regression ====================

        [UnityTest]
        public IEnumerator Keyboard_WhenExternalInputIsInactive_MovesTheHerdViaTheFallbackPath()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var controller = FindGameController();
            var joystick = FindTouchJoystick();
            Assert.IsFalse(joystick.IsActive, "precondition: the joystick must be untouched.");

            _keyboard = InputSystem.AddDevice<Keyboard>();
            Vector2 startPx = controller.PlayerHerd.LeaderPosition;

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.D));
            yield return null;
            yield return WaitFixedFrames(30);

            Assert.IsFalse(controller.Input.ExternalActive,
                "an untouched joystick must leave the keyboard fallback branch active.");

            Vector2 deltaPx = controller.PlayerHerd.LeaderPosition - startPx;
            Assert.Greater(deltaPx.x, 5f,
                "with the joystick present but untouched, a keyboard press must still move the herd through InputOrchestrator's fallback path.");

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        [UnityTest]
        public IEnumerator Keyboard_CenteredActiveJoystick_DoesNotMoveTheHerd()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var controller = FindGameController();
            var joystick = FindTouchJoystick();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            joystick.SetPressedStateForTests(true, Vector2.zero);

            Vector2 startPx = controller.PlayerHerd.LeaderPosition;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.D));
            yield return null;
            yield return WaitFixedFrames(30);

            Assert.IsTrue(controller.Input.ExternalActive,
                "the centered held joystick must remain the active movement source.");
            Assert.AreEqual(Vector2.zero, controller.Input.ExternalDirection,
                "the centered held joystick must provide a zero external direction.");

            Vector2 deltaPx = controller.PlayerHerd.LeaderPosition - startPx;
            Assert.Less(deltaPx.magnitude, 1f,
                "a centered active joystick must own movement and prevent the held keyboard key from moving the herd.");

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            joystick.SetPressedStateForTests(false, Vector2.zero);
            yield return null;
        }

        // ==================== Dynamic raycast regression ====================

        /// <summary>
        /// Proves the blocksRaycasts fix end-to-end through the REAL GraphicRaycaster: FixedRoot's
        /// activation surface sits inside the lower third (its anchor is 50% x / 20% y of the safe
        /// viewport) and draws on top of DynamicSurface in sibling order. Before the fix, an
        /// invisible-but-still-raycasting Fixed circle at that location silently ate presses meant for
        /// Dynamic. With the fix, a press dead-center on Fixed's own (raycast-inactive, since Dynamic
        /// is selected) circle must fall through and activate Dynamic instead.
        /// </summary>
        [UnityTest]
        public IEnumerator RegressionCase_DynamicMode_PressInsideFixedCircleRegion_ActivatesDynamicStick()
        {
            yield return LoadGame(VirtualJoystickMode.Dynamic);
            var joystick = FindTouchJoystick();
            RectTransform fixedSurface = FixedSurfaceRect(joystick);

            yield return MousePressLocal(fixedSurface, Vector2.zero);

            Assert.IsTrue(joystick.IsActive,
                "a press inside Fixed's own (raycast-inactive while Dynamic is selected) circle must fall through and activate Dynamic.");
            Assert.AreEqual(VirtualJoystickMode.Dynamic, joystick.Mode, "the currently-selected mode must still be Dynamic.");

            yield return MouseReleaseLocal(fixedSurface, Vector2.zero);
        }

        // ==================== shared small helpers ====================

        private static Rect WorldCornersToScreenRect(Vector3[] worldCorners)
        {
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, worldCorners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, worldCorners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void AssertRectStaysWithinScreenRect(RectTransform rectTransform, Rect screenRect, string label)
        {
            var worldCorners = new Vector3[4];
            rectTransform.GetWorldCorners(worldCorners);
            foreach (Vector3 corner in worldCorners)
            {
                Vector2 screenCorner = RectTransformUtility.WorldToScreenPoint(null, corner);
                Assert.IsTrue(NearlyInsideOrOnBoundary(screenRect, screenCorner),
                    $"{label} corner {screenCorner} must stay inside the safe region {screenRect} after the edge nudge.");
            }
        }

        private static bool NearlyInsideOrOnBoundary(Rect rect, Vector2 point, float tolerance = 2f)
        {
            return point.x >= rect.xMin - tolerance && point.x <= rect.xMax + tolerance
                && point.y >= rect.yMin - tolerance && point.y <= rect.yMax + tolerance;
        }
    }
}
