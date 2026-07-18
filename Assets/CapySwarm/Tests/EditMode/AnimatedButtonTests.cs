namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.UI;
    using CapySwarm.Validation;

    /// <summary>
    /// <see cref="AnimatedButton"/> — press/release scale targets, submit pulse, disabled no-op and
    /// disabled styling, exit-while-pressed cancellation, OnDisable reset, Reduced Motion snapping,
    /// owner-styled degrade, and HapticsEnabled gating. All driven directly through the public
    /// handler methods (no EventSystem/raycast needed — every handler is a plain interface method).
    ///
    /// Awake/OnEnable are invoked explicitly rather than relied on to fire from GameObject
    /// construction: Unity's headless batchmode EditMode test runner does not reliably invoke them
    /// for a freshly added MonoBehaviour (same caveat BottomNavBarTests/VirtualJoystickSettingsTests
    /// call out). The scale tween's Update loop is driven the same way — <see cref="AdvanceTween"/>
    /// forces <c>_scaleElapsed</c> past the current phase's duration via reflection before invoking
    /// Update once, so each phase completes deterministically in exactly one call regardless of
    /// EditMode's real (unreliable, often-zero) unscaled delta time between test statements.
    ///
    /// Follows GlobalStateTests'/AnimationSettingsFoundationTests' SetUp/TearDown convention (real
    /// GlobalState singleton + redirected SavePathProvider) since HapticsHelper.SafeVibrate and
    /// AnimationSettings.ShouldAnimate both touch GlobalState.Instance.State, which triggers a real
    /// SaveService.Load()/Save() the moment a GlobalState component's Awake/State getter runs or a
    /// Set* wrapper is called — this must never touch the real save file from a unit test.
    /// </summary>
    [TestFixture]
    public sealed class AnimatedButtonTests
    {
        private string _tempDir;
        private GameObject _go;
        private GameObject _globalStateGo;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            HapticsHelper.ResetTestObservations();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_animatedbutton_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) UnityEngine.Object.DestroyImmediate(_go);
            if (_globalStateGo != null) UnityEngine.Object.DestroyImmediate(_globalStateGo);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            HapticsHelper.ResetTestObservations();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        // ==================== fixture builders ====================

        private (AnimatedButton animated, Button button, GlowPanel panel) CreateButton(bool ownerStyled = false, bool interactable = true)
        {
            _go = new GameObject("AnimatedButtonHost", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(GlowPanel), typeof(Button), typeof(AnimatedButton));

            var panel = _go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None);

            var button = _go.GetComponent<Button>();
            button.targetGraphic = _go.GetComponent<Image>();
            button.interactable = interactable;

            var animated = _go.GetComponent<AnimatedButton>();
            if (ownerStyled)
            {
                var so = new SerializedObject(animated);
                so.FindProperty("_ownerStyled").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            InvokePrivate(animated, "Awake");
            InvokePrivate(animated, "OnEnable");
            return (animated, button, panel);
        }

        private GlobalState CreateGlobalState()
        {
            _globalStateGo = new GameObject("GlobalStateHost");
            var state = _globalStateGo.AddComponent<GlobalState>();
            _ = state.State; // force EnsureInitialized — Awake is not reliable in headless EditMode.
            return state;
        }

        // ==================== reflection helpers ====================

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, $"{target.GetType().Name} has no private method '{methodName}'.");
            method.Invoke(target, args);
        }

        private static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name} has no private field '{name}'.");
            field.SetValue(target, value);
        }

        private static T GetField<T>(object target, string name)
        {
            var field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name} has no private field '{name}'.");
            return (T)field.GetValue(target);
        }

        /// <summary>Forces the current scale phase to its end in exactly one Update() call: sets the
        /// internal elapsed-time field to a value guaranteed to clear the phase's duration (whatever
        /// it is) BEFORE Update() adds EditMode's own, often-zero-or-unreliable unscaledDeltaTime, so
        /// completion never depends on real frame timing.</summary>
        private static void AdvanceTween(AnimatedButton animated)
        {
            SetField(animated, "_scaleElapsed", 999f);
            InvokePrivate(animated, "Update");
        }

        private static float ScaleX(GameObject go) => go.transform.localScale.x;

        private static bool InvokeOptionalReferenceRule(Component component, string propertyName)
        {
            var method = typeof(AssetAudit).GetMethod(
                "IsKnownOptionalReference",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "AssetAudit has no private IsKnownOptionalReference rule.");
            return (bool)method.Invoke(null, new object[] { component, propertyName });
        }

        // ==================== press / release scale targets ====================

        [Test]
        public void OnPointerDown_AppliesPressedStyleImmediately_ScaleUnchangedUntilTick()
        {
            var (animated, _, panel) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null));

            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Pressed)));
            Assert.AreEqual(1f, ScaleX(_go), 0.0001f, "scale must not jump before the tween has ticked");
            Assert.AreEqual(HapticsHelper.LightMs, HapticsHelper.LastAllowedVibrationMs);
        }

        [Test]
        public void OnPointerDown_HeldPastPressDuration_ParksAtPressScale()
        {
            var (animated, _, panel) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null));
            AdvanceTween(animated); // completes Press; still held, so it parks rather than releasing.

            Assert.AreEqual(0.95f, ScaleX(_go), 0.0001f);
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Pressed)));
            Assert.IsTrue(GetField<bool>(animated, "_isPressed"));
        }

        [Test]
        public void OnPointerUp_AfterHeldPress_ReleasesThroughOvershootThenSettlesAtBaseScale()
        {
            var (animated, _, panel) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null));
            AdvanceTween(animated); // Press -> parked at 0.95, held.

            animated.OnPointerUp(new PointerEventData(null));

            // PointerUp restyles immediately (pointer is still over the button from PointerDown).
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Hover)));
            Assert.IsFalse(GetField<bool>(animated, "_isPressed"));

            AdvanceTween(animated); // Overshoot -> 1.05.
            Assert.AreEqual(1.05f, ScaleX(_go), 0.0001f);

            AdvanceTween(animated); // Settle -> exactly base scale.
            Assert.AreEqual(1f, ScaleX(_go), 0.0001f);
        }

        [Test]
        public void ScalePhases_PreserveAuthoredRaycastFootprint_AndDisableRestoresPadding()
        {
            var (animated, button, _) = CreateButton();
            var rectTransform = (RectTransform)_go.transform;
            rectTransform.sizeDelta = new Vector2(240f, 80f);
            rectTransform.pivot = new Vector2(0.2f, 0.75f);
            rectTransform.localScale = new Vector3(1.4f, 0.8f, 1f);

            var graphic = button.targetGraphic;
            var basePadding = new Vector4(-7f, 4f, 12f, -3f);
            graphic.raycastPadding = basePadding;
            animated.RefreshBaseScale();

            Vector4 expectedEdges = GetScaledRaycastEdges(rectTransform, graphic);

            animated.OnPointerDown(new PointerEventData(null));
            AdvanceTween(animated); // parked at 0.95.
            AssertRaycastEdges(expectedEdges, GetScaledRaycastEdges(rectTransform, graphic));

            animated.OnPointerUp(new PointerEventData(null));
            AdvanceTween(animated); // overshoot at 1.05.
            AssertRaycastEdges(expectedEdges, GetScaledRaycastEdges(rectTransform, graphic));

            InvokePrivate(animated, "OnDisable");
            Assert.AreEqual(new Vector3(1.4f, 0.8f, 1f), rectTransform.localScale);
            Assert.AreEqual(basePadding, graphic.raycastPadding);
            AssertRaycastEdges(expectedEdges, GetScaledRaycastEdges(rectTransform, graphic));
        }

        private static Vector4 GetScaledRaycastEdges(RectTransform rectTransform, Graphic graphic)
        {
            Rect rect = rectTransform.rect;
            Vector4 padding = graphic.raycastPadding;
            Vector3 scale = rectTransform.localScale;
            return new Vector4(
                (rect.xMin + padding.x) * scale.x,
                (rect.yMin + padding.y) * scale.y,
                (rect.xMax - padding.z) * scale.x,
                (rect.yMax - padding.w) * scale.y);
        }

        private static void AssertRaycastEdges(Vector4 expected, Vector4 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 0.0001f, "left raycast edge moved");
            Assert.AreEqual(expected.y, actual.y, 0.0001f, "bottom raycast edge moved");
            Assert.AreEqual(expected.z, actual.z, 0.0001f, "right raycast edge moved");
            Assert.AreEqual(expected.w, actual.w, 0.0001f, "top raycast edge moved");
        }

        // ==================== submit pulse ====================

        [Test]
        public void OnSubmit_AutoReleases_PulsesThroughFullCycleAndFiresOneHaptic()
        {
            var (animated, _, panel) = CreateButton();

            animated.OnSubmit(new BaseEventData(null));

            // No real hold: isPressed already false, so nothing waits on a PointerUp.
            Assert.IsFalse(GetField<bool>(animated, "_isPressed"));
            Assert.AreEqual(HapticsHelper.LightMs, HapticsHelper.LastAllowedVibrationMs);

            AdvanceTween(animated); // Press completes -> chains straight into Overshoot.
            Assert.AreEqual(0.95f, ScaleX(_go), 0.0001f);
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Normal)));

            AdvanceTween(animated); // Overshoot -> 1.05.
            Assert.AreEqual(1.05f, ScaleX(_go), 0.0001f);

            AdvanceTween(animated); // Settle -> base.
            Assert.AreEqual(1f, ScaleX(_go), 0.0001f);
        }

        // ==================== disabled no-op / disabled style ====================

        [Test]
        public void DisabledButton_StartsWithDisabledStyleAppliedAutomatically()
        {
            var (_, _, panel) = CreateButton(interactable: false);

            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Disabled)));
        }

        [Test]
        public void DisabledButton_AllHandlersNoOp()
        {
            var (animated, _, panel) = CreateButton(interactable: false);

            animated.OnPointerDown(new PointerEventData(null));
            animated.OnPointerUp(new PointerEventData(null));
            animated.OnPointerEnter(new PointerEventData(null));
            animated.OnPointerExit(new PointerEventData(null));
            animated.OnSelect(new BaseEventData(null));
            animated.OnDeselect(new BaseEventData(null));
            animated.OnSubmit(new BaseEventData(null));

            Assert.AreEqual(1f, ScaleX(_go), 0.0001f);
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Disabled)));
            Assert.IsNull(HapticsHelper.LastAllowedVibrationMs);
        }

        [Test]
        public void InteractableGoesFalseMidHold_CancelsPressAndSnapsToDisabledStyle()
        {
            var (animated, button, panel) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null));
            AdvanceTween(animated); // parked mid-press at 0.95.

            button.interactable = false;
            InvokePrivate(animated, "Update"); // polls Button.interactable once a frame.

            Assert.AreEqual(1f, ScaleX(_go), 0.0001f);
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Disabled)));
            Assert.IsFalse(GetField<bool>(animated, "_isPressed"));
        }

        // ==================== exit-while-pressed / OnDisable ====================

        [Test]
        public void PointerExit_WhilePressed_CancelsToNormalNotHover_AndReleasesScale()
        {
            var (animated, _, panel) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null));
            AdvanceTween(animated); // parked at press scale, held.

            animated.OnPointerExit(new PointerEventData(null));

            // Pointer left before restyling, so resting state resolves to Normal, not Hover — the
            // no-stuck-state case never leaves a pressed/hover look on a button nothing is touching.
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Normal)));
            Assert.IsFalse(GetField<bool>(animated, "_isPressed"));

            AdvanceTween(animated); // Overshoot.
            AdvanceTween(animated); // Settle.
            Assert.AreEqual(1f, ScaleX(_go), 0.0001f, "must never strand the button shrunken");
        }

        [Test]
        public void OnDisable_MidPress_ResetsScaleAndStyleInstantly()
        {
            var (animated, _, panel) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null));
            AdvanceTween(animated); // parked at press scale, held.

            InvokePrivate(animated, "OnDisable");

            Assert.AreEqual(1f, ScaleX(_go), 0.0001f);
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Normal)));
            Assert.IsFalse(GetField<bool>(animated, "_isPressed"));
        }

        /// <summary>Regression for the disable->re-enable stale-Hover bug: OnPointerExit/OnDeselect
        /// both early-return while !IsInteractable (same guard as every handler here), so a pointer
        /// that leaves — or a focus that moves on — WHILE this button is disabled would never clear
        /// _isPointerOver/_isSelected through the normal exit path. TrackInteractableChanges going
        /// disabled is the only place left that can clear them; without that fix, re-enabling would
        /// resolve straight back to Hover even though nothing is actually still over/focusing it.</summary>
        [Test]
        public void DisableReenableCycle_ClearsStalePointerOverAndSelected_CannotRestoreHoverState()
        {
            var (animated, button, panel) = CreateButton();

            animated.OnPointerEnter(new PointerEventData(null)); // pointer enters while enabled.
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Hover)));

            button.interactable = false;
            InvokePrivate(animated, "Update"); // TrackInteractableChanges -> Disabled.

            // The pointer physically leaves while disabled — OnPointerExit itself no-ops here (guarded
            // by !IsInteractable, same as every other handler), so this must NOT be what clears
            // _isPointerOver; only the disable branch above can.
            animated.OnPointerExit(new PointerEventData(null));

            button.interactable = true;
            InvokePrivate(animated, "Update"); // re-enable.

            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Normal)),
                "re-enabling must resolve to Normal, not a stale Hover carried across the disable/exit-while-disabled window");
            Assert.IsFalse(GetField<bool>(animated, "_isPointerOver"));
            Assert.IsFalse(GetField<bool>(animated, "_isSelected"));
        }

        // ==================== left-button-only guard ====================

        [Test]
        public void OnPointerDown_RightClick_DoesNotAnimateRestyleOrHaptic()
        {
            var (animated, _, panel) = CreateButton();
            var styleBefore = panel.CurrentStyle;

            var rightDown = new PointerEventData(null) { button = PointerEventData.InputButton.Right };
            animated.OnPointerDown(rightDown);

            Assert.IsTrue(panel.CurrentStyle.Equals(styleBefore), "a right-click must not restyle to Pressed");
            Assert.AreEqual(1f, ScaleX(_go), 0.0001f, "a right-click must not start the press scale tween");
            Assert.IsNull(HapticsHelper.LastAllowedVibrationMs, "a right-click must not fire haptics");
            Assert.IsFalse(GetField<bool>(animated, "_isPressed"));
        }

        [Test]
        public void OnPointerUp_RightClick_DoesNotEndAnInProgressLeftPress()
        {
            var (animated, _, _) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null)); // real left press begins.
            AdvanceTween(animated); // parked mid-press, held.

            var rightUp = new PointerEventData(null) { button = PointerEventData.InputButton.Right };
            animated.OnPointerUp(rightUp);

            Assert.IsTrue(GetField<bool>(animated, "_isPressed"),
                "a right-button pointer-up must not end an in-progress left-button press");
            Assert.AreEqual(0.95f, ScaleX(_go), 0.0001f, "the held left press must still be parked at press scale");
        }

        // ==================== reduced motion ====================

        [Test]
        public void ReducedMotion_PressSnapsInstantly_StillAppliesPressedStyle_ThenReleaseSnapsToBase()
        {
            var globalState = CreateGlobalState();
            globalState.State.ReducedMotionMode = true;
            var (animated, _, panel) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null));

            // Zero-duration tween resolves synchronously inside OnPointerDown — no Update() tick
            // needed — yet the pressed style still applied (motion is eliminated, not feedback).
            Assert.AreEqual(0.95f, ScaleX(_go), 0.0001f);
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Pressed)));
            Assert.AreEqual(HapticsHelper.LightMs, HapticsHelper.LastAllowedVibrationMs);

            animated.OnPointerUp(new PointerEventData(null));

            // Overshoot and settle both also resolve to zero duration and chain synchronously.
            Assert.AreEqual(1f, ScaleX(_go), 0.0001f);
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Hover)));
        }

        // ==================== owner-styled degrade ====================

        [Test]
        public void OwnerStyled_NeverTouchesGlowPanel_ButScaleAndHapticsStillAnimate()
        {
            var (animated, _, panel) = CreateButton(ownerStyled: true);
            var styleBeforePress = panel.CurrentStyle;

            animated.OnPointerDown(new PointerEventData(null));

            Assert.IsTrue(panel.CurrentStyle.Equals(styleBeforePress), "owner-styled buttons must never receive AnimatedButton's own GlowPanel styling");
            Assert.AreEqual(HapticsHelper.LightMs, HapticsHelper.LastAllowedVibrationMs);

            AdvanceTween(animated); // scale still animates even though styling is skipped.
            Assert.AreEqual(0.95f, ScaleX(_go), 0.0001f);

            animated.OnPointerUp(new PointerEventData(null));
            AdvanceTween(animated);
            AdvanceTween(animated);
            Assert.AreEqual(1f, ScaleX(_go), 0.0001f);
            Assert.IsTrue(panel.CurrentStyle.Equals(styleBeforePress));
        }

        [Test]
        public void AssetAudit_GlowReferenceIsOptionalOnlyForButtonsWithoutGlowPanel()
        {
            _go = new GameObject("PlainButton", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Button), typeof(AnimatedButton));
            var animated = _go.GetComponent<AnimatedButton>();

            Assert.IsTrue(InvokeOptionalReferenceRule(animated, "_glowPanel"),
                "plain scale/haptics-only buttons must allow an intentionally null glow reference");
            Assert.IsFalse(InvokeOptionalReferenceRule(animated, "_ownerStyled"),
                "the exception must remain field-specific");

            _go.AddComponent<GlowPanel>();

            Assert.IsFalse(InvokeOptionalReferenceRule(animated, "_glowPanel"),
                "a styled button with a GlowPanel must not be exempt from missing-reference auditing");
        }

        // ==================== haptics gating ====================

        [Test]
        public void HapticsDisabledInSettings_BlocksVibration_ButPressedStyleStillApplies()
        {
            var globalState = CreateGlobalState();
            globalState.State.HapticsEnabled = false;
            var (animated, _, panel) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null));

            Assert.IsNull(HapticsHelper.LastAllowedVibrationMs);
            Assert.IsTrue(panel.CurrentStyle.Equals(StyleFactory.ButtonStyle(ButtonVisualState.Pressed)));
        }

        [Test]
        public void HapticsEnabledInSettings_AllowsVibration()
        {
            var globalState = CreateGlobalState();
            globalState.State.HapticsEnabled = true;
            var (animated, _, _) = CreateButton();

            animated.OnPointerDown(new PointerEventData(null));

            Assert.AreEqual(HapticsHelper.LightMs, HapticsHelper.LastAllowedVibrationMs);
        }
    }
}
