namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;
    using CapySwarm.UI;

    [TestFixture]
    public sealed class CappedScrollPanelTests
    {
        private const float MaxWidth = MenuSurfaceLayout.SettingsMaxWidth;
        private const float ContentHeight = 500f;
        private const float ChromeHeight = 120f;
        private const float MinimumViewport = 44f;
        private static readonly Vector2 Bleed = new Vector2(20f, 30f);

        [Test]
        public void MenuSurfaceLayout_UsesTheAcceptedAuthoredMetrics()
        {
            Assert.That(MenuSurfaceLayout.SmallGap, Is.EqualTo(12f));
            Assert.That(MenuSurfaceLayout.SectionGap, Is.EqualTo(20f));
            Assert.That(MenuSurfaceLayout.MajorGap, Is.EqualTo(32f));
            Assert.That(MenuSurfaceLayout.SafeEdgeMargin, Is.EqualTo(32f));
            Assert.That(MenuSurfaceLayout.FocusRevealMargin, Is.EqualTo(8f));
            Assert.That(MenuSurfaceLayout.SettingsMaxWidth, Is.EqualTo(600f));
            Assert.That(MenuSurfaceLayout.ResultsMaxWidth, Is.EqualTo(840f));
            Assert.That(MenuSurfaceLayout.ControlHeight, Is.EqualTo(64f));
            Assert.That(MenuSurfaceLayout.SkinCardWidth, Is.EqualTo(480f));
            Assert.That(MenuSurfaceLayout.SkinCardHeight, Is.EqualTo(220f));
            Assert.That(MenuSurfaceLayout.SkinGridGap, Is.EqualTo(20f));
        }

        [Test]
        public void CalculateLayout_ContentFits_UsesPreferredHeightAndDisablesOverflow()
        {
            CappedScrollPanel.LayoutMetrics result = Calculate(1080f, 1920f, ContentHeight);

            Assert.That(result.PanelWidth, Is.EqualTo(MaxWidth));
            Assert.That(result.PanelHeight, Is.EqualTo(680f));
            Assert.That(result.ViewportHeight, Is.EqualTo(ContentHeight));
            Assert.That(result.Overflows, Is.False);
        }

        [Test]
        public void CalculateLayout_ContentOverflows_CapsPanelAndAssignsRemainingViewport()
        {
            CappedScrollPanel.LayoutMetrics result = Calculate(1080f, 700f, 900f);

            Assert.That(result.PanelHeight, Is.EqualTo(636f));
            Assert.That(result.ViewportHeight, Is.EqualTo(456f));
            Assert.That(result.Overflows, Is.True);
        }

        [Test]
        public void CalculateLayout_NarrowSafeRegion_ReservesBothEdgeMargins()
        {
            CappedScrollPanel.LayoutMetrics result = Calculate(520f, 1920f, ContentHeight);

            Assert.That(result.PanelWidth, Is.EqualTo(456f));
        }

        [Test]
        public void CalculateLayout_WideSafeRegion_CapsWidthAtSurfaceMaximum()
        {
            CappedScrollPanel.LayoutMetrics result = Calculate(1600f, 1920f, ContentHeight);

            Assert.That(result.PanelWidth, Is.EqualTo(MaxWidth));
        }

        [Test]
        public void CalculateLayout_TallAspect_DoesNotStretchPastPreferredContent()
        {
            CappedScrollPanel.LayoutMetrics result = Calculate(1080f, 2340f, ContentHeight);

            Assert.That(result.PanelHeight, Is.EqualTo(680f));
            Assert.That(result.ViewportHeight, Is.EqualTo(ContentHeight));
        }

        [Test]
        public void CalculateLayout_GlowBleedIsIncludedOnBothVerticalEdges()
        {
            CappedScrollPanel.LayoutMetrics noBleed = CappedScrollPanel.CalculateLayout(
                1080f, 1920f, MaxWidth, ContentHeight, ChromeHeight, Vector2.zero,
                MenuSurfaceLayout.SafeEdgeMargin, MinimumViewport);
            CappedScrollPanel.LayoutMetrics withBleed = Calculate(1080f, 1920f, ContentHeight);

            Assert.That(withBleed.PanelHeight - noBleed.PanelHeight, Is.EqualTo(Bleed.y * 2f));
            Assert.That(withBleed.ViewportHeight, Is.EqualTo(noBleed.ViewportHeight));
        }

        [Test]
        public void CalculateLayout_CrampedSafeRegion_PreservesMinimumViewport()
        {
            CappedScrollPanel.LayoutMetrics result = Calculate(1080f, 180f, ContentHeight);

            Assert.That(result.PanelHeight, Is.EqualTo(116f));
            Assert.That(result.ViewportHeight, Is.EqualTo(MinimumViewport));
            Assert.That(result.Overflows, Is.True);
        }

        [Test]
        public void CalculateLayout_RepeatedWithSameInputs_IsStable()
        {
            CappedScrollPanel.LayoutMetrics first = Calculate(1080f, 700f, 900f);
            CappedScrollPanel.LayoutMetrics second = Calculate(1080f, 700f, 900f);

            Assert.That(second.PanelWidth, Is.EqualTo(first.PanelWidth));
            Assert.That(second.PanelHeight, Is.EqualTo(first.PanelHeight));
            Assert.That(second.ViewportHeight, Is.EqualTo(first.ViewportHeight));
            Assert.That(second.Overflows, Is.EqualTo(first.Overflows));
        }

        [Test]
        public void RefreshLayout_PreservesOverflowPositionThenResetsTopOnFitTransition()
        {
            GameObject safeObject = CreateLayoutFixture(
                out CappedScrollPanel panel,
                out ScrollRect scrollRect,
                out LayoutElement scrollContentLayout);
            try
            {
                InvokePrivate(panel, "RefreshLayout");
                Assert.That(scrollRect.vertical, Is.True);

                scrollRect.verticalNormalizedPosition = 0.37f;
                ((RectTransform)safeObject.transform).sizeDelta = new Vector2(1080f, 600f);
                InvokePrivate(panel, "RefreshLayout");

                Assert.That(scrollRect.vertical, Is.True);
                Assert.That(scrollRect.verticalNormalizedPosition, Is.EqualTo(0.37f).Within(0.0001f));

                scrollContentLayout.preferredHeight = 100f;
                InvokePrivate(panel, "RefreshLayout");

                Assert.That(scrollRect.vertical, Is.False);
                Bounds viewportBounds = CappedScrollPanel.CalculateOwnRectBounds(
                    scrollRect.viewport,
                    scrollRect.viewport);
                Bounds contentBounds = CappedScrollPanel.CalculateOwnRectBounds(
                    scrollRect.viewport,
                    scrollRect.content);
                Assert.That(contentBounds.max.y, Is.EqualTo(viewportBounds.max.y).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(safeObject);
            }
        }

        [Test]
        public void RefreshLayout_DrivesTheOverflowHintFromTheSameOverflowStateAsScrolling()
        {
            GameObject safeObject = CreateLayoutFixture(
                out CappedScrollPanel panel,
                out ScrollRect scrollRect,
                out LayoutElement scrollContentLayout);
            var hintObject = new GameObject(
                "ScrollHint",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            hintObject.transform.SetParent(scrollRect.transform.parent, false);
            Graphic hint = hintObject.GetComponent<Image>();
            hint.enabled = false;
            SetPrivateField(panel, "_overflowHint", hint);

            try
            {
                InvokePrivate(panel, "RefreshLayout");

                Assert.That(scrollRect.vertical, Is.True);
                Assert.That(hint.enabled, Is.True);

                scrollContentLayout.preferredHeight = 100f;
                InvokePrivate(panel, "RefreshLayout");

                Assert.That(scrollRect.vertical, Is.False);
                Assert.That(hint.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(safeObject);
            }
        }

        [Test]
        public void RefreshLayout_WithNoOverflowHintWired_StillAppliesTheLayout()
        {
            // The Results card shares this component and never wires a hint, so an unwired
            // reference must stay a supported state rather than a missing-wiring failure.
            GameObject safeObject = CreateLayoutFixture(
                out CappedScrollPanel panel,
                out ScrollRect scrollRect,
                out _);
            try
            {
                Assert.DoesNotThrow(() => InvokePrivate(panel, "RefreshLayout"));
                Assert.That(scrollRect.vertical, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(safeObject);
            }
        }

        [Test]
        public void CalculateLayout_InvalidAndZeroDimensions_ReturnsFiniteNonNegativeValues()
        {
            CappedScrollPanel.LayoutMetrics result = CappedScrollPanel.CalculateLayout(
                float.NaN,
                float.NegativeInfinity,
                float.PositiveInfinity,
                -100f,
                float.NaN,
                new Vector2(float.NaN, float.PositiveInfinity),
                -10f,
                -44f);

            Assert.That(result.PanelWidth, Is.EqualTo(0f));
            Assert.That(result.PanelHeight, Is.EqualTo(0f));
            Assert.That(result.ViewportHeight, Is.EqualTo(0f));
            Assert.That(result.Overflows, Is.False);
        }

        [Test]
        public void VisibilityQuery_TargetEscapesTop_IncreasesByHiddenHeightFraction()
        {
            Bounds viewport = BoundsFromEdges(-100f, 100f);
            Bounds target = BoundsFromEdges(70f, 130f);

            bool changed = CappedScrollPanel.TryCalculateNormalizedPosition(
                target, viewport, 600f, MenuSurfaceLayout.FocusRevealMargin, 0.4f, out float position);

            Assert.That(changed, Is.True);
            Assert.That(position, Is.EqualTo(0.495f).Within(0.0001f));
        }

        [Test]
        public void VisibilityQuery_TargetEscapesBottom_DecreasesByHiddenHeightFraction()
        {
            Bounds viewport = BoundsFromEdges(-100f, 100f);
            Bounds target = BoundsFromEdges(-140f, -80f);

            bool changed = CappedScrollPanel.TryCalculateNormalizedPosition(
                target, viewport, 600f, MenuSurfaceLayout.FocusRevealMargin, 0.6f, out float position);

            Assert.That(changed, Is.True);
            Assert.That(position, Is.EqualTo(0.48f).Within(0.0001f));
        }

        [Test]
        public void VisibilityQuery_TargetAndMarginAlreadyVisible_DoesNotMove()
        {
            Bounds viewport = BoundsFromEdges(-100f, 100f);
            Bounds target = BoundsFromEdges(-92f, 92f);

            bool changed = CappedScrollPanel.TryCalculateNormalizedPosition(
                target, viewport, 600f, MenuSurfaceLayout.FocusRevealMargin, 0.5f, out float position);

            Assert.That(changed, Is.False);
            Assert.That(position, Is.EqualTo(0.5f));
        }

        [Test]
        public void VisibilityQuery_ContentDoesNotOverflow_DoesNotMove()
        {
            Bounds viewport = BoundsFromEdges(-100f, 100f);
            Bounds target = BoundsFromEdges(70f, 130f);

            bool changed = CappedScrollPanel.TryCalculateNormalizedPosition(
                target, viewport, 200f, MenuSurfaceLayout.FocusRevealMargin, 0.5f, out float position);

            Assert.That(changed, Is.False);
            Assert.That(position, Is.EqualTo(0.5f));
        }

        [Test]
        public void CalculateOwnRectBounds_ExcludesDescendantFocusChrome()
        {
            var viewportObject = new GameObject("Viewport", typeof(RectTransform));
            var targetObject = new GameObject("Target", typeof(RectTransform));
            var edgeObject = new GameObject("BottomEdge", typeof(RectTransform));
            try
            {
                RectTransform viewport = (RectTransform)viewportObject.transform;
                viewport.sizeDelta = new Vector2(200f, 200f);
                targetObject.transform.SetParent(viewport, false);
                RectTransform target = (RectTransform)targetObject.transform;
                target.sizeDelta = new Vector2(100f, 50f);

                edgeObject.transform.SetParent(target, false);
                RectTransform edge = (RectTransform)edgeObject.transform;
                edge.anchorMin = Vector2.zero;
                edge.anchorMax = new Vector2(1f, 0f);
                edge.offsetMin = new Vector2(0f, -5f);
                edge.offsetMax = new Vector2(0f, -2f);

                Bounds bounds = CappedScrollPanel.CalculateOwnRectBounds(viewport, target);

                Assert.That(bounds.size, Is.EqualTo(new Vector3(100f, 50f, 0f)));
                Assert.That(bounds.min.y, Is.EqualTo(-25f));
                Assert.That(bounds.max.y, Is.EqualTo(25f));
            }
            finally
            {
                Object.DestroyImmediate(viewportObject);
            }
        }

        [Test]
        public void EnsureVisible_TargetOutsideScrollContent_DoesNotMove()
        {
            var panelObject = new GameObject("Panel", typeof(RectTransform), typeof(CappedScrollPanel));
            var contentObject = new GameObject("Content", typeof(RectTransform));
            var outsideObject = new GameObject("Outside", typeof(RectTransform));
            var scrollObject = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
            try
            {
                scrollObject.transform.SetParent(panelObject.transform, false);
                contentObject.transform.SetParent(scrollObject.transform, false);
                outsideObject.transform.SetParent(panelObject.transform, false);
                ScrollRect scrollRect = scrollObject.GetComponent<ScrollRect>();
                scrollRect.viewport = (RectTransform)scrollObject.transform;
                scrollRect.content = (RectTransform)contentObject.transform;
                ((RectTransform)contentObject.transform).sizeDelta = new Vector2(100f, 600f);
                scrollRect.verticalNormalizedPosition = 0.37f;
                CappedScrollPanel panel = panelObject.GetComponent<CappedScrollPanel>();
                SetPrivateField(panel, "_scrollContent", (RectTransform)contentObject.transform);
                SetPrivateField(panel, "_scrollRect", scrollRect);

                panel.EnsureVisible((RectTransform)outsideObject.transform);

                Assert.That(scrollRect.verticalNormalizedPosition, Is.EqualTo(0.37f).Within(0.0001f));
            }
            finally
            {
                Object.DestroyImmediate(panelObject);
            }
        }

        [Test]
        public void DimensionsChange_RevealsCurrentSelectionInsideScrollContent()
        {
            GameObject safeObject = CreateLayoutFixture(
                out CappedScrollPanel panel,
                out ScrollRect scrollRect,
                out _);
            var eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.SetActive(false);
            EventSystem eventSystem = eventSystemObject.AddComponent<EventSystem>();
            InvokePrivate(eventSystem, "OnEnable");
            EventSystem.current = eventSystem;

            var selectedObject = new GameObject("Selected", typeof(RectTransform), typeof(Button));
            selectedObject.transform.SetParent(scrollRect.content, false);
            RectTransform selected = (RectTransform)selectedObject.transform;
            selected.anchorMin = new Vector2(0.5f, 1f);
            selected.anchorMax = new Vector2(0.5f, 1f);
            selected.pivot = new Vector2(0.5f, 0.5f);
            selected.sizeDelta = new Vector2(100f, 64f);
            selected.anchoredPosition = new Vector2(0f, -850f);

            try
            {
                InvokePrivate(panel, "RefreshLayout");
                scrollRect.verticalNormalizedPosition = 1f;
                eventSystem.SetSelectedGameObject(selectedObject);

                InvokePrivate(panel, "OnRectTransformDimensionsChange");

                Assert.That(scrollRect.verticalNormalizedPosition, Is.LessThan(1f));
            }
            finally
            {
                InvokePrivate(eventSystem, "OnDisable");
                Object.DestroyImmediate(eventSystemObject);
                Object.DestroyImmediate(safeObject);
            }
        }

        [Test]
        public void DimensionsChange_WhenCurrentSelectionWasDestroyed_DoesNotDereferenceFakeNull()
        {
            GameObject safeObject = CreateLayoutFixture(
                out CappedScrollPanel panel,
                out ScrollRect scrollRect,
                out _);
            var eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.SetActive(false);
            EventSystem eventSystem = eventSystemObject.AddComponent<EventSystem>();
            InvokePrivate(eventSystem, "OnEnable");
            EventSystem.current = eventSystem;

            var selectedObject = new GameObject("DestroyedSelection", typeof(RectTransform), typeof(Button));
            selectedObject.transform.SetParent(scrollRect.content, false);

            try
            {
                eventSystem.SetSelectedGameObject(selectedObject);
                Object.DestroyImmediate(selectedObject);

                Assert.DoesNotThrow(() => InvokePrivate(panel, "OnRectTransformDimensionsChange"));
            }
            finally
            {
                InvokePrivate(eventSystem, "OnDisable");
                Object.DestroyImmediate(eventSystemObject);
                Object.DestroyImmediate(safeObject);
            }
        }

        [Test]
        public void EnableAndDisable_SelectsInitialThenRestoresPriorSelection()
        {
            var eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.SetActive(false);
            EventSystem eventSystem = eventSystemObject.AddComponent<EventSystem>();
            InvokePrivate(eventSystem, "OnEnable");
            EventSystem.current = eventSystem;
            var priorObject = new GameObject("Prior", typeof(RectTransform), typeof(Button));
            var panelObject = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel));
            panelObject.SetActive(false);
            var initialObject = new GameObject("Initial", typeof(RectTransform), typeof(Button));
            initialObject.transform.SetParent(panelObject.transform, false);
            CappedScrollPanel panel = panelObject.AddComponent<CappedScrollPanel>();
            SetPrivateField(panel, "_panel", panelObject.GetComponent<GlowPanel>());
            SetPrivateField(panel, "_initialSelection", initialObject.GetComponent<Button>());

            try
            {
                eventSystem.SetSelectedGameObject(priorObject);

                panelObject.SetActive(true);
                InvokePrivate(panel, "OnEnable");
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(initialObject));

                InvokePrivate(panel, "OnDisable");
                panelObject.SetActive(false);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(priorObject));
            }
            finally
            {
                Object.DestroyImmediate(panelObject);
                Object.DestroyImmediate(priorObject);
                InvokePrivate(eventSystem, "OnDisable");
                Object.DestroyImmediate(eventSystemObject);
            }
        }

        [Test]
        public void Disable_WhenPriorSelectionWasDestroyed_ClearsOwnedSelection()
        {
            var eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.SetActive(false);
            EventSystem eventSystem = eventSystemObject.AddComponent<EventSystem>();
            InvokePrivate(eventSystem, "OnEnable");
            EventSystem.current = eventSystem;
            var priorObject = new GameObject("Prior", typeof(RectTransform), typeof(Button));
            var panelObject = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel));
            panelObject.SetActive(false);
            var initialObject = new GameObject("Initial", typeof(RectTransform), typeof(Button));
            initialObject.transform.SetParent(panelObject.transform, false);
            CappedScrollPanel panel = panelObject.AddComponent<CappedScrollPanel>();
            SetPrivateField(panel, "_panel", panelObject.GetComponent<GlowPanel>());
            SetPrivateField(panel, "_initialSelection", initialObject.GetComponent<Button>());

            try
            {
                eventSystem.SetSelectedGameObject(priorObject);
                panelObject.SetActive(true);
                InvokePrivate(panel, "OnEnable");
                Object.DestroyImmediate(priorObject);

                InvokePrivate(panel, "OnDisable");
                panelObject.SetActive(false);

                Assert.That(eventSystem.currentSelectedGameObject, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(panelObject);
                if (priorObject != null)
                    Object.DestroyImmediate(priorObject);
                InvokePrivate(eventSystem, "OnDisable");
                Object.DestroyImmediate(eventSystemObject);
            }
        }

        private static CappedScrollPanel.LayoutMetrics Calculate(
            float safeWidth,
            float safeHeight,
            float preferredScrollHeight)
        {
            return CappedScrollPanel.CalculateLayout(
                safeWidth,
                safeHeight,
                MaxWidth,
                preferredScrollHeight,
                ChromeHeight,
                Bleed,
                MenuSurfaceLayout.SafeEdgeMargin,
                MinimumViewport);
        }

        private static GameObject CreateLayoutFixture(
            out CappedScrollPanel panel,
            out ScrollRect scrollRect,
            out LayoutElement scrollContentLayout)
        {
            var safeObject = new GameObject("SafeRegion", typeof(RectTransform));
            safeObject.SetActive(false);
            ((RectTransform)safeObject.transform).sizeDelta = new Vector2(1080f, 700f);

            var panelObject = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel));
            panelObject.transform.SetParent(safeObject.transform, false);
            GlowPanel glowPanel = panelObject.GetComponent<GlowPanel>();

            var panelContentObject = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            panelContentObject.transform.SetParent(panelObject.transform, false);
            var headerObject = new GameObject("Header", typeof(RectTransform), typeof(LayoutElement));
            headerObject.transform.SetParent(panelContentObject.transform, false);
            headerObject.GetComponent<LayoutElement>().preferredHeight = ChromeHeight;

            var viewportObject = new GameObject(
                "Viewport",
                typeof(RectTransform),
                typeof(LayoutElement),
                typeof(ScrollRect));
            viewportObject.transform.SetParent(panelContentObject.transform, false);
            LayoutElement viewportLayout = viewportObject.GetComponent<LayoutElement>();
            scrollRect = viewportObject.GetComponent<ScrollRect>();
            scrollRect.viewport = (RectTransform)viewportObject.transform;

            var scrollContentObject = new GameObject(
                "ScrollContent",
                typeof(RectTransform),
                typeof(LayoutElement),
                typeof(ContentSizeFitter));
            scrollContentObject.transform.SetParent(viewportObject.transform, false);
            scrollContentLayout = scrollContentObject.GetComponent<LayoutElement>();
            scrollContentLayout.preferredHeight = 900f;
            scrollContentObject.GetComponent<ContentSizeFitter>().verticalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            scrollRect.content = (RectTransform)scrollContentObject.transform;

            panel = panelObject.AddComponent<CappedScrollPanel>();
            SetPrivateField(panel, "_safeRegion", (RectTransform)safeObject.transform);
            SetPrivateField(panel, "_panel", glowPanel);
            SetPrivateField(panel, "_panelContent", (RectTransform)panelContentObject.transform);
            SetPrivateField(panel, "_scrollRect", scrollRect);
            SetPrivateField(panel, "_scrollContent", (RectTransform)scrollContentObject.transform);
            SetPrivateField(panel, "_viewportLayout", viewportLayout);
            SetPrivateField(panel, "_surfaceMaxWidth", MaxWidth);
            safeObject.SetActive(true);
            return safeObject;
        }

        private static Bounds BoundsFromEdges(float minimumY, float maximumY)
        {
            float height = maximumY - minimumY;
            return new Bounds(
                new Vector3(0f, minimumY + height * 0.5f, 0f),
                new Vector3(100f, height, 0f));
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
    }
}
