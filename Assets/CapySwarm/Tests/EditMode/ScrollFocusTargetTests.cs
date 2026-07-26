namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;
    using CapySwarm.UI;

    [TestFixture]
    public sealed class ScrollFocusTargetTests
    {
        private readonly List<GameObject> _roots = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _roots.Count - 1; i >= 0; i--)
            {
                if (_roots[i] != null)
                    UnityEngine.Object.DestroyImmediate(_roots[i]);
            }
            _roots.Clear();
        }

        [Test]
        public void SelectAndDeselect_ToggleBuilderAuthoredIndicator()
        {
            ScrollFocusTarget target = CreateTarget(out GameObject indicator);
            Assert.That(indicator.activeSelf, Is.False);

            target.OnSelect(new BaseEventData(null));
            Assert.That(indicator.activeSelf, Is.True);

            target.OnDeselect(new BaseEventData(null));
            Assert.That(indicator.activeSelf, Is.False);
        }

        [Test]
        public void Select_WithActiveOwnerAndUnavailableLayout_IsSafeAndShowsIndicator()
        {
            GameObject ownerObject = Track(new GameObject("Owner", typeof(RectTransform)));
            CappedScrollPanel owner = ownerObject.AddComponent<CappedScrollPanel>();
            ScrollFocusTarget target = CreateTarget(out GameObject indicator);
            SetPrivateField(target, "_owner", owner);

            Assert.DoesNotThrow(() => target.OnSelect(new BaseEventData(null)));
            Assert.That(indicator.activeSelf, Is.True);
        }

        [Test]
        public void OptionalGlowStyles_SelectAppliesFocusedAndDeselectRestoresRest()
        {
            GlowStyle restStyle = CreateStyle(new Color(0.1f, 0.12f, 0.15f, 1f), Color.gray);
            GlowStyle focusedStyle = CreateStyle(new Color(0.1f, 0.12f, 0.15f, 1f), Color.cyan);
            ScrollFocusTarget target = CreateStyledTarget(
                restStyle,
                focusedStyle,
                out GlowPanel glowPanel,
                out _);

            target.OnSelect(new BaseEventData(null));
            Assert.That(glowPanel.CurrentStyle, Is.EqualTo(focusedStyle));

            target.OnDeselect(new BaseEventData(null));
            Assert.That(glowPanel.CurrentStyle, Is.EqualTo(restStyle));
        }

        [Test]
        public void RepeatedSelect_KeepsIndicatorAndFocusedStyleStable()
        {
            GlowStyle restStyle = CreateStyle(Color.black, Color.gray);
            GlowStyle focusedStyle = CreateStyle(Color.black, Color.cyan);
            ScrollFocusTarget target = CreateStyledTarget(
                restStyle,
                focusedStyle,
                out GlowPanel glowPanel,
                out GameObject indicator);

            target.OnSelect(new BaseEventData(null));
            target.OnSelect(new BaseEventData(null));

            Assert.That(indicator.activeSelf, Is.True);
            Assert.That(glowPanel.CurrentStyle, Is.EqualTo(focusedStyle));
        }

        [Test]
        public void NullOptionalReferences_SelectAndDeselectAreNoOpsWithoutExceptions()
        {
            GameObject root = Track(new GameObject("Target", typeof(RectTransform)));
            ScrollFocusTarget target = root.AddComponent<ScrollFocusTarget>();

            Assert.DoesNotThrow(() => target.OnSelect(new BaseEventData(null)));
            Assert.DoesNotThrow(() => target.OnDeselect(new BaseEventData(null)));
        }

        [Test]
        public void DisabledOwner_SelectStillShowsIndicatorWithoutAttemptingReveal()
        {
            GameObject ownerObject = Track(new GameObject("Owner", typeof(RectTransform)));
            CappedScrollPanel owner = ownerObject.AddComponent<CappedScrollPanel>();
            owner.enabled = false;
            ScrollFocusTarget target = CreateTarget(out GameObject indicator);
            SetPrivateField(target, "_owner", owner);

            Assert.DoesNotThrow(() => target.OnSelect(new BaseEventData(null)));
            Assert.That(indicator.activeSelf, Is.True);
        }

        [Test]
        public void DisableWhileSelected_ClearsIndicatorAndRestoresStyle()
        {
            GlowStyle restStyle = CreateStyle(Color.black, Color.gray);
            GlowStyle focusedStyle = CreateStyle(Color.black, Color.cyan);
            ScrollFocusTarget target = CreateStyledTarget(
                restStyle,
                focusedStyle,
                out GlowPanel glowPanel,
                out GameObject indicator);
            target.OnSelect(new BaseEventData(null));

            InvokePrivate(target, "OnDisable");
            target.enabled = false;

            Assert.That(indicator.activeSelf, Is.False);
            Assert.That(glowPanel.CurrentStyle, Is.EqualTo(restStyle));
        }

        [Test]
        public void AssetAudit_GlowReferenceIsOptionalOnlyWhenGlowStylesAreDisabled()
        {
            ScrollFocusTarget target = CreateTarget(out _);

            Assert.IsTrue(InvokeOptionalReferenceRule(target, "_glowPanel"),
                "focus targets that only reveal and show indicators may leave glow styling unwired");
            Assert.IsTrue(InvokeOptionalReferenceRule(target, "_owner"),
                "focus targets outside capped panels do not need a reveal owner");

            var serialized = new UnityEditor.SerializedObject(target);
            serialized.FindProperty("_applyGlowStyles").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.IsFalse(InvokeOptionalReferenceRule(target, "_glowPanel"),
                "styled focus targets must retain missing-reference auditing for their GlowPanel");
        }

        [Test]
        public void AssetAudit_OwnerReferenceIsRequiredInsideCappedPanelHierarchy()
        {
            GameObject panelObject = Track(new GameObject("Panel", typeof(RectTransform)));
            panelObject.AddComponent<CappedScrollPanel>();
            ScrollFocusTarget target = CreateTarget(out _);
            target.transform.SetParent(panelObject.transform, false);

            Assert.IsFalse(InvokeOptionalReferenceRule(target, "_owner"),
                "a capped-panel target must not hide a missing reveal-owner reference");
        }

        private ScrollFocusTarget CreateTarget(out GameObject indicator)
        {
            GameObject root = Track(new GameObject("Target", typeof(RectTransform)));
            root.SetActive(false);
            indicator = new GameObject("FocusIndicator");
            indicator.transform.SetParent(root.transform, false);
            indicator.SetActive(true);
            ScrollFocusTarget target = root.AddComponent<ScrollFocusTarget>();
            SetPrivateField(target, "_focusIndicator", indicator);
            root.SetActive(true);
            InvokePrivate(target, "OnEnable");
            return target;
        }

        private ScrollFocusTarget CreateStyledTarget(
            GlowStyle restStyle,
            GlowStyle focusedStyle,
            out GlowPanel glowPanel,
            out GameObject indicator)
        {
            GameObject root = Track(new GameObject(
                "StyledTarget",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image)));
            root.SetActive(false);
            glowPanel = root.AddComponent<GlowPanel>();
            glowPanel.ApplyStyle(restStyle);
            indicator = new GameObject("FocusIndicator");
            indicator.transform.SetParent(root.transform, false);
            indicator.SetActive(true);
            ScrollFocusTarget target = root.AddComponent<ScrollFocusTarget>();
            SetPrivateField(target, "_focusIndicator", indicator);
            SetPrivateField(target, "_glowPanel", glowPanel);
            SetPrivateField(target, "_applyGlowStyles", true);
            SetPrivateField(target, "_restStyle", restStyle);
            SetPrivateField(target, "_focusedStyle", focusedStyle);
            root.SetActive(true);
            InvokePrivate(target, "OnEnable");
            return target;
        }

        private static GlowStyle CreateStyle(Color fill, Color accent)
        {
            GlowStyle style = GlowStyle.None;
            style.Fill = fill;
            style.BorderColor = accent;
            style.GlowColor = accent;
            return style;
        }

        private GameObject Track(GameObject gameObject)
        {
            _roots.Add(gameObject);
            return gameObject;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(
                fieldName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing field {fieldName}.");
            field.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            var method = target.GetType().GetMethod(
                methodName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"Missing method {methodName}.");
            method.Invoke(target, null);
        }

        private static bool InvokeOptionalReferenceRule(Component component, string propertyName)
        {
            var method = typeof(CapySwarm.Validation.AssetAudit).GetMethod(
                "IsKnownOptionalReference",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(method, Is.Not.Null, "AssetAudit has no private IsKnownOptionalReference rule.");
            return (bool)method.Invoke(null, new object[] { component, propertyName });
        }
    }
}
