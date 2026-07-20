namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.InputSystem.OnScreen;
    using UnityEngine.UI;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.UI;

    /// <summary>
    /// Rewrite of the old <c>VirtualJoystick</c> settings suite against <see cref="TouchJoystick"/>:
    /// size buckets scale visuals + <see cref="OnScreenStick.movementRange"/>, mode application,
    /// eligibility show/hide, and settings-change mid-drag cancellation. Routed pointer/touch
    /// acceptance through a real EventSystem/GraphicRaycaster belongs to
    /// <c>JoystickRoutedInputTests</c> -- this file drives <see cref="JoystickActivationSurface"/>'s
    /// public <see cref="IPointerDownHandler"/> entry point directly, the same "call the handler
    /// method, no EventSystem required" technique the old suite's <c>SimulatePointerDown</c> used.
    ///
    /// Follows the old suite's SetUp/TearDown convention (real GlobalState singleton + redirected
    /// SavePathProvider) and the project's private-member reflection convention (Awake is invoked
    /// explicitly since Unity's headless batchmode EditMode runner does not reliably call it for a
    /// freshly AddComponent'd MonoBehaviour).
    /// </summary>
    [TestFixture]
    public sealed class VirtualJoystickSettingsTests
    {
        private string _tempDir;
        private GameObject _globalStateGo;
        private GameObject _layerGo;

        private TouchJoystick _touchJoystick;
        private RectTransform _fixedBase;
        private RectTransform _fixedKnob;
        private RectTransform _fixedSurfaceRt;
        private CanvasGroup _fixedCanvasGroup;
        private OnScreenStick _fixedStick;
        private JoystickActivationSurface _fixedActivationSurface;
        private RectTransform _dynamicBase;
        private RectTransform _dynamicKnob;
        private CanvasGroup _dynamicCanvasGroup;
        private OnScreenStick _dynamicStick;
        private JoystickActivationSurface _dynamicActivationSurface;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_touchjoystick_settings_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_layerGo != null) UnityEngine.Object.DestroyImmediate(_layerGo);
            if (_globalStateGo != null) UnityEngine.Object.DestroyImmediate(_globalStateGo);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private GlobalState CreateGlobalStateWithJoystickSettings(float size, int mode)
        {
            _globalStateGo = new GameObject("GlobalStateHost");
            var gs = _globalStateGo.AddComponent<GlobalState>();
            _ = gs.State; // force EnsureInitialized (EditMode Awake is not reliable — see the memo).
            gs.State.JoystickSize = size;
            gs.State.JoystickMode = mode;
            return gs;
        }

        /// <summary>
        /// Builds a minimal stand-in for the Settled-Decision-2 scene hierarchy (no SafeAreaFitter,
        /// no CircularHitFilter, no controlPath on either stick -- none of those are exercised by
        /// this file's scope; leaving controlPath unset also avoids creating a global on-screen
        /// Gamepad device as a side effect of an EditMode test).
        /// </summary>
        private TouchJoystick CreateJoystick()
        {
            _layerGo = new GameObject("JoystickLayer", typeof(RectTransform));

            var fixedRootGo = new GameObject("FixedRoot", typeof(RectTransform));
            fixedRootGo.transform.SetParent(_layerGo.transform, false);
            _fixedCanvasGroup = fixedRootGo.AddComponent<CanvasGroup>();

            var fixedBaseGo = new GameObject("FixedBase", typeof(RectTransform));
            fixedBaseGo.transform.SetParent(fixedRootGo.transform, false);
            _fixedBase = (RectTransform)fixedBaseGo.transform;
            _fixedBase.sizeDelta = new Vector2(128f, 128f);

            var fixedSurfaceGo = new GameObject("FixedSurface", typeof(RectTransform), typeof(Image));
            fixedSurfaceGo.transform.SetParent(fixedRootGo.transform, false);
            _fixedSurfaceRt = (RectTransform)fixedSurfaceGo.transform;
            _fixedSurfaceRt.sizeDelta = new Vector2(128f, 128f);
            _fixedActivationSurface = fixedSurfaceGo.AddComponent<JoystickActivationSurface>();

            var fixedStickGo = new GameObject("FixedStick", typeof(RectTransform));
            fixedStickGo.transform.SetParent(fixedRootGo.transform, false);
            _fixedStick = fixedStickGo.AddComponent<OnScreenStick>();
            _fixedStick.behaviour = OnScreenStick.Behaviour.RelativePositionWithStaticOrigin;

            var fixedKnobGo = new GameObject("Knob", typeof(RectTransform));
            fixedKnobGo.transform.SetParent(fixedStickGo.transform, false);
            _fixedKnob = (RectTransform)fixedKnobGo.transform;
            _fixedKnob.sizeDelta = new Vector2(64f, 64f);

            var dynamicVisualRootGo = new GameObject("DynamicVisualRoot", typeof(RectTransform));
            dynamicVisualRootGo.transform.SetParent(_layerGo.transform, false);
            _dynamicCanvasGroup = dynamicVisualRootGo.AddComponent<CanvasGroup>();

            var dynamicBaseGo = new GameObject("DynamicBase", typeof(RectTransform));
            dynamicBaseGo.transform.SetParent(dynamicVisualRootGo.transform, false);
            _dynamicBase = (RectTransform)dynamicBaseGo.transform;
            _dynamicBase.sizeDelta = new Vector2(128f, 128f);

            var dynamicStickGo = new GameObject("DynamicStick", typeof(RectTransform));
            dynamicStickGo.transform.SetParent(dynamicVisualRootGo.transform, false);
            _dynamicStick = dynamicStickGo.AddComponent<OnScreenStick>();
            _dynamicStick.behaviour = OnScreenStick.Behaviour.ExactPositionWithDynamicOrigin;

            var dynamicKnobGo = new GameObject("Knob", typeof(RectTransform));
            dynamicKnobGo.transform.SetParent(dynamicStickGo.transform, false);
            _dynamicKnob = (RectTransform)dynamicKnobGo.transform;
            _dynamicKnob.sizeDelta = new Vector2(64f, 64f);

            var dynamicSurfaceGo = new GameObject("DynamicSurface", typeof(RectTransform), typeof(Image));
            dynamicSurfaceGo.transform.SetParent(_layerGo.transform, false);
            _dynamicActivationSurface = dynamicSurfaceGo.AddComponent<JoystickActivationSurface>();

            _touchJoystick = _layerGo.AddComponent<TouchJoystick>();

            WireSurface(_fixedActivationSurface, VirtualJoystickMode.Fixed, _touchJoystick, _fixedStick);
            WireSurface(_dynamicActivationSurface, VirtualJoystickMode.Dynamic, _touchJoystick, _dynamicStick);

            var so = new SerializedObject(_touchJoystick);
            so.FindProperty("_fixedSurface").objectReferenceValue = _fixedActivationSurface;
            so.FindProperty("_fixedCanvasGroup").objectReferenceValue = _fixedCanvasGroup;
            so.FindProperty("_fixedBase").objectReferenceValue = _fixedBase;
            so.FindProperty("_fixedKnob").objectReferenceValue = _fixedKnob;
            so.FindProperty("_fixedStick").objectReferenceValue = _fixedStick;
            so.FindProperty("_dynamicSurface").objectReferenceValue = _dynamicActivationSurface;
            so.FindProperty("_dynamicVisualRoot").objectReferenceValue = (RectTransform)dynamicVisualRootGo.transform;
            so.FindProperty("_dynamicCanvasGroup").objectReferenceValue = _dynamicCanvasGroup;
            so.FindProperty("_dynamicBase").objectReferenceValue = _dynamicBase;
            so.FindProperty("_dynamicKnob").objectReferenceValue = _dynamicKnob;
            so.FindProperty("_dynamicStick").objectReferenceValue = _dynamicStick;
            so.ApplyModifiedPropertiesWithoutUndo();

            InvokePrivate(_touchJoystick, "Awake");
            return _touchJoystick;
        }

        private static void WireSurface(JoystickActivationSurface surface, VirtualJoystickMode mode,
            TouchJoystick touchJoystick, OnScreenStick stick)
        {
            var so = new SerializedObject(surface);
            so.FindProperty("_mode").enumValueIndex = (int)mode;
            so.FindProperty("_touchJoystick").objectReferenceValue = touchJoystick;
            so.FindProperty("_stick").objectReferenceValue = stick;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, $"{target.GetType().Name} has no private method '{methodName}'.");
            method.Invoke(target, args);
        }

        /// <summary>Drives <see cref="JoystickActivationSurface.OnPointerDown"/> directly -- no
        /// EventSystem/raycast required, matching the old suite's <c>SimulatePointerDown</c>
        /// convention (identity-transform hierarchy, pressEventCamera left null).</summary>
        private static void SimulatePointerDown(JoystickActivationSurface surface, Vector2 screenPoint, int pointerId = 0)
        {
            var eventData = new PointerEventData(null) { position = screenPoint, pointerId = pointerId };
            surface.OnPointerDown(eventData);
        }

        // ==================== Awake applies persisted settings ====================

        [Test]
        public void Awake_NoGlobalState_DefaultsToScaleOneAndDynamicMode()
        {
            var joystick = CreateJoystick();

            Assert.AreEqual(Vector3.one, _fixedBase.localScale);
            Assert.AreEqual(VirtualJoystickMode.Dynamic, joystick.Mode);
        }

        [Test]
        public void Awake_AppliesPersistedJoystickSize_AsUniformScaleOnBaseKnobAndFixedSurface()
        {
            CreateGlobalStateWithJoystickSettings(size: 1.25f, mode: (int)VirtualJoystickMode.Dynamic);
            CreateJoystick();

            Assert.AreEqual(new Vector3(1.25f, 1.25f, 1f), _fixedBase.localScale);
            Assert.AreEqual(new Vector3(1.25f, 1.25f, 1f), _fixedKnob.localScale);
            Assert.AreEqual(new Vector3(1.25f, 1.25f, 1f), _fixedSurfaceRt.localScale,
                "the Fixed activation surface must scale with size -- its circular hit region tracks the visible base.");
            Assert.AreEqual(new Vector3(1.25f, 1.25f, 1f), _dynamicBase.localScale);
            Assert.AreEqual(new Vector3(1.25f, 1.25f, 1f), _dynamicKnob.localScale);
        }

        [Test]
        public void Awake_DynamicActivationRegion_NeverScales()
        {
            CreateGlobalStateWithJoystickSettings(size: 1.25f, mode: (int)VirtualJoystickMode.Dynamic);
            CreateJoystick();

            Assert.AreEqual(Vector3.one, ((RectTransform)_dynamicActivationSurface.transform).localScale,
                "the Dynamic activation region is an invisible raycast target, not visual art -- " +
                "joystick size scales only the visible base/knob, never the hit-test bounds.");
        }

        [Test]
        public void Awake_ScalesMovementRange_ByThePersistedJoystickSize_OnBothSticks()
        {
            CreateGlobalStateWithJoystickSettings(size: 0.5f, mode: (int)VirtualJoystickMode.Dynamic);
            CreateJoystick();

            Assert.AreEqual(50f, _fixedStick.movementRange, 0.001f); // 100 base x 0.5.
            Assert.AreEqual(50f, _dynamicStick.movementRange, 0.001f);
        }

        [Test]
        public void Awake_AppliesPersistedJoystickMode()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Fixed);
            var joystick = CreateJoystick();

            Assert.AreEqual(VirtualJoystickMode.Fixed, joystick.Mode);
        }

        // ==================== eligibility show/hide ====================

        [Test]
        public void Awake_BeforeGameplayActive_FixedArtStaysHidden_EvenWhenFixedIsSelected()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Fixed);
            CreateJoystick();

            Assert.AreEqual(0f, _fixedCanvasGroup.alpha,
                "the joystick must not show as interactive before GameController ever calls SetGameplayActive(true).");
            Assert.IsFalse(_fixedCanvasGroup.blocksRaycasts,
                "an invisible-but-still-raycasting Fixed surface would eat presses meant for whichever mode is actually selected.");
            Assert.IsFalse(_fixedCanvasGroup.interactable);
        }

        [Test]
        public void SetGameplayActive_True_FixedMode_ShowsFixedArt()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Fixed);
            var joystick = CreateJoystick();

            joystick.SetGameplayActive(true);

            Assert.AreEqual(1f, _fixedCanvasGroup.alpha);
            Assert.IsTrue(_fixedCanvasGroup.blocksRaycasts, "Fixed must actually be pressable once it is the visible, selected mode.");
            Assert.IsTrue(_fixedCanvasGroup.interactable);
        }

        /// <summary>Regression guard: FixedSurface is a CHILD of FixedRoot/FixedCanvasGroup, and
        /// FixedRoot draws AFTER (on top of) DynamicSurface in sibling order. Gating only alpha left
        /// the invisible Fixed circle raycast-active while Dynamic was selected -- any press landing
        /// inside that circle (which sits within the lower third) was silently swallowed by
        /// JoystickActivationSurface's own mode rejection, with uGUI never re-dispatching to
        /// DynamicSurface underneath. blocksRaycasts must go false the moment Fixed isn't the
        /// selected mode, not just alpha.</summary>
        [Test]
        public void SetGameplayActive_True_DynamicMode_KeepsFixedHidden_AndDynamicIdleHidden()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Dynamic);
            var joystick = CreateJoystick();

            joystick.SetGameplayActive(true);

            Assert.AreEqual(0f, _fixedCanvasGroup.alpha, "only the selected mode's art shows.");
            Assert.IsFalse(_fixedCanvasGroup.blocksRaycasts,
                "Fixed's raycast target must not intercept presses meant for Dynamic's surface underneath it.");
            Assert.IsFalse(_fixedCanvasGroup.interactable);
            Assert.AreEqual(0f, _dynamicCanvasGroup.alpha, "Dynamic starts hidden until the first press.");
        }

        [Test]
        public void SetGameplayActive_False_HidesFixedArt_AfterHavingBeenShown()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Fixed);
            var joystick = CreateJoystick();
            joystick.SetGameplayActive(true);

            joystick.SetGameplayActive(false);

            Assert.AreEqual(0f, _fixedCanvasGroup.alpha);
            Assert.IsFalse(_fixedCanvasGroup.blocksRaycasts, "going ineligible must also stop Fixed from intercepting presses.");
            Assert.IsFalse(_fixedCanvasGroup.interactable);
        }

        [Test]
        public void SetGameplayActive_False_CancelsAnActiveFixedPress()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Fixed);
            var joystick = CreateJoystick();
            joystick.SetGameplayActive(true);
            SimulatePointerDown(_fixedActivationSurface, Vector2.zero);
            Assert.IsTrue(joystick.IsActive, "precondition: the press must have been accepted.");

            joystick.SetGameplayActive(false);

            Assert.IsFalse(joystick.IsActive, "SetGameplayActive(false) must cancel any active interaction.");
        }

        [Test]
        public void SetGameplayActive_TrueThenFalseThenTrue_RequiresAFreshPress_DoesNotReacquireTheHeldFinger()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Fixed);
            var joystick = CreateJoystick();
            joystick.SetGameplayActive(true);
            SimulatePointerDown(_fixedActivationSurface, Vector2.zero);

            joystick.SetGameplayActive(false); // e.g. pause.
            joystick.SetGameplayActive(true);  // e.g. resume, same finger still physically down.

            Assert.IsFalse(joystick.IsActive,
                "resuming must never re-acquire a held finger -- ownership was cleared, a fresh press is required.");
        }

        [Test]
        public void OnPointerDown_WhenNotEligible_IsRejected()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Fixed);
            var joystick = CreateJoystick();
            // SetGameplayActive(true) never called -- not yet eligible.

            SimulatePointerDown(_fixedActivationSurface, Vector2.zero);

            Assert.IsFalse(joystick.IsActive);
        }

        [Test]
        public void OnPointerDown_OnTheNonSelectedModesSurface_IsRejected()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Fixed);
            var joystick = CreateJoystick();
            joystick.SetGameplayActive(true);

            // Dynamic's own surface presses while Fixed is the selected mode.
            SimulatePointerDown(_dynamicActivationSurface, Vector2.zero);

            Assert.IsFalse(joystick.IsActive);
        }

        // ==================== live SettingsChanged re-applies + mid-drag cancellation ====================

        [Test]
        public void SettingsChanged_ReappliesSizeLive_OnBaseAndKnob()
        {
            var gs = CreateGlobalStateWithJoystickSettings(size: 1.0f, mode: (int)VirtualJoystickMode.Dynamic);
            CreateJoystick();

            gs.SetJoystickSize(0.75f);

            Assert.AreEqual(new Vector3(0.75f, 0.75f, 1f), _fixedBase.localScale);
            Assert.AreEqual(new Vector3(0.75f, 0.75f, 1f), _dynamicBase.localScale);
        }

        [Test]
        public void SettingsChanged_ReappliesSizeLive_DoesNotCompoundAcrossMultipleChanges()
        {
            var gs = CreateGlobalStateWithJoystickSettings(size: 1.0f, mode: (int)VirtualJoystickMode.Dynamic);
            CreateJoystick();

            gs.SetJoystickSize(1.25f);
            gs.SetJoystickSize(0.75f);

            Assert.AreEqual(75f, _dynamicStick.movementRange, 0.001f);
        }

        [Test]
        public void SettingsChanged_ReappliesModeLive()
        {
            var gs = CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Dynamic);
            var joystick = CreateJoystick();

            gs.SetJoystickMode(VirtualJoystickMode.Fixed);

            Assert.AreEqual(VirtualJoystickMode.Fixed, joystick.Mode);
        }

        [Test]
        public void SettingsChanged_MidDrag_CancelsTheActiveInteraction_BeforeApplyingTheChange()
        {
            var gs = CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Fixed);
            var joystick = CreateJoystick();
            joystick.SetGameplayActive(true);
            SimulatePointerDown(_fixedActivationSurface, Vector2.zero);
            Assert.IsTrue(joystick.IsActive, "precondition: the press must have been accepted.");

            gs.SetJoystickSize(1.25f);

            Assert.IsFalse(joystick.IsActive,
                "a size change mid-drag must cancel the active interaction -- resizing under a held finger would jump the knob's apparent position.");
        }

        [Test]
        public void OnDestroy_UnsubscribesFromSettingsChanged_NoExceptionOnLaterChange()
        {
            var gs = CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Dynamic);
            CreateJoystick();

            UnityEngine.Object.DestroyImmediate(_layerGo);
            _layerGo = null;

            Assert.DoesNotThrow(() => gs.SetJoystickSize(1.1f));
        }

        // ==================== Dynamic edge nudge derives from the live base rect ====================

        /// <summary>
        /// Derivation guard (not a value pin): the Dynamic-mode edge nudge must size its clamp square
        /// from the live base RectTransform, so a future base-art resize propagates automatically instead
        /// of disagreeing with a frozen constant. Authoring the base at a deliberately non-standard
        /// 200 px makes the derivation observable -- its half-extent (100) is distinct from the authored
        /// 128/2 = 64 the nudge previously used. The small safe region guarantees the resized base always
        /// overhangs an edge, so the two candidate half-extents can never coincide on a zero nudge. The
        /// applied nudge and the safe rect are recovered from the same conversions the production path
        /// used, so the assertion holds regardless of the headless canvas coordinate frame.
        /// </summary>
        [Test]
        public void NotifyAcquired_DynamicNudge_HalfExtentDerivesFromLiveBaseRect_NotAConstant()
        {
            CreateGlobalStateWithJoystickSettings(size: 1f, mode: (int)VirtualJoystickMode.Dynamic);
            var joystick = CreateJoystick();

            _dynamicBase.anchorMin = _dynamicBase.anchorMax = new Vector2(0.5f, 0.5f);
            _dynamicBase.sizeDelta = new Vector2(200f, 200f); // half-extent 100, unlike the authored 128/2 = 64.

            // The rig leaves _safeRegion unwired; wire a region smaller than either candidate half-extent
            // so the resized base always overhangs an edge (a nonzero, discriminating nudge).
            var safeRegionGo = new GameObject("SafeRegion", typeof(RectTransform));
            safeRegionGo.transform.SetParent(_layerGo.transform, false);
            var safeRegionRt = (RectTransform)safeRegionGo.transform;
            safeRegionRt.anchorMin = safeRegionRt.anchorMax = new Vector2(0.5f, 0.5f);
            safeRegionRt.pivot = new Vector2(0.5f, 0.5f);
            safeRegionRt.sizeDelta = new Vector2(40f, 40f);
            safeRegionRt.anchoredPosition = Vector2.zero;

            var so = new SerializedObject(joystick);
            so.FindProperty("_safeRegion").objectReferenceValue = safeRegionRt;
            so.ApplyModifiedPropertiesWithoutUndo();

            var pressScreenPoint = new Vector2(300f, 220f);
            var eventData = new PointerEventData(null) { position = pressScreenPoint };
            joystick.NotifyAcquired(VirtualJoystickMode.Dynamic, eventData);

            // NotifyAcquired set _dynamicBase.anchoredPosition = pressLocal + nudge in DynamicVisualRoot
            // local space; recover the applied nudge via the same screen-to-local conversion.
            var dynamicVisualRoot = (RectTransform)_dynamicBase.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                dynamicVisualRoot, pressScreenPoint, null, out Vector2 pressLocal);
            Vector2 appliedNudge = _dynamicBase.anchoredPosition - pressLocal;

            var computeSafeRect = typeof(TouchJoystick).GetMethod(
                "ComputeSafeRectInDynamicLocalSpace", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(computeSafeRect, "TouchJoystick has no private method 'ComputeSafeRectInDynamicLocalSpace'.");
            var safeRect = (Rect)computeSafeRect.Invoke(joystick, new object[] { null });

            Vector2 fromLiveRect = JoystickNudgeMath.ComputeNudge(pressLocal, 200f * 0.5f, safeRect);
            Vector2 fromAuthoredConstant = JoystickNudgeMath.ComputeNudge(pressLocal, JoystickGeometry.BaseDiameterPx * 0.5f, safeRect);

            Assert.Greater((fromLiveRect - fromAuthoredConstant).magnitude, 1f,
                "the resized base must make the derivation observable -- otherwise the check below would pass vacuously.");
            Assert.AreEqual(fromLiveRect.x, appliedNudge.x, 1e-3f,
                "the Dynamic nudge half-extent must follow the live base rect (200/2 = 100 at scale 1), not the authored 128/2 = 64.");
            Assert.AreEqual(fromLiveRect.y, appliedNudge.y, 1e-3f,
                "the Dynamic nudge half-extent must follow the live base rect (200/2 = 100 at scale 1), not the authored 128/2 = 64.");
        }
    }
}
