using System.Collections.Generic;
using System.IO;
using TMPro;
using CapySwarm.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Builds the responsive Settings overlay prefab. The full-screen dismiss scrim remains outside
    /// the fitted safe region; title, close, and version chrome remain fixed while the sectioned
    /// settings body scrolls only when its preferred height exceeds the available viewport.
    /// </summary>
    public static class SettingsModalPrefabBuilder
    {
        public const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/SettingsModal.prefab";

        private const float HeaderHeight = 64f;
        private const float SectionHeaderHeight = 44f;
        private const float LabelHeight = 36f;
        private const float VersionHeight = 30f;
        private const int PanelContentPadding = 24;

        [MenuItem("CapySwarm/Rebuild Settings Modal Prefab")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Settings Modal Prefab", "Built SettingsModal.prefab.", "OK");
        }

        public static GameObject BuildAll()
        {
            EnsureFolder("Assets/CapySwarm/Content/Prefabs");
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/UI");

            ThemePalette palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("SettingsModalPrefabBuilder: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");
            if (palette.KenneyFuture == null || palette.NunitoBold == null || palette.NunitoRegular == null)
                throw new FileNotFoundException("SettingsModalPrefabBuilder: KenneyFuture, NunitoBold, and NunitoRegular must all be assigned.");

            var root = new GameObject("SettingsModal", typeof(RectTransform));
            try
            {
                RectTransform rootRect = (RectTransform)root.transform;
                StretchFull(rootRect);

                Button background = BuildBackground(rootRect);
                RectTransform safeRegion = BuildSafeRegion(rootRect);
                GlowPanel panel = BuildPanel(safeRegion);
                CappedScrollPanel cappedPanel = panel.gameObject.AddComponent<CappedScrollPanel>();
                RectTransform panelContent = panel.ContentRect;
                ConfigurePanelLayout(panelContent);

                BuildHeader(panelContent, palette);
                (ScrollRect scrollRect, RectTransform scrollContent, LayoutElement viewportLayout) =
                    BuildScrollBody(panelContent, palette.MinTouchTargetPx);

                CreateSectionHeader(scrollContent, "AudioHeader", "AUDIO", palette.KenneyFuture, palette);
                (Toggle musicToggle, GlowPanel musicPanel, TextMeshProUGUI musicLabel) =
                    CreateToggleRow(scrollContent, "MusicToggle", "Music", palette.NunitoBold, palette);
                (Toggle soundToggle, GlowPanel soundPanel, TextMeshProUGUI soundLabel) =
                    CreateToggleRow(scrollContent, "SoundToggle", "Sound Effects", palette.NunitoBold, palette);
                (Toggle hapticsToggle, GlowPanel hapticsPanel, TextMeshProUGUI hapticsLabel) =
                    CreateToggleRow(scrollContent, "HapticsToggle", "Haptics", palette.NunitoBold, palette);

                CreateSectionHeader(scrollContent, "ControlsHeader", "CONTROLS", palette.KenneyFuture, palette);
                TextMeshProUGUI joystickSizeLabel = CreateRowText(
                    scrollContent,
                    "JoystickSizeLabel",
                    "Joystick Size: Medium",
                    LabelHeight,
                    palette.SizeScale.SM,
                    palette.NunitoBold,
                    TextAlignmentOptions.MidlineLeft);
                Slider joystickSizeSlider = BuildJoystickSizeSlider(scrollContent, palette);
                CreateRowText(
                    scrollContent,
                    "JoystickModeLabel",
                    "Joystick Mode",
                    LabelHeight,
                    palette.SizeScale.SM,
                    palette.NunitoBold,
                    TextAlignmentOptions.MidlineLeft);
                TMP_Dropdown joystickModeDropdown = BuildJoystickModeDropdown(scrollContent, palette);

                CreateSectionHeader(scrollContent, "AccessibilityHeader", "ACCESSIBILITY", palette.KenneyFuture, palette);
                (Toggle reducedMotionToggle, GlowPanel reducedMotionPanel, TextMeshProUGUI reducedMotionLabel) =
                    CreateToggleRow(scrollContent, "ReducedMotionToggle", "Reduced Motion", palette.NunitoBold, palette);

                CreateSectionHeader(scrollContent, "DeveloperHeader", "DEVELOPER", palette.KenneyFuture, palette);
                GameObject devMenu = BuildDeveloperSection(
                    scrollContent,
                    palette,
                    out Button unlockAllButton,
                    out Button addCoinsButton,
                    out Button showSpriteShowcaseButton,
                    out TextMeshProUGUI showSpriteShowcaseLabel,
                    out Button howToPlayButton);

                // Pinned beside Close rather than placed in the scrolling body: an affordance inside
                // the clipped content scrolls away exactly when the content it announces is hidden.
                TextMeshProUGUI scrollHint = CreateRowText(
                    panelContent,
                    "ScrollHint",
                    "SCROLL FOR MORE",
                    VersionHeight,
                    palette.SizeScale.XS,
                    palette.NunitoBold,
                    TextAlignmentOptions.Center);
                scrollHint.color = palette.NeonCyan;
                scrollHint.enabled = false;

                Button closeButton = CreateActionButton(
                    panelContent,
                    "CloseButton",
                    "CLOSE",
                    MenuSurfaceLayout.ControlHeight,
                    StyleFactory.BtnNormal(),
                    palette.ButtonFontColor,
                    palette.KenneyFuture,
                    palette.SizeScale.MD,
                    ownerStyled: false);
                TextMeshProUGUI versionLabel = CreateRowText(
                    panelContent,
                    "VersionLabel",
                    Application.version,
                    VersionHeight,
                    palette.SizeScale.XS,
                    palette.NunitoRegular,
                    TextAlignmentOptions.Center);
                versionLabel.color = palette.LockedGray;

                var navigationOrder = new Selectable[]
                {
                    musicToggle,
                    soundToggle,
                    hapticsToggle,
                    joystickSizeSlider,
                    joystickModeDropdown,
                    reducedMotionToggle,
                    showSpriteShowcaseButton,
                    unlockAllButton,
                    addCoinsButton,
                    howToPlayButton,
                    closeButton,
                };
                WireExplicitNavigation(navigationOrder);
                foreach (Selectable selectable in navigationOrder)
                    AddFocusTarget(selectable, cappedPanel, palette);

                WireCappedPanel(
                    cappedPanel,
                    safeRegion,
                    panel,
                    panelContent,
                    scrollRect,
                    scrollContent,
                    viewportLayout,
                    musicToggle,
                    scrollHint);

                GameObject tutorialOverlayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TutorialOverlayPrefabBuilder.PrefabPath);
                if (tutorialOverlayPrefab == null)
                {
                    throw new FileNotFoundException(
                        $"SettingsModalPrefabBuilder: TutorialOverlay prefab missing at {TutorialOverlayPrefabBuilder.PrefabPath} — run TutorialOverlayPrefabBuilder.BuildAll first.");
                }

                var settingsModal = root.AddComponent<SettingsModal>();
                var settingsObject = new SerializedObject(settingsModal);
                settingsObject.FindProperty("_musicToggle").objectReferenceValue = musicToggle;
                settingsObject.FindProperty("_musicPanel").objectReferenceValue = musicPanel;
                settingsObject.FindProperty("_musicLabel").objectReferenceValue = musicLabel;
                settingsObject.FindProperty("_soundToggle").objectReferenceValue = soundToggle;
                settingsObject.FindProperty("_soundPanel").objectReferenceValue = soundPanel;
                settingsObject.FindProperty("_soundLabel").objectReferenceValue = soundLabel;
                settingsObject.FindProperty("_hapticsToggle").objectReferenceValue = hapticsToggle;
                settingsObject.FindProperty("_hapticsPanel").objectReferenceValue = hapticsPanel;
                settingsObject.FindProperty("_hapticsLabel").objectReferenceValue = hapticsLabel;
                settingsObject.FindProperty("_reducedMotionToggle").objectReferenceValue = reducedMotionToggle;
                settingsObject.FindProperty("_reducedMotionPanel").objectReferenceValue = reducedMotionPanel;
                settingsObject.FindProperty("_reducedMotionLabel").objectReferenceValue = reducedMotionLabel;
                settingsObject.FindProperty("_joystickSizeSlider").objectReferenceValue = joystickSizeSlider;
                settingsObject.FindProperty("_joystickSizeLabel").objectReferenceValue = joystickSizeLabel;
                settingsObject.FindProperty("_joystickModeDropdown").objectReferenceValue = joystickModeDropdown;
                settingsObject.FindProperty("_closeButton").objectReferenceValue = closeButton;
                settingsObject.FindProperty("_backgroundButton").objectReferenceValue = background;
                settingsObject.FindProperty("_versionLabel").objectReferenceValue = versionLabel;
                settingsObject.FindProperty("_devMenuSection").objectReferenceValue = devMenu;
                settingsObject.FindProperty("_unlockAllArenasButton").objectReferenceValue = unlockAllButton;
                settingsObject.FindProperty("_addCoinsButton").objectReferenceValue = addCoinsButton;
                settingsObject.FindProperty("_showSpriteShowcaseButton").objectReferenceValue = showSpriteShowcaseButton;
                settingsObject.FindProperty("_showSpriteShowcaseLabel").objectReferenceValue = showSpriteShowcaseLabel;
                settingsObject.FindProperty("_howToPlayButton").objectReferenceValue = howToPlayButton;
                settingsObject.FindProperty("_tutorialOverlayPrefab").objectReferenceValue = tutorialOverlayPrefab;
                settingsObject.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settingsModal);

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (prefab == null)
                    throw new System.InvalidOperationException($"Failed to save Settings modal prefab '{PrefabPath}'.");

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("SettingsModalPrefabBuilder: BuildAll complete (SettingsModal.prefab).");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Button BuildBackground(Transform parent)
        {
            var gameObject = new GameObject(
                "Background",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            gameObject.transform.SetParent(parent, false);
            StretchFull((RectTransform)gameObject.transform);

            Image image = gameObject.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.7f);
            Button button = gameObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            return button;
        }

        private static RectTransform BuildSafeRegion(Transform parent)
        {
            var gameObject = new GameObject("SafeRegion", typeof(RectTransform), typeof(SafeAreaFitter));
            gameObject.transform.SetParent(parent, false);
            RectTransform rectTransform = (RectTransform)gameObject.transform;
            StretchFull(rectTransform);
            return rectTransform;
        }

        private static GlowPanel BuildPanel(Transform parent)
        {
            var gameObject = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel));
            gameObject.transform.SetParent(parent, false);
            RectTransform rectTransform = (RectTransform)gameObject.transform;
            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.sizeDelta = new Vector2(MenuSurfaceLayout.SettingsMaxWidth, 0f);
            rectTransform.anchoredPosition = Vector2.zero;

            GlowPanel panel = gameObject.GetComponent<GlowPanel>();
            panel.ApplyStyle(StyleFactory.Modal());
            return panel;
        }

        private static void ConfigurePanelLayout(RectTransform content)
        {
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(
                PanelContentPadding,
                PanelContentPadding,
                PanelContentPadding,
                PanelContentPadding);
            layout.spacing = MenuSurfaceLayout.SmallGap;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        private static void BuildHeader(Transform parent, ThemePalette palette)
        {
            var headerObject = new GameObject("Header", typeof(RectTransform), typeof(LayoutElement));
            headerObject.transform.SetParent(parent, false);
            LayoutElement layoutElement = headerObject.GetComponent<LayoutElement>();
            layoutElement.minHeight = HeaderHeight;
            layoutElement.preferredHeight = HeaderHeight;

            TextMeshProUGUI title = CreateText(
                headerObject.transform,
                "Title",
                "SETTINGS",
                palette.SizeScale.XL,
                palette.KenneyFuture,
                TextAlignmentOptions.Center);
            StretchFull(title.rectTransform);
        }

        private static (ScrollRect scrollRect, RectTransform scrollContent, LayoutElement viewportLayout)
            BuildScrollBody(Transform parent, float minimumViewportHeight)
        {
            var viewportObject = new GameObject(
                "ScrollViewport",
                typeof(RectTransform),
                typeof(LayoutElement),
                typeof(RectMask2D),
                typeof(ScrollRect));
            viewportObject.transform.SetParent(parent, false);
            RectTransform viewport = (RectTransform)viewportObject.transform;
            LayoutElement viewportLayout = viewportObject.GetComponent<LayoutElement>();
            viewportLayout.minHeight = minimumViewportHeight;
            viewportLayout.preferredHeight = viewportLayout.minHeight;
            viewportLayout.flexibleHeight = 0f;

            var contentObject = new GameObject(
                "SettingsContent",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewport, false);
            RectTransform content = (RectTransform)contentObject.transform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;

            VerticalLayoutGroup contentLayout = contentObject.GetComponent<VerticalLayoutGroup>();
            contentLayout.padding = new RectOffset(
                0,
                0,
                (int)MenuSurfaceLayout.FocusRevealMargin,
                (int)MenuSurfaceLayout.FocusRevealMargin);
            contentLayout.spacing = MenuSurfaceLayout.SmallGap;
            contentLayout.childAlignment = TextAnchor.UpperCenter;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentObject.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scrollRect = viewportObject.GetComponent<ScrollRect>();
            scrollRect.content = content;
            scrollRect.viewport = viewport;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.inertia = true;
            scrollRect.scrollSensitivity = MenuSurfaceLayout.ControlHeight;
            return (scrollRect, content, viewportLayout);
        }

        private static void CreateSectionHeader(
            Transform parent,
            string name,
            string text,
            TMP_FontAsset font,
            ThemePalette palette)
        {
            TextMeshProUGUI header = CreateRowText(
                parent,
                name,
                text,
                SectionHeaderHeight,
                palette.SizeScale.SM,
                font,
                TextAlignmentOptions.MidlineLeft);
            header.color = palette.NeonCyan;
        }

        private static TextMeshProUGUI CreateRowText(
            Transform parent,
            string name,
            string text,
            float height,
            float fontSize,
            TMP_FontAsset font,
            TextAlignmentOptions alignment)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            gameObject.transform.SetParent(parent, false);
            LayoutElement layoutElement = gameObject.GetComponent<LayoutElement>();
            layoutElement.minHeight = height;
            layoutElement.preferredHeight = height;

            TextMeshProUGUI label = gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = fontSize;
            label.text = text;
            label.alignment = alignment;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        private static (Toggle toggle, GlowPanel panel, TextMeshProUGUI label) CreateToggleRow(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            ThemePalette palette)
        {
            var gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel),
                typeof(Toggle),
                typeof(LayoutElement));
            gameObject.transform.SetParent(parent, false);
            LayoutElement layoutElement = gameObject.GetComponent<LayoutElement>();
            layoutElement.minHeight = MenuSurfaceLayout.ControlHeight;
            layoutElement.preferredHeight = MenuSurfaceLayout.ControlHeight;

            GlowPanel panel = gameObject.GetComponent<GlowPanel>();
            panel.ApplyStyle(StyleFactory.SettingsToggleOff());
            Image image = gameObject.GetComponent<Image>();
            Toggle toggle = gameObject.GetComponent<Toggle>();
            toggle.targetGraphic = image;
            toggle.transition = Selectable.Transition.None;
            toggle.isOn = false;

            TextMeshProUGUI text = CreateText(
                panel.ContentRect,
                "Label",
                label,
                palette.SizeScale.SM,
                font,
                TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);
            return (toggle, panel, text);
        }

        private static Slider BuildJoystickSizeSlider(Transform parent, ThemePalette palette)
        {
            var rootObject = new GameObject(
                "JoystickSizeSlider",
                typeof(RectTransform),
                typeof(Slider),
                typeof(LayoutElement));
            rootObject.transform.SetParent(parent, false);
            LayoutElement layoutElement = rootObject.GetComponent<LayoutElement>();
            layoutElement.minHeight = MenuSurfaceLayout.ControlHeight;
            layoutElement.preferredHeight = MenuSurfaceLayout.ControlHeight;

            var backgroundObject = new GameObject("Background", typeof(RectTransform), typeof(Image));
            backgroundObject.transform.SetParent(rootObject.transform, false);
            RectTransform backgroundRect = (RectTransform)backgroundObject.transform;
            backgroundRect.anchorMin = new Vector2(0f, 0.5f);
            backgroundRect.anchorMax = new Vector2(1f, 0.5f);
            backgroundRect.offsetMin = new Vector2(0f, -8f);
            backgroundRect.offsetMax = new Vector2(0f, 8f);
            Image backgroundImage = backgroundObject.GetComponent<Image>();
            backgroundImage.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            backgroundImage.type = Image.Type.Sliced;
            backgroundImage.color = palette.DarkSurface;

            var fillAreaObject = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaObject.transform.SetParent(rootObject.transform, false);
            RectTransform fillAreaRect = (RectTransform)fillAreaObject.transform;
            fillAreaRect.anchorMin = new Vector2(0f, 0.5f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.5f);
            fillAreaRect.offsetMin = new Vector2(8f, -6f);
            fillAreaRect.offsetMax = new Vector2(-8f, 6f);

            var fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObject.transform.SetParent(fillAreaObject.transform, false);
            StretchFull((RectTransform)fillObject.transform);
            Image fillImage = fillObject.GetComponent<Image>();
            fillImage.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            fillImage.type = Image.Type.Sliced;
            fillImage.color = palette.NeonCyan;

            var handleAreaObject = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaObject.transform.SetParent(rootObject.transform, false);
            StretchFull((RectTransform)handleAreaObject.transform);

            var handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObject.transform.SetParent(handleAreaObject.transform, false);
            RectTransform handleRect = (RectTransform)handleObject.transform;
            handleRect.sizeDelta = new Vector2(palette.MinTouchTargetPx, palette.MinTouchTargetPx);
            Image handleImage = handleObject.GetComponent<Image>();
            handleImage.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            handleImage.color = palette.CoinGold;

            Slider slider = rootObject.GetComponent<Slider>();
            slider.targetGraphic = handleImage;
            slider.fillRect = (RectTransform)fillObject.transform;
            slider.handleRect = handleRect;
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = false;
            slider.transition = Selectable.Transition.None;
            rootObject.AddComponent<SliderReleaseRelay>();
            return slider;
        }

        private static TMP_Dropdown BuildJoystickModeDropdown(Transform parent, ThemePalette palette)
        {
            var resources = new TMP_DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
                knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
                dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
                mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd"),
            };

            GameObject dropdownObject = TMP_DefaultControls.CreateDropdown(resources);
            dropdownObject.name = "JoystickModeDropdown";
            dropdownObject.transform.SetParent(parent, false);
            LayoutElement layoutElement = dropdownObject.AddComponent<LayoutElement>();
            layoutElement.minHeight = MenuSurfaceLayout.ControlHeight;
            layoutElement.preferredHeight = MenuSurfaceLayout.ControlHeight;

            TMP_Dropdown dropdown = dropdownObject.GetComponent<TMP_Dropdown>();
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string> { "Fixed", "Dynamic" });
            dropdown.transition = Selectable.Transition.None;

            GlowPanel panel = dropdownObject.AddComponent<GlowPanel>();
            panel.ApplyStyle(StyleFactory.BtnNormal());
            RectTransform captionRect = dropdown.captionText != null ? dropdown.captionText.rectTransform : null;
            Transform arrow = dropdownObject.transform.Find("Arrow");
            if (captionRect != null)
                captionRect.SetParent(panel.ContentRect, false);
            if (arrow != null)
                arrow.SetParent(panel.ContentRect, false);

            if (dropdown.captionText != null)
            {
                dropdown.captionText.font = palette.NunitoBold;
                dropdown.captionText.color = palette.ButtonFontColor;
            }
            if (dropdown.itemText != null)
            {
                dropdown.itemText.font = palette.NunitoBold;
                dropdown.itemText.color = Color.white;
            }
            Image arrowImage = arrow != null ? arrow.GetComponent<Image>() : null;
            if (arrowImage != null)
                arrowImage.color = palette.ButtonFontColor;

            RectTransform template = dropdown.template;
            if (template != null)
            {
                Image templateImage = template.GetComponent<Image>();
                if (templateImage != null)
                    templateImage.color = StyleFactory.Panel().Fill;

                Toggle itemToggle = dropdown.itemText != null
                    ? dropdown.itemText.GetComponentInParent<Toggle>(true)
                    : null;
                if (itemToggle != null)
                {
                    RectTransform itemRect = (RectTransform)itemToggle.transform;
                    itemRect.sizeDelta = new Vector2(itemRect.sizeDelta.x, palette.MinTouchTargetPx);
                    ColorBlock colors = itemToggle.colors;
                    colors.normalColor = palette.DarkSurface;
                    colors.highlightedColor = palette.NeonCyanMuted;
                    colors.selectedColor = palette.NeonCyan;
                    itemToggle.colors = colors;
                }

                Scrollbar scrollbar = template.GetComponentInChildren<Scrollbar>(true);
                if (scrollbar != null)
                {
                    RectTransform scrollbarRect = (RectTransform)scrollbar.transform;
                    scrollbarRect.sizeDelta = new Vector2(palette.MinTouchTargetPx, scrollbarRect.sizeDelta.y);
                }
                template.gameObject.SetActive(false);
            }

            return dropdown;
        }

        private static GameObject BuildDeveloperSection(
            Transform parent,
            ThemePalette palette,
            out Button unlockAllButton,
            out Button addCoinsButton,
            out Button showSpriteShowcaseButton,
            out TextMeshProUGUI showSpriteShowcaseLabel,
            out Button howToPlayButton)
        {
            var gameObject = new GameObject("DevMenuSection", typeof(RectTransform), typeof(LayoutElement));
            gameObject.transform.SetParent(parent, false);
            VerticalLayoutGroup layout = gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = MenuSurfaceLayout.SmallGap;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            LayoutElement layoutElement = gameObject.GetComponent<LayoutElement>();
            float height = MenuSurfaceLayout.ControlHeight * 4f + MenuSurfaceLayout.SmallGap * 3f;
            layoutElement.minHeight = height;
            layoutElement.preferredHeight = height;

            (showSpriteShowcaseButton, showSpriteShowcaseLabel) = CreateActionButtonWithLabel(
                gameObject.transform,
                "ShowSpriteShowcaseButton",
                "SPRITE/DEMO SHOWCASE: OFF",
                MenuSurfaceLayout.ControlHeight,
                StyleFactory.BtnSecondary(),
                palette.ButtonFontColor,
                palette.KenneyFuture,
                palette.SizeScale.SM,
                ownerStyled: true);
            unlockAllButton = CreateActionButton(
                gameObject.transform,
                "UnlockAllArenasButton",
                "UNLOCK ALL ARENAS",
                MenuSurfaceLayout.ControlHeight,
                StyleFactory.BtnSecondary(),
                palette.ButtonFontColor,
                palette.KenneyFuture,
                palette.SizeScale.SM,
                ownerStyled: true);
            addCoinsButton = CreateActionButton(
                gameObject.transform,
                "AddCoinsButton",
                "ADD 10000 COINS",
                MenuSurfaceLayout.ControlHeight,
                StyleFactory.BtnSecondary(),
                palette.ButtonFontColor,
                palette.KenneyFuture,
                palette.SizeScale.SM,
                ownerStyled: true);
            howToPlayButton = CreateActionButton(
                gameObject.transform,
                "HowToPlayButton",
                "HOW TO PLAY",
                MenuSurfaceLayout.ControlHeight,
                StyleFactory.BtnSecondary(),
                palette.ButtonFontColor,
                palette.KenneyFuture,
                palette.SizeScale.SM,
                ownerStyled: true);
            return gameObject;
        }

        private static Button CreateActionButton(
            Transform parent,
            string name,
            string label,
            float height,
            GlowStyle style,
            Color textColor,
            TMP_FontAsset font,
            float fontSize,
            bool ownerStyled)
        {
            return CreateActionButtonWithLabel(
                parent,
                name,
                label,
                height,
                style,
                textColor,
                font,
                fontSize,
                ownerStyled).button;
        }

        private static (Button button, TextMeshProUGUI label) CreateActionButtonWithLabel(
            Transform parent,
            string name,
            string label,
            float height,
            GlowStyle style,
            Color textColor,
            TMP_FontAsset font,
            float fontSize,
            bool ownerStyled)
        {
            var gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel),
                typeof(Button),
                typeof(LayoutElement),
                typeof(AnimatedButton));
            gameObject.transform.SetParent(parent, false);
            LayoutElement layoutElement = gameObject.GetComponent<LayoutElement>();
            layoutElement.minHeight = height;
            layoutElement.preferredHeight = height;

            GlowPanel panel = gameObject.GetComponent<GlowPanel>();
            panel.ApplyStyle(style);
            Image image = gameObject.GetComponent<Image>();
            Button button = gameObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;

            AnimatedButton animatedButton = gameObject.GetComponent<AnimatedButton>();
            var animatedObject = new SerializedObject(animatedButton);
            animatedObject.FindProperty("_glowPanel").objectReferenceValue = panel;
            animatedObject.FindProperty("_ownerStyled").boolValue = ownerStyled;
            animatedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animatedButton);

            TextMeshProUGUI text = CreateText(
                panel.ContentRect,
                "Label",
                label,
                fontSize,
                font,
                TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);
            text.color = textColor;
            return (button, text);
        }

        private static void WireExplicitNavigation(IReadOnlyList<Selectable> order)
        {
            for (int i = 0; i < order.Count; i++)
            {
                Navigation navigation = order[i].navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = i > 0 ? order[i - 1] : null;
                navigation.selectOnDown = i + 1 < order.Count ? order[i + 1] : null;
                navigation.selectOnLeft = null;
                navigation.selectOnRight = null;
                order[i].navigation = navigation;
            }
        }

        private static void AddFocusTarget(Selectable selectable, CappedScrollPanel owner, ThemePalette palette)
        {
            GameObject indicator = BuildFocusIndicator(selectable.transform, palette.NeonCyan);
            ScrollFocusTarget focusTarget = selectable.gameObject.AddComponent<ScrollFocusTarget>();
            var focusObject = new SerializedObject(focusTarget);
            focusObject.FindProperty("_owner").objectReferenceValue = owner;
            focusObject.FindProperty("_focusIndicator").objectReferenceValue = indicator;
            focusObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(focusTarget);
        }

        private static GameObject BuildFocusIndicator(Transform parent, Color color)
        {
            var indicator = new GameObject("FocusIndicator", typeof(RectTransform));
            indicator.transform.SetParent(parent, false);
            StretchFull((RectTransform)indicator.transform);
            BuildFocusEdge(indicator.transform, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-2f, 2f), new Vector2(2f, 5f), color);
            BuildFocusEdge(indicator.transform, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-2f, -5f), new Vector2(2f, -2f), color);
            BuildFocusEdge(indicator.transform, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-5f, -2f), new Vector2(-2f, 2f), color);
            BuildFocusEdge(indicator.transform, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(2f, -2f), new Vector2(5f, 2f), color);
            indicator.SetActive(false);
            return indicator;
        }

        private static void BuildFocusEdge(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color color)
        {
            var edge = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            edge.transform.SetParent(parent, false);
            RectTransform rectTransform = (RectTransform)edge.transform;
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = offsetMin;
            rectTransform.offsetMax = offsetMax;
            Image image = edge.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private static void WireCappedPanel(
            CappedScrollPanel cappedPanel,
            RectTransform safeRegion,
            GlowPanel panel,
            RectTransform panelContent,
            ScrollRect scrollRect,
            RectTransform scrollContent,
            LayoutElement viewportLayout,
            Selectable initialSelection,
            Graphic overflowHint)
        {
            var cappedObject = new SerializedObject(cappedPanel);
            cappedObject.FindProperty("_safeRegion").objectReferenceValue = safeRegion;
            cappedObject.FindProperty("_panel").objectReferenceValue = panel;
            cappedObject.FindProperty("_panelContent").objectReferenceValue = panelContent;
            cappedObject.FindProperty("_scrollRect").objectReferenceValue = scrollRect;
            cappedObject.FindProperty("_scrollContent").objectReferenceValue = scrollContent;
            cappedObject.FindProperty("_viewportLayout").objectReferenceValue = viewportLayout;
            cappedObject.FindProperty("_initialSelection").objectReferenceValue = initialSelection;
            cappedObject.FindProperty("_overflowHint").objectReferenceValue = overflowHint;
            cappedObject.FindProperty("_surfaceMaxWidth").floatValue = MenuSurfaceLayout.SettingsMaxWidth;
            cappedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cappedPanel);
        }

        private static void StretchFull(RectTransform rectTransform)
        {
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string text,
            float fontSize,
            TMP_FontAsset font,
            TextAlignmentOptions alignment)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            TextMeshProUGUI label = gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = fontSize;
            label.text = text;
            label.alignment = alignment;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
