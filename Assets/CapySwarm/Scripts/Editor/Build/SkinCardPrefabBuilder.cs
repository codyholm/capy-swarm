using System.IO;
using TMPro;
using CapySwarm.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Builds the shop's fixed-size Skin Card prefab. Its inset content keeps a fixed,
    /// aspect-preserving character preview beside the plain skin name and state-owned action chip.
    /// </summary>
    public static class SkinCardPrefabBuilder
    {
        public const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/SkinCard.prefab";

        private const float NameRowHeight = 68f;
        private const float PreviewSize = 144f;
        private const float PreviewInset = 8f;
        private const int HorizontalPadding = 16;
        private const int VerticalPadding = 14;

        [MenuItem("CapySwarm/Rebuild Skin Card Prefab")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Skin Card Prefab", "Built SkinCard.prefab.", "OK");
        }

        public static GameObject BuildAll()
        {
            EnsureFolder("Assets/CapySwarm/Content/Prefabs");
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/UI");

            ThemePalette palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("SkinCardPrefabBuilder: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");
            if (palette.KenneyFuture == null || palette.NunitoBold == null || palette.EmojiSpriteAsset == null)
                throw new FileNotFoundException("SkinCardPrefabBuilder: KenneyFuture, NunitoBold, and EmojiSpriteAsset must all be assigned.");

            var root = new GameObject(
                "SkinCard",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel));
            try
            {
                RectTransform rootRect = (RectTransform)root.transform;
                rootRect.sizeDelta = new Vector2(
                    MenuSurfaceLayout.SkinCardWidth,
                    MenuSurfaceLayout.SkinCardHeight);

                GlowPanel framePanel = root.GetComponent<GlowPanel>();
                framePanel.ApplyStyle(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Locked));

                RectTransform content = framePanel.ContentRect;
                ConfigureContentLayout(content);
                (Image previewBacking, Image previewImage, TextMeshProUGUI previewFallbackText) =
                    BuildPreviewRegion(content, palette);
                Transform rightColumn = BuildRightColumn(content);
                TextMeshProUGUI nameText = BuildNameText(rightColumn, palette);
                (Button actionButton, GlowPanel actionButtonPanel, TextMeshProUGUI actionButtonText) =
                    BuildActionButton(rightColumn, palette);
                AddFocusTarget(actionButton, palette.NeonCyan);

                var skinCard = root.AddComponent<SkinCard>();
                var serialized = new SerializedObject(skinCard);
                serialized.FindProperty("_framePanel").objectReferenceValue = framePanel;
                serialized.FindProperty("_previewBacking").objectReferenceValue = previewBacking;
                serialized.FindProperty("_previewImage").objectReferenceValue = previewImage;
                serialized.FindProperty("_previewFallbackText").objectReferenceValue = previewFallbackText;
                serialized.FindProperty("_nameText").objectReferenceValue = nameText;
                serialized.FindProperty("_actionButtonPanel").objectReferenceValue = actionButtonPanel;
                serialized.FindProperty("_actionButton").objectReferenceValue = actionButton;
                serialized.FindProperty("_actionButtonText").objectReferenceValue = actionButtonText;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(skinCard);

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (prefab == null)
                    throw new System.InvalidOperationException($"Failed to save Skin card prefab '{PrefabPath}'.");

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("SkinCardPrefabBuilder: BuildAll complete (SkinCard.prefab).");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ConfigureContentLayout(RectTransform content)
        {
            var layout = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(
                HorizontalPadding,
                HorizontalPadding,
                VerticalPadding,
                VerticalPadding);
            layout.spacing = MenuSurfaceLayout.SmallGap;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }

        private static (Image backing, Image preview, TextMeshProUGUI fallback) BuildPreviewRegion(
            Transform parent,
            ThemePalette palette)
        {
            var regionObject = new GameObject(
                "PreviewRegion",
                typeof(RectTransform),
                typeof(LayoutElement));
            regionObject.transform.SetParent(parent, false);
            LayoutElement regionElement = regionObject.GetComponent<LayoutElement>();
            regionElement.minWidth = PreviewSize;
            regionElement.preferredWidth = PreviewSize;
            regionElement.minHeight = PreviewSize;
            regionElement.preferredHeight = PreviewSize;
            regionElement.flexibleWidth = 0f;
            regionElement.flexibleHeight = 0f;

            var backingObject = new GameObject(
                "PreviewBacking",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            backingObject.transform.SetParent(regionObject.transform, false);
            StretchFull((RectTransform)backingObject.transform);
            Image backing = backingObject.GetComponent<Image>();
            backing.color = palette.NeonCyanMuted;
            backing.raycastTarget = false;

            var previewObject = new GameObject(
                "PreviewImage",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            previewObject.transform.SetParent(regionObject.transform, false);
            RectTransform previewRect = (RectTransform)previewObject.transform;
            StretchFull(previewRect);
            previewRect.offsetMin = new Vector2(PreviewInset, PreviewInset);
            previewRect.offsetMax = new Vector2(-PreviewInset, -PreviewInset);
            Image preview = previewObject.GetComponent<Image>();
            preview.color = Color.white;
            preview.preserveAspect = true;
            preview.raycastTarget = false;
            preview.enabled = false;

            TextMeshProUGUI fallback = CreateText(
                regionObject.transform,
                "PreviewFallbackText",
                "?",
                palette.SizeScale.XL,
                palette.NunitoBold,
                TextAlignmentOptions.Center);
            StretchFull(fallback.rectTransform);
            fallback.color = Color.white;

            return (backing, preview, fallback);
        }

        private static Transform BuildRightColumn(Transform parent)
        {
            var columnObject = new GameObject(
                "RightColumn",
                typeof(RectTransform),
                typeof(LayoutElement),
                typeof(VerticalLayoutGroup));
            columnObject.transform.SetParent(parent, false);

            LayoutElement element = columnObject.GetComponent<LayoutElement>();
            element.minHeight = PreviewSize;
            element.preferredHeight = PreviewSize;
            element.flexibleWidth = 1f;

            VerticalLayoutGroup layout = columnObject.GetComponent<VerticalLayoutGroup>();
            layout.spacing = MenuSurfaceLayout.SmallGap;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return columnObject.transform;
        }

        private static TextMeshProUGUI BuildNameText(Transform parent, ThemePalette palette)
        {
            TextMeshProUGUI nameText = CreateRowText(
                parent,
                "NameText",
                "SKIN NAME",
                palette.SizeScale.MD,
                palette.NunitoBold,
                TextAlignmentOptions.MidlineLeft);
            LayoutElement element = nameText.GetComponent<LayoutElement>();
            element.minHeight = NameRowHeight;
            element.preferredHeight = NameRowHeight;
            element.flexibleWidth = 1f;
            return nameText;
        }

        private static (Button button, GlowPanel panel, TextMeshProUGUI label) BuildActionButton(
            Transform parent,
            ThemePalette palette)
        {
            var gameObject = new GameObject(
                "ActionButton",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel),
                typeof(Button),
                typeof(LayoutElement),
                typeof(AnimatedButton));
            gameObject.transform.SetParent(parent, false);

            LayoutElement layoutElement = gameObject.GetComponent<LayoutElement>();
            layoutElement.minHeight = MenuSurfaceLayout.ControlHeight;
            layoutElement.preferredHeight = MenuSurfaceLayout.ControlHeight;

            GlowPanel panel = gameObject.GetComponent<GlowPanel>();
            panel.ApplyStyle(StyleFactory.BtnNormal());
            Image image = gameObject.GetComponent<Image>();
            Button button = gameObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnUp = null;
            navigation.selectOnDown = null;
            navigation.selectOnLeft = null;
            navigation.selectOnRight = null;
            button.navigation = navigation;

            AnimatedButton animatedButton = gameObject.GetComponent<AnimatedButton>();
            var serialized = new SerializedObject(animatedButton);
            serialized.FindProperty("_glowPanel").objectReferenceValue = panel;
            serialized.FindProperty("_ownerStyled").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animatedButton);

            TextMeshProUGUI text = CreateText(
                panel.ContentRect,
                "Label",
                "EQUIP",
                palette.SizeScale.SM,
                palette.KenneyFuture,
                TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);
            return (button, panel, text);
        }

        private static TextMeshProUGUI CreateRowText(
            Transform parent,
            string name,
            string text,
            float fontSize,
            TMP_FontAsset font,
            TextAlignmentOptions alignment)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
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

        private static void StretchFull(RectTransform rectTransform)
        {
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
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
