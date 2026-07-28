using System.IO;
using TMPro;
using CapySwarm.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    public static class ConfirmModalPrefabBuilder
    {
        public const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/ConfirmModal.prefab";

        private const float PanelWidth = 620f;
        private const float PanelHeight = 340f;
        private const float ButtonHeight = 72f;

        [MenuItem("CapySwarm/Rebuild Confirm Modal Prefab")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Confirm Modal Prefab", "Built ConfirmModal.prefab.", "OK");
        }

        public static GameObject BuildAll()
        {
            EnsureFolder("Assets/CapySwarm/Content/Prefabs");
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/UI");

            var palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("ConfirmModalPrefabBuilder: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");
            TMP_FontAsset font = palette.KenneyFuture;
            if (font == null)
                throw new FileNotFoundException("ConfirmModalPrefabBuilder: ThemePalette.KenneyFuture is unset.");

            var root = new GameObject("ConfirmModal", typeof(RectTransform));
            try
            {
                var rootRt = (RectTransform)root.transform;
                StretchFull(rootRt);

                BuildBackground(rootRt);
                GlowPanel panel = BuildPanel(rootRt, palette);
                RectTransform content = panel.ContentRect;

                var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(28, 28, 24, 24);
                layout.spacing = 14f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                TextMeshProUGUI titleLabel = CreateRowText(content, "TitleLabel", "Confirm", 44f, palette.SizeScale.LG, font, FontStyles.Bold);
                TextMeshProUGUI bodyLabel = CreateRowText(content, "BodyLabel", "Are you sure?", 80f, palette.SizeScale.SM, font, FontStyles.Normal);
                bodyLabel.textWrappingMode = TextWrappingModes.Normal;

                (Button cancelButton, TextMeshProUGUI cancelLabel, Button confirmButton, TextMeshProUGUI confirmLabel) =
                    BuildButtonRow(content, font, palette);
                WireButtonNavigation(cancelButton, confirmButton);
                AddFocusTarget(cancelButton, palette.NeonCyan);
                AddFocusTarget(confirmButton, palette.NeonCyan);

                var confirmModal = root.AddComponent<ConfirmModal>();
                var so = new SerializedObject(confirmModal);
                so.FindProperty("_titleLabel").objectReferenceValue = titleLabel;
                so.FindProperty("_bodyLabel").objectReferenceValue = bodyLabel;
                so.FindProperty("_confirmButton").objectReferenceValue = confirmButton;
                so.FindProperty("_confirmButtonLabel").objectReferenceValue = confirmLabel;
                so.FindProperty("_cancelButton").objectReferenceValue = cancelButton;
                so.FindProperty("_cancelButtonLabel").objectReferenceValue = cancelLabel;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(confirmModal);

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (prefab == null)
                    throw new System.InvalidOperationException($"Failed to save Confirm modal prefab '{PrefabPath}'.");

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("ConfirmModalPrefabBuilder: BuildAll complete (ConfirmModal.prefab).");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ==================== background / panel ====================

        private static void BuildBackground(Transform parent)
        {
            var go = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            StretchFull((RectTransform)go.transform);

            var image = go.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.7f);
            image.raycastTarget = false;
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

        private static (Button cancelButton, TextMeshProUGUI cancelLabel, Button confirmButton, TextMeshProUGUI confirmLabel)
            BuildButtonRow(Transform parent, TMP_FontAsset font, ThemePalette palette)
        {
            var rowGo = new GameObject("Buttons", typeof(RectTransform), typeof(LayoutElement));
            rowGo.transform.SetParent(parent, false);
            var rowLayoutElement = rowGo.GetComponent<LayoutElement>();
            rowLayoutElement.minHeight = ButtonHeight;
            rowLayoutElement.preferredHeight = ButtonHeight;

            var rowLayout = rowGo.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 16f;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            rowLayout.childForceExpandHeight = true;

            (Button cancelButton, TextMeshProUGUI cancelLabel) = CreateActionButton(
                rowGo.transform, "CancelButton", "Cancel", StyleFactory.BtnSecondary(), Color.black, font, palette.SizeScale.MD, ownerStyled: true);
            (Button confirmButton, TextMeshProUGUI confirmLabel) = CreateActionButton(
                rowGo.transform, "ConfirmButton", "Confirm", StyleFactory.BtnNormal(), palette.ButtonFontColor, font, palette.SizeScale.MD, ownerStyled: false);

            return (cancelButton, cancelLabel, confirmButton, confirmLabel);
        }

        private static (Button button, TextMeshProUGUI label) CreateActionButton(Transform parent, string name, string label,
            GlowStyle style, Color textColor, TMP_FontAsset font, float fontSize, bool ownerStyled)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button), typeof(AnimatedButton));
            go.transform.SetParent(parent, false);

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(style);

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // GlowPanel owns the visual, matching every other button in this codebase.

            // Confirm is component-styled (gold btn_normal family — AnimatedButton drives its own
            // hover/press/disabled restyle). Cancel is owner-styled instead: it's authored with the
            // cyan btn_secondary family, which StyleFactory.ButtonStyle doesn't know about, so
            // AnimatedButton must drive scale/haptics only and never touch this GlowPanel (see
            // AnimatedButton._ownerStyled's own doc).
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

        private static void WireButtonNavigation(Button cancelButton, Button confirmButton)
        {
            Navigation cancelNavigation = cancelButton.navigation;
            cancelNavigation.mode = Navigation.Mode.Explicit;
            cancelNavigation.selectOnRight = confirmButton;
            cancelButton.navigation = cancelNavigation;

            Navigation confirmNavigation = confirmButton.navigation;
            confirmNavigation.mode = Navigation.Mode.Explicit;
            confirmNavigation.selectOnLeft = cancelButton;
            confirmButton.navigation = confirmNavigation;
        }

        private static void AddFocusTarget(Selectable selectable, Color color)
        {
            GameObject indicator = BuildFocusIndicator(selectable.transform, color);
            ScrollFocusTarget focusTarget = selectable.gameObject.AddComponent<ScrollFocusTarget>();
            var serialized = new SerializedObject(focusTarget);
            serialized.FindProperty("_focusIndicator").objectReferenceValue = indicator;
            serialized.ApplyModifiedPropertiesWithoutUndo();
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

        // ==================== small uGUI/TMP helpers (mirrors SettingsModalPrefabBuilder's own) ====================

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
