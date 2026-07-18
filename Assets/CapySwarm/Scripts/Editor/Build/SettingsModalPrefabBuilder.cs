using System.Collections.Generic;
using System.IO;
using TMPro;
using CapySwarm.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    public static class SettingsModalPrefabBuilder
    {
        public const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/SettingsModal.prefab";

        private const float PanelWidth = 600f;
        private const float PanelHeight = 1200f;
        private const float RowHeight = 52f;
        private const float CloseHeight = 56f;
        private const float SpacerHeight = 10f;
        private const float LabelHeight = 36f;
        private const float SmallLabelHeight = 30f;

        [MenuItem("CapySwarm/Rebuild Settings Modal Prefab")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Settings Modal Prefab", "Built SettingsModal.prefab.", "OK");
        }

        public static GameObject BuildAll()
        {
            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/UI");

            var palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("SettingsModalPrefabBuilder: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");
            TMP_FontAsset font = palette.KenneyFuture;
            if (font == null)
                throw new FileNotFoundException("SettingsModalPrefabBuilder: ThemePalette.KenneyFuture is unset.");

            var root = new GameObject("SettingsModal", typeof(RectTransform));
            try
            {
                var rootRt = (RectTransform)root.transform;
                StretchFull(rootRt);

                Button background = BuildBackground(rootRt);
                GlowPanel panel = BuildPanel(rootRt, palette);
                RectTransform content = panel.ContentRect;

                var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(24, 24, 24, 24);
                layout.spacing = 16f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                CreateRowText(content, "Title", "Settings", 60f, palette.SizeScale.XL, font, FontStyles.Bold);

                var (musicToggle, musicPanel, musicLabel) = CreateToggleRow(content, "MusicToggle", "Music", font, palette);
                var (soundToggle, soundPanel, soundLabel) = CreateToggleRow(content, "SoundToggle", "Sound Effects", font, palette);
                var (hapticsToggle, hapticsPanel, hapticsLabel) = CreateToggleRow(content, "HapticsToggle", "Haptics", font, palette);
                var (reducedMotionToggle, reducedMotionPanel, reducedMotionLabel) = CreateToggleRow(content, "ReducedMotionToggle", "Reduced Motion", font, palette);

                CreateSpacer(content, "Spacer1");

                TextMeshProUGUI joystickSizeLabel = CreateRowText(content, "JoystickSizeLabel", "Joystick Size: Medium", LabelHeight, palette.SizeScale.SM, font, FontStyles.Normal);
                Slider joystickSizeSlider = BuildJoystickSizeSlider(content);

                CreateRowText(content, "JoystickModeLabel", "Joystick Mode", LabelHeight, palette.SizeScale.SM, font, FontStyles.Normal);
                TMP_Dropdown joystickModeDropdown = BuildJoystickModeDropdown(content, font);

                CreateSpacer(content, "Spacer2");

                Button closeButton = CreateActionButton(content, "CloseButton", "Close", CloseHeight,
                    StyleFactory.BtnNormal(), palette.ButtonFontColor, font, palette.SizeScale.MD, ownerStyled: false);

                TextMeshProUGUI versionLabel = CreateRowText(content, "VersionLabel", Application.version, SmallLabelHeight, palette.SizeScale.XS, font, FontStyles.Normal);
                versionLabel.color = new Color(0.6f, 0.6f, 0.6f, 1f);

                // ==================== dev menu (runtime-visible always, never compiled out) ====================
                var devMenuGo = new GameObject("DevMenuSection", typeof(RectTransform));
                devMenuGo.transform.SetParent(content, false);
                var devLayout = devMenuGo.AddComponent<VerticalLayoutGroup>();
                devLayout.spacing = 12f;
                devLayout.childAlignment = TextAnchor.UpperCenter;
                devLayout.childControlWidth = true;
                devLayout.childControlHeight = true;
                devLayout.childForceExpandWidth = true;
                devLayout.childForceExpandHeight = false;
                var devLayoutElement = devMenuGo.AddComponent<LayoutElement>();
                devLayoutElement.minHeight = SmallLabelHeight + 12f + RowHeight * 4f + 12f * 3f;
                devLayoutElement.preferredHeight = devLayoutElement.minHeight;

                var devLabel = CreateRowText(devMenuGo.transform, "DevMenuLabel", "Dev Menu", SmallLabelHeight, palette.SizeScale.SM, font, FontStyles.Normal);
                devLabel.color = new Color(1f, 0.5f, 0f, 1f);

                Color devTextColor = new Color(1f, 0.8f, 0.4f, 1f);
                // Owner-styled, not component-styled: these four are authored with the cyan
                // btn_secondary family, which StyleFactory.ButtonStyle doesn't know about (Close above
                // is the gold btn_normal family, so it stays component-styled) — see
                // AnimatedButton._ownerStyled's own doc.
                Button unlockAllButton = CreateActionButton(devMenuGo.transform, "UnlockAllArenasButton", "Unlock All Arenas", RowHeight,
                    StyleFactory.BtnSecondary(), devTextColor, font, palette.SizeScale.SM, ownerStyled: true);
                Button addCoinsButton = CreateActionButton(devMenuGo.transform, "AddCoinsButton", "Add 10000 Coins", RowHeight,
                    StyleFactory.BtnSecondary(), devTextColor, font, palette.SizeScale.SM, ownerStyled: true);
                (Button showSpriteShowcaseButton, TextMeshProUGUI showSpriteShowcaseLabel) = CreateActionButtonWithLabel(devMenuGo.transform,
                    "ShowSpriteShowcaseButton", "DemoLab Entry: OFF", RowHeight, StyleFactory.BtnSecondary(), devTextColor, font, palette.SizeScale.SM, ownerStyled: true);
                // Dev-menu-only entry point for TutorialOverlay until the user separately decides on
                // a player-facing trigger.
                Button howToPlayButton = CreateActionButton(devMenuGo.transform, "HowToPlayButton", "How to Play", RowHeight,
                    StyleFactory.BtnSecondary(), devTextColor, font, palette.SizeScale.SM, ownerStyled: true);

                GameObject tutorialOverlayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TutorialOverlayPrefabBuilder.PrefabPath);
                if (tutorialOverlayPrefab == null)
                    throw new FileNotFoundException(
                        $"SettingsModalPrefabBuilder: TutorialOverlay prefab missing at {TutorialOverlayPrefabBuilder.PrefabPath} — run TutorialOverlayPrefabBuilder.BuildAll first.");

                var settingsModal = root.AddComponent<SettingsModal>();
                var so = new SerializedObject(settingsModal);
                so.FindProperty("_musicToggle").objectReferenceValue = musicToggle;
                so.FindProperty("_musicPanel").objectReferenceValue = musicPanel;
                so.FindProperty("_musicLabel").objectReferenceValue = musicLabel;
                so.FindProperty("_soundToggle").objectReferenceValue = soundToggle;
                so.FindProperty("_soundPanel").objectReferenceValue = soundPanel;
                so.FindProperty("_soundLabel").objectReferenceValue = soundLabel;
                so.FindProperty("_hapticsToggle").objectReferenceValue = hapticsToggle;
                so.FindProperty("_hapticsPanel").objectReferenceValue = hapticsPanel;
                so.FindProperty("_hapticsLabel").objectReferenceValue = hapticsLabel;
                so.FindProperty("_reducedMotionToggle").objectReferenceValue = reducedMotionToggle;
                so.FindProperty("_reducedMotionPanel").objectReferenceValue = reducedMotionPanel;
                so.FindProperty("_reducedMotionLabel").objectReferenceValue = reducedMotionLabel;
                so.FindProperty("_joystickSizeSlider").objectReferenceValue = joystickSizeSlider;
                so.FindProperty("_joystickSizeLabel").objectReferenceValue = joystickSizeLabel;
                so.FindProperty("_joystickModeDropdown").objectReferenceValue = joystickModeDropdown;
                so.FindProperty("_closeButton").objectReferenceValue = closeButton;
                so.FindProperty("_backgroundButton").objectReferenceValue = background;
                so.FindProperty("_versionLabel").objectReferenceValue = versionLabel;
                so.FindProperty("_devMenuSection").objectReferenceValue = devMenuGo;
                so.FindProperty("_unlockAllArenasButton").objectReferenceValue = unlockAllButton;
                so.FindProperty("_addCoinsButton").objectReferenceValue = addCoinsButton;
                so.FindProperty("_showSpriteShowcaseButton").objectReferenceValue = showSpriteShowcaseButton;
                so.FindProperty("_showSpriteShowcaseLabel").objectReferenceValue = showSpriteShowcaseLabel;
                so.FindProperty("_howToPlayButton").objectReferenceValue = howToPlayButton;
                so.FindProperty("_tutorialOverlayPrefab").objectReferenceValue = tutorialOverlayPrefab;
                so.ApplyModifiedPropertiesWithoutUndo();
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

        // ==================== background / panel ====================

        private static Button BuildBackground(Transform parent)
        {
            var go = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            StretchFull((RectTransform)go.transform);

            var image = go.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.7f);

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // tap-anywhere-outside-the-panel-to-close catcher, no tint feedback needed.
            // No AnimatedButton on this scrim — it's a full-screen dismiss catcher, not a real action
            // button; scale/haptic feedback on every background tap would read as spurious feel.

            return button;
        }

        private static GlowPanel BuildPanel(Transform parent, ThemePalette palette)
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            rt.anchoredPosition = Vector2.zero;

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(StyleFactory.Modal());

            return panel;
        }

        // ==================== rows ====================

        private static TextMeshProUGUI CreateRowText(Transform parent, string name, string text, float height,
            float fontSize, TMP_FontAsset font, FontStyles fontStyle)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            var layoutElement = go.GetComponent<LayoutElement>();
            layoutElement.minHeight = height;
            layoutElement.preferredHeight = height;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.text = text;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.fontStyle = fontStyle;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void CreateSpacer(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var layoutElement = go.GetComponent<LayoutElement>();
            layoutElement.minHeight = SpacerHeight;
            layoutElement.preferredHeight = SpacerHeight;
        }

        private static (Toggle toggle, GlowPanel panel, TextMeshProUGUI label) CreateToggleRow(
            Transform parent, string name, string label, TMP_FontAsset font, ThemePalette palette)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Toggle), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            var layoutElement = go.GetComponent<LayoutElement>();
            layoutElement.minHeight = RowHeight;
            layoutElement.preferredHeight = RowHeight;

            var panel = go.GetComponent<GlowPanel>();
            // Initial visual only — SettingsModal.Awake re-applies from real GlobalState at runtime.
            panel.ApplyStyle(StyleFactory.SettingsToggleOff());

            var image = go.GetComponent<Image>();
            var toggle = go.GetComponent<Toggle>();
            toggle.targetGraphic = image;
            toggle.transition = Selectable.Transition.None; // GlowPanel owns the on/off visual, not Toggle's own tint/checkmark.
            toggle.isOn = false;

            var text = CreateText(panel.ContentRect, "Label", label, 0f, 0f, palette.SizeScale.SM, font, TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);

            return (toggle, panel, text);
        }

        // ==================== joystick size slider ====================

        private static Slider BuildJoystickSizeSlider(Transform parent)
        {
            var rootGo = new GameObject("JoystickSizeSlider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            rootGo.transform.SetParent(parent, false);

            var layoutElement = rootGo.GetComponent<LayoutElement>();
            layoutElement.minHeight = RowHeight;
            layoutElement.preferredHeight = RowHeight;

            var backgroundGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            backgroundGo.transform.SetParent(rootGo.transform, false);
            StretchFull((RectTransform)backgroundGo.transform);
            var backgroundImage = backgroundGo.GetComponent<Image>();
            backgroundImage.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            backgroundImage.type = Image.Type.Sliced;
            backgroundImage.color = new Color(1f, 1f, 1f, 0.15f);

            var fillAreaGo = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaGo.transform.SetParent(rootGo.transform, false);
            var fillAreaRt = (RectTransform)fillAreaGo.transform;
            fillAreaRt.anchorMin = new Vector2(0f, 0.3f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.7f);
            fillAreaRt.offsetMin = new Vector2(10f, 0f);
            fillAreaRt.offsetMax = new Vector2(-10f, 0f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillAreaGo.transform, false);
            StretchFull((RectTransform)fillGo.transform);
            var fillImage = fillGo.GetComponent<Image>();
            fillImage.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            fillImage.type = Image.Type.Sliced;
            fillImage.color = new Color(0f, 0.83f, 0.83f, 1f); // ThemePalette.NeonCyan.

            var handleAreaGo = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaGo.transform.SetParent(rootGo.transform, false);
            StretchFull((RectTransform)handleAreaGo.transform);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleAreaGo.transform, false);
            var handleRt = (RectTransform)handleGo.transform;
            handleRt.sizeDelta = new Vector2(RowHeight - 8f, RowHeight - 8f);
            var handleImage = handleGo.GetComponent<Image>();
            handleImage.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            handleImage.color = Color.white;

            var slider = rootGo.GetComponent<Slider>();
            slider.targetGraphic = handleImage;
            slider.fillRect = (RectTransform)fillGo.transform;
            slider.handleRect = handleRt;
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = false;
            slider.transition = Selectable.Transition.None;

            // Structural component only — SettingsModal.Awake subscribes to its Released event.
            // Commit-on-release (see SettingsModal class doc's fsync-storm note): PointerUp on this
            // GameObject fires regardless of where the drag ends, since Unity dispatches PointerUp to
            // whichever GameObject captured the initiating PointerDown.
            rootGo.AddComponent<SliderReleaseRelay>();

            return slider;
        }

        // ==================== joystick mode dropdown ====================

        private static TMP_Dropdown BuildJoystickModeDropdown(Transform parent, TMP_FontAsset font)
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

            GameObject dropdownGo = TMP_DefaultControls.CreateDropdown(resources);
            dropdownGo.name = "JoystickModeDropdown";
            dropdownGo.transform.SetParent(parent, false);

            var layoutElement = dropdownGo.AddComponent<LayoutElement>();
            layoutElement.minHeight = RowHeight;
            layoutElement.preferredHeight = RowHeight;

            var dropdown = dropdownGo.GetComponent<TMP_Dropdown>();
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string> { "Fixed", "Dynamic" }); // ordinal-matched to VirtualJoystickMode.

            // Re-theme caption/item text font only — the stock checkmark/arrow/background chrome is a
            // documented visual limitation (see class doc).
            if (dropdown.captionText != null)
            {
                dropdown.captionText.font = font;
                dropdown.captionText.color = Color.white;
            }
            if (dropdown.itemText != null)
                dropdown.itemText.font = font;

            return dropdown;
        }

        // ==================== action buttons ====================

        private static Button CreateActionButton(Transform parent, string name, string label, float height,
            GlowStyle style, Color textColor, TMP_FontAsset font, float fontSize, bool ownerStyled)
        {
            return CreateActionButtonWithLabel(parent, name, label, height, style, textColor, font, fontSize, ownerStyled).button;
        }

        private static (Button button, TextMeshProUGUI label) CreateActionButtonWithLabel(Transform parent, string name, string label, float height,
            GlowStyle style, Color textColor, TMP_FontAsset font, float fontSize, bool ownerStyled)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button), typeof(LayoutElement), typeof(AnimatedButton));
            go.transform.SetParent(parent, false);

            var layoutElement = go.GetComponent<LayoutElement>();
            layoutElement.minHeight = height;
            layoutElement.preferredHeight = height;

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(style);

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // GlowPanel owns the visual, matching every other button in this codebase.

            // ownerStyled is false for the gold btn_normal family (Close) — nothing else rewrites that
            // panel, so AnimatedButton drives its own hover/press/disabled style; a DevMenu label swap
            // (e.g. ShowSpriteShowcaseButton's ON/OFF text) is not a GlowPanel restyle either way. It's
            // true for the cyan btn_secondary family (the four dev-menu buttons), which
            // StyleFactory.ButtonStyle doesn't know about — see AnimatedButton._ownerStyled's own doc.
            var animatedButton = go.GetComponent<AnimatedButton>();
            var animatedSo = new SerializedObject(animatedButton);
            animatedSo.FindProperty("_glowPanel").objectReferenceValue = panel;
            animatedSo.FindProperty("_ownerStyled").boolValue = ownerStyled;
            animatedSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animatedButton);

            var text = CreateText(panel.ContentRect, "Label", label, 0f, 0f, fontSize, font, TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);
            text.color = textColor;
            text.fontStyle = FontStyles.Bold;

            return (button, text);
        }

        // ==================== small uGUI/TMP helpers (mirrors MainMenuSceneBuilder's/ArenaSelectSceneBuilder's) ====================

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float width, float height,
            float fontSize, TMP_FontAsset font, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.text = text;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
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
