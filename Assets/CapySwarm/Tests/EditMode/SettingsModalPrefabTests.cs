namespace CapySwarm.Tests
{
    using System.Linq;
    using NUnit.Framework;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;
    using CapySwarm.UI;

    /// <summary>Structural proof for the generated responsive Settings modal prefab.</summary>
    [TestFixture]
    public sealed class SettingsModalPrefabTests
    {
        private const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/SettingsModal.prefab";

        private GameObject _instance;

        [TearDown]
        public void TearDown()
        {
            if (_instance != null)
            {
                Object.DestroyImmediate(_instance);
                _instance = null;
            }
        }

        [Test]
        public void Prefab_AllSettingsModalReferences_AreWired()
        {
            SettingsModal modal = Instantiate().GetComponent<SettingsModal>();
            Assert.IsNotNull(modal, "SettingsModal.prefab root must carry SettingsModal.");
            var serialized = new SerializedObject(modal);
            string[] required =
            {
                "_musicToggle", "_musicPanel", "_musicLabel",
                "_soundToggle", "_soundPanel", "_soundLabel",
                "_hapticsToggle", "_hapticsPanel", "_hapticsLabel",
                "_reducedMotionToggle", "_reducedMotionPanel", "_reducedMotionLabel",
                "_joystickSizeSlider", "_joystickSizeLabel", "_joystickModeDropdown",
                "_closeButton", "_backgroundButton", "_versionLabel",
                "_devMenuSection", "_unlockAllArenasButton", "_addCoinsButton",
                "_showSpriteShowcaseButton", "_showSpriteShowcaseLabel",
                "_howToPlayButton", "_tutorialOverlayPrefab",
            };

            foreach (string field in required)
                Assert.IsNotNull(serialized.FindProperty(field).objectReferenceValue, $"SettingsModal.{field} not wired.");
        }

        [Test]
        public void Prefab_HierarchyHasSafeStickyChromeAndSectionedScrollBodyInOrder()
        {
            GameObject instance = Instantiate();
            Transform background = Find(instance.transform, "Background");
            Transform safeRegion = Find(instance.transform, "SafeRegion");
            Assert.AreSame(instance.transform, background.parent, "scrim must remain outside SafeRegion.");
            Assert.AreSame(instance.transform, safeRegion.parent);
            Assert.IsNotNull(safeRegion.GetComponent<SafeAreaFitter>());

            Transform panel = Find(safeRegion, "Panel");
            Transform panelContent = Find(panel, "Content");
            CollectionAssert.AreEqual(
                new[] { "Header", "ScrollViewport", "ScrollHint", "CloseButton", "VersionLabel" },
                ChildNames(panelContent),
                "title, overflow hint, Close, and version must remain sticky siblings of the scroll viewport.");

            Transform settingsContent = Find(panelContent, "ScrollViewport/SettingsContent");
            CollectionAssert.AreEqual(
                new[]
                {
                    "AudioHeader",
                    "MusicToggle",
                    "SoundToggle",
                    "HapticsToggle",
                    "ControlsHeader",
                    "JoystickSizeLabel",
                    "JoystickSizeSlider",
                    "JoystickModeLabel",
                    "JoystickModeDropdown",
                    "AccessibilityHeader",
                    "ReducedMotionToggle",
                    "DeveloperHeader",
                    "DevMenuSection",
                },
                ChildNames(settingsContent));
            CollectionAssert.AreEqual(
                new[]
                {
                    "ShowSpriteShowcaseButton",
                    "UnlockAllArenasButton",
                    "AddCoinsButton",
                    "HowToPlayButton",
                },
                ChildNames(Find(settingsContent, "DevMenuSection")));

            Assert.IsNull(instance.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(transform => transform.name == "HighContrastToggle"));
        }

        [Test]
        public void Prefab_CappedPanelWiringUsesSafeRegionScrollBodyAndMusicInitialSelection()
        {
            GameObject instance = Instantiate();
            RectTransform safeRegion = (RectTransform)Find(instance.transform, "SafeRegion");
            GlowPanel panel = Find(safeRegion, "Panel").GetComponent<GlowPanel>();
            RectTransform panelContent = panel.ContentRect;
            ScrollRect scrollRect = Find(panelContent, "ScrollViewport").GetComponent<ScrollRect>();
            LayoutElement viewportLayout = scrollRect.GetComponent<LayoutElement>();
            RectTransform settingsContent = (RectTransform)Find(scrollRect.transform, "SettingsContent");
            Toggle music = Find(settingsContent, "MusicToggle").GetComponent<Toggle>();
            TextMeshProUGUI scrollHint = Find(panelContent, "ScrollHint").GetComponent<TextMeshProUGUI>();
            CappedScrollPanel capped = panel.GetComponent<CappedScrollPanel>();
            Assert.IsNotNull(capped);

            var serialized = new SerializedObject(capped);
            Assert.AreSame(safeRegion, serialized.FindProperty("_safeRegion").objectReferenceValue);
            Assert.AreSame(panel, serialized.FindProperty("_panel").objectReferenceValue);
            Assert.AreSame(panelContent, serialized.FindProperty("_panelContent").objectReferenceValue);
            Assert.AreSame(scrollRect, serialized.FindProperty("_scrollRect").objectReferenceValue);
            Assert.AreSame(settingsContent, serialized.FindProperty("_scrollContent").objectReferenceValue);
            Assert.AreSame(viewportLayout, serialized.FindProperty("_viewportLayout").objectReferenceValue);
            Assert.AreSame(music, serialized.FindProperty("_initialSelection").objectReferenceValue);
            Assert.AreSame(scrollHint, serialized.FindProperty("_overflowHint").objectReferenceValue);
            Assert.IsFalse(scrollHint.enabled,
                "the hint is authored hidden; CappedScrollPanel reveals it only while the body overflows.");
            Assert.AreEqual(MenuSurfaceLayout.SettingsMaxWidth, serialized.FindProperty("_surfaceMaxWidth").floatValue);

            Assert.IsNotNull(scrollRect.GetComponent<RectMask2D>());
            Assert.IsFalse(scrollRect.horizontal);
            Assert.AreEqual(ScrollRect.MovementType.Clamped, scrollRect.movementType);
            Assert.IsNull(scrollRect.verticalScrollbar, "Settings uses touch-drag/wheel scrolling without visible scrollbar chrome; the pinned hint is this surface's overflow affordance.");
            Assert.IsNotNull(settingsContent.GetComponent<VerticalLayoutGroup>());
            Assert.AreEqual(ContentSizeFitter.FitMode.PreferredSize,
                settingsContent.GetComponent<ContentSizeFitter>().verticalFit);
        }

        [Test]
        public void Prefab_FontRolesUseDisplayBodyAndSecondaryFaces()
        {
            GameObject instance = Instantiate();
            ThemePalette palette = ThemePalette.Load();
            Transform content = Find(instance.transform, "SafeRegion/Panel/Content");
            Transform settings = Find(content, "ScrollViewport/SettingsContent");

            AssertFont(Find(content, "Header/Title"), palette.KenneyFuture);
            foreach (string header in new[] { "AudioHeader", "ControlsHeader", "AccessibilityHeader", "DeveloperHeader" })
                AssertFont(Find(settings, header), palette.KenneyFuture);

            foreach (string bodyPath in new[]
            {
                "MusicToggle/Content/Label",
                "SoundToggle/Content/Label",
                "HapticsToggle/Content/Label",
                "JoystickSizeLabel",
                "JoystickModeLabel",
                "ReducedMotionToggle/Content/Label",
            })
            {
                AssertFont(Find(settings, bodyPath), palette.NunitoBold);
            }

            TMP_Dropdown dropdown = Find(settings, "JoystickModeDropdown").GetComponent<TMP_Dropdown>();
            Assert.AreSame(palette.NunitoBold, dropdown.captionText.font);
            Assert.AreSame(palette.NunitoBold, dropdown.itemText.font);
            foreach (Button button in instance.GetComponentsInChildren<Button>(true)
                         .Where(button => button.name != "Background"))
            {
                AssertFont(Find(button.transform, "Content/Label"), palette.KenneyFuture);
            }
            AssertFont(Find(content, "ScrollHint"), palette.NunitoBold);
            AssertFont(Find(content, "VersionLabel"), palette.NunitoRegular);
        }

        [Test]
        public void Prefab_DropdownUsesPrimaryChromeAndTouchSizedItemAndScrollbar()
        {
            GameObject instance = InstantiateUnderCanvas();
            ThemePalette palette = ThemePalette.Load();
            TMP_Dropdown dropdown = Find(instance.transform,
                "SafeRegion/Panel/Content/ScrollViewport/SettingsContent/JoystickModeDropdown")
                .GetComponent<TMP_Dropdown>();

            Assert.IsTrue(dropdown.GetComponent<GlowPanel>().CurrentStyle.Equals(StyleFactory.BtnNormal()));
            Assert.AreEqual(palette.ButtonFontColor, dropdown.captionText.color);
            CollectionAssert.AreEqual(new[] { "Fixed", "Dynamic" }, dropdown.options.Select(option => option.text).ToArray());

            Toggle item = dropdown.itemText.GetComponentInParent<Toggle>(true);
            Scrollbar scrollbar = dropdown.template.GetComponentInChildren<Scrollbar>(true);
            Assert.IsNotNull(item);
            Assert.IsNotNull(scrollbar);
            Assert.GreaterOrEqual(((RectTransform)item.transform).rect.height, palette.MinTouchTargetPx);
            Assert.GreaterOrEqual(((RectTransform)item.transform).rect.width, palette.MinTouchTargetPx);
            Assert.GreaterOrEqual(((RectTransform)scrollbar.transform).rect.height, palette.MinTouchTargetPx);
            Assert.GreaterOrEqual(((RectTransform)scrollbar.transform).rect.width, palette.MinTouchTargetPx);
            Assert.AreEqual(StyleFactory.Panel().Fill, dropdown.template.GetComponent<Image>().color);
        }

        [Test]
        public void Prefab_ExplicitNavigationFocusTargetsAndIndicatorsFollowAcceptedOrder()
        {
            GameObject instance = Instantiate();
            SettingsModal modal = instance.GetComponent<SettingsModal>();
            var modalObject = new SerializedObject(modal);
            Selectable[] order =
            {
                (Toggle)modalObject.FindProperty("_musicToggle").objectReferenceValue,
                (Toggle)modalObject.FindProperty("_soundToggle").objectReferenceValue,
                (Toggle)modalObject.FindProperty("_hapticsToggle").objectReferenceValue,
                (Slider)modalObject.FindProperty("_joystickSizeSlider").objectReferenceValue,
                (TMP_Dropdown)modalObject.FindProperty("_joystickModeDropdown").objectReferenceValue,
                (Toggle)modalObject.FindProperty("_reducedMotionToggle").objectReferenceValue,
                (Button)modalObject.FindProperty("_showSpriteShowcaseButton").objectReferenceValue,
                (Button)modalObject.FindProperty("_unlockAllArenasButton").objectReferenceValue,
                (Button)modalObject.FindProperty("_addCoinsButton").objectReferenceValue,
                (Button)modalObject.FindProperty("_howToPlayButton").objectReferenceValue,
                (Button)modalObject.FindProperty("_closeButton").objectReferenceValue,
            };
            CappedScrollPanel capped = instance.GetComponentInChildren<CappedScrollPanel>(true);

            for (int i = 0; i < order.Length; i++)
            {
                Navigation navigation = order[i].navigation;
                Assert.AreEqual(Navigation.Mode.Explicit, navigation.mode, order[i].name);
                Assert.AreSame(i > 0 ? order[i - 1] : null, navigation.selectOnUp, order[i].name);
                Assert.AreSame(i + 1 < order.Length ? order[i + 1] : null, navigation.selectOnDown, order[i].name);

                ScrollFocusTarget focusTarget = order[i].GetComponent<ScrollFocusTarget>();
                Assert.IsNotNull(focusTarget, $"{order[i].name} must carry ScrollFocusTarget.");
                var focusObject = new SerializedObject(focusTarget);
                Assert.AreSame(capped, focusObject.FindProperty("_owner").objectReferenceValue);
                var indicator = (GameObject)focusObject.FindProperty("_focusIndicator").objectReferenceValue;
                Assert.IsNotNull(indicator);
                Assert.IsFalse(indicator.activeSelf);
                Image[] edges = indicator.GetComponentsInChildren<Image>(true);
                Assert.AreEqual(4, edges.Length);
                Assert.IsTrue(edges.All(edge => !edge.raycastTarget));
                Assert.IsTrue(edges.All(edge =>
                    Mathf.Approximately(((RectTransform)edge.transform).rect.width, 3f) ||
                    Mathf.Approximately(((RectTransform)edge.transform).rect.height, 3f)));
            }

            Button background = (Button)modalObject.FindProperty("_backgroundButton").objectReferenceValue;
            Assert.AreEqual(Navigation.Mode.None, background.navigation.mode);
            Assert.IsNull(background.GetComponent<ScrollFocusTarget>());
        }

        [Test]
        public void Prefab_CloseStaysOutsideViewportAndStillCarriesSafeNoOpFocusCallback()
        {
            GameObject instance = Instantiate();
            Transform panelContent = Find(instance.transform, "SafeRegion/Panel/Content");
            Transform viewport = Find(panelContent, "ScrollViewport");
            Transform close = Find(panelContent, "CloseButton");
            Assert.AreSame(panelContent, close.parent);
            Assert.IsFalse(close.IsChildOf(viewport));
            Assert.IsNotNull(close.GetComponent<ScrollFocusTarget>());
        }

        [Test]
        public void Prefab_ActionButtonsKeepAnimatedButtonOwnershipBoundaries()
        {
            GameObject instance = Instantiate();
            AssertAnimatedButton(instance, "CloseButton", ownerStyled: false);
            AssertAnimatedButton(instance, "UnlockAllArenasButton", ownerStyled: true);
            AssertAnimatedButton(instance, "AddCoinsButton", ownerStyled: true);
            AssertAnimatedButton(instance, "ShowSpriteShowcaseButton", ownerStyled: true);
            AssertAnimatedButton(instance, "HowToPlayButton", ownerStyled: true);

            Button background = instance.GetComponentsInChildren<Button>(true)
                .Single(button => button.name == "Background" && button.transform.parent == instance.transform);
            Assert.IsNull(background.GetComponent<AnimatedButton>());
        }

        [Test]
        public void Prefab_DeveloperActionLabelsUseReadableSecondaryButtonContrast()
        {
            GameObject instance = Instantiate();
            ThemePalette palette = ThemePalette.Load();
            Color secondaryFill = StyleFactory.BtnSecondary().Fill;

            foreach (string buttonName in new[]
                     {
                         "UnlockAllArenasButton",
                         "AddCoinsButton",
                         "ShowSpriteShowcaseButton",
                         "HowToPlayButton",
                     })
            {
                Button button = instance.GetComponentsInChildren<Button>(true)
                    .Single(candidate => candidate.name == buttonName);
                TextMeshProUGUI label = Find(button.transform, "Content/Label")
                    .GetComponent<TextMeshProUGUI>();
                Assert.AreEqual(palette.ButtonFontColor, label.color, buttonName);
                Assert.GreaterOrEqual(ContrastRatio(label.color, secondaryFill), 4.5f,
                    $"{buttonName} label must meet WCAG AA contrast against its cyan fill.");
            }
        }

        [Test]
        public void Prefab_AllSelectablesMeetMinimumTouchTargetSize()
        {
            GameObject instance = InstantiateUnderCanvas();
            float minimum = ThemePalette.Load().MinTouchTargetPx;
            foreach (Selectable selectable in instance.GetComponentsInChildren<Selectable>(true))
            {
                Rect rect = ((RectTransform)selectable.transform).rect;
                Assert.GreaterOrEqual(rect.width, minimum,
                    $"{selectable.name} width {rect.width}px is below {minimum}px.");
                Assert.GreaterOrEqual(rect.height, minimum,
                    $"{selectable.name} height {rect.height}px is below {minimum}px.");
            }
        }

        [Test]
        public void Prefab_BehavioralSupportReferencesRemainPresent()
        {
            SettingsModal modal = Instantiate().GetComponent<SettingsModal>();
            var serialized = new SerializedObject(modal);
            Slider slider = (Slider)serialized.FindProperty("_joystickSizeSlider").objectReferenceValue;
            Assert.IsNotNull(slider.GetComponent<SliderReleaseRelay>());

            GameObject tutorial = (GameObject)serialized.FindProperty("_tutorialOverlayPrefab").objectReferenceValue;
            Assert.IsNotNull(tutorial.GetComponent<TutorialOverlay>());
            GameObject devMenu = (GameObject)serialized.FindProperty("_devMenuSection").objectReferenceValue;
            Assert.IsTrue(devMenu.activeSelf, "developer controls remain authored and runtime-visible.");
        }

        [Test]
        public void Prefab_NoGameObjectHasAMissingScript()
        {
            foreach (Transform transform in Instantiate().GetComponentsInChildren<Transform>(true))
            {
                foreach (Component component in transform.GetComponents<Component>())
                    Assert.IsNotNull(component, $"GameObject '{transform.name}' has a missing script.");
            }
        }

        [Test]
        public void Prefab_ModalCardFillIsOpaqueAndToggleChipStaysDecoupled()
        {
            GameObject instance = Instantiate();
            GlowPanel card = Find(instance.transform, "SafeRegion/Panel").GetComponent<GlowPanel>();
            // The modal card fill must be OPAQUE so the modal fully occludes the screen behind it.
            // The defect this guards: a 0.92-alpha card let the home-screen title ("CAPY SWARM" /
            // "TAP TO START") bleed through around the modal's controls — the title sorted behind the
            // modal (correct: the modal is the last child of the one Screen-Space-Overlay canvas) but
            // the semi-transparent card let ~8% of it show, while the opaque controls covered it (so the
            // text appeared "above the panel, below the controls").
            Assert.IsTrue(
                Mathf.Approximately(card.CurrentStyle.Fill.a, 1f),
                "Modal card fill must be opaque (alpha 1.0) so it fully occludes content behind the modal.");
            // Decoupling guard: the toggle chip must NOT follow the modal card to opacity. The chip
            // and the card were one Palette.Modal preset by lineage (StyleFactory.SettingsToggleOn
            // used to alias Modal); that one-preset-binding-two-surfaces coupling is how the bleed
            // got in. The chip now has its own recipe and stays translucent (0.92 is invisible on a
            // small chip over the now-opaque card).
            Assert.IsFalse(
                Mathf.Approximately(StyleFactory.SettingsToggleOn().Fill.a, 1f),
                "Settings toggle chip must stay on its translucent recipe, not follow the modal card to opaque.");
            Assert.AreNotEqual(
                StyleFactory.SettingsToggleOn().Fill.a, StyleFactory.Modal().Fill.a,
                "Toggle chip and modal card must be decoupled (distinct fill alphas).");
        }

        private GameObject Instantiate()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"SettingsModal prefab not found at {PrefabPath}.");
            _instance = Object.Instantiate(prefab);
            return _instance;
        }

        private GameObject InstantiateUnderCanvas()
        {
            var canvasObject = new GameObject("SettingsModalTestCanvas", typeof(RectTransform), typeof(Canvas));
            GameObject instance = Instantiate();
            instance.transform.SetParent(canvasObject.transform, false);
            Canvas.ForceUpdateCanvases();
            _instance = canvasObject;
            return instance;
        }

        private static Transform Find(Transform root, string path)
        {
            Transform found = root.Find(path);
            Assert.IsNotNull(found, $"Missing Settings hierarchy path '{path}'.");
            return found;
        }

        private static string[] ChildNames(Transform parent)
        {
            return parent.Cast<Transform>().Select(child => child.name).ToArray();
        }

        private static void AssertFont(Transform transform, TMP_FontAsset expected)
        {
            Assert.AreSame(expected, transform.GetComponent<TextMeshProUGUI>().font, transform.name);
        }

        private static void AssertAnimatedButton(GameObject root, string name, bool ownerStyled)
        {
            Button button = root.GetComponentsInChildren<Button>(true).Single(candidate => candidate.name == name);
            AnimatedButton animated = button.GetComponent<AnimatedButton>();
            Assert.IsNotNull(animated);
            var serialized = new SerializedObject(animated);
            Assert.AreSame(button.GetComponent<GlowPanel>(), serialized.FindProperty("_glowPanel").objectReferenceValue);
            Assert.AreEqual(ownerStyled, serialized.FindProperty("_ownerStyled").boolValue);
        }

        private static float ContrastRatio(Color first, Color second)
        {
            float firstLuminance = RelativeLuminance(first);
            float secondLuminance = RelativeLuminance(second);
            float lighter = Mathf.Max(firstLuminance, secondLuminance);
            float darker = Mathf.Min(firstLuminance, secondLuminance);
            return (lighter + 0.05f) / (darker + 0.05f);
        }

        private static float RelativeLuminance(Color color)
        {
            return 0.2126f * SrgbToLinear(color.r)
                + 0.7152f * SrgbToLinear(color.g)
                + 0.0722f * SrgbToLinear(color.b);
        }

        private static float SrgbToLinear(float channel)
        {
            return channel <= 0.04045f
                ? channel / 12.92f
                : Mathf.Pow((channel + 0.055f) / 1.055f, 2.4f);
        }
    }
}
