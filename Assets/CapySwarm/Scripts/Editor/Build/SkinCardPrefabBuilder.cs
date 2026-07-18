using System.IO;
using TMPro;
using CapySwarm.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    public static class SkinCardPrefabBuilder
    {
        public const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/SkinCard.prefab";

        private const float CardWidth = 480f;
        private const float CardHeight = 220f;
        private const float ActionButtonHeight = 64f;

        [MenuItem("CapySwarm/Rebuild Skin Card Prefab")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Skin Card Prefab", "Built SkinCard.prefab.", "OK");
        }

        public static GameObject BuildAll()
        {
            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/UI");

            var palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("SkinCardPrefabBuilder: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");
            TMP_FontAsset font = palette.KenneyFuture;
            if (font == null)
                throw new FileNotFoundException("SkinCardPrefabBuilder: ThemePalette.KenneyFuture is unset.");

            var root = new GameObject("SkinCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel));
            try
            {
                // No LayoutElement here — the shop's SkinsGrid parent is a GridLayoutGroup, which
                // controls every child's size uniformly via its own cellSize and ignores
                // LayoutElement/RectTransform.sizeDelta entirely. This sizeDelta only matters for a
                // standalone instantiation with no such parent (e.g. an EditMode test).
                var rootRt = (RectTransform)root.transform;
                rootRt.sizeDelta = new Vector2(CardWidth, CardHeight);

                var framePanel = root.GetComponent<GlowPanel>();
                framePanel.ApplyStyle(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Locked)); // initial default — SkinCard.SetData restyles per state at runtime.

                RectTransform content = framePanel.ContentRect;
                var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(16, 16, 14, 14);
                layout.spacing = 12f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                TextMeshProUGUI nameText = CreateRowText(content, "NameText", "SKIN NAME", 48f, palette.SizeScale.SM, font, FontStyles.Bold);

                (Button actionButton, GlowPanel actionButtonPanel, TextMeshProUGUI actionButtonText) =
                    BuildActionButton(content, font, palette);

                var skinCard = root.AddComponent<SkinCard>();
                var so = new SerializedObject(skinCard);
                so.FindProperty("_framePanel").objectReferenceValue = framePanel;
                so.FindProperty("_nameText").objectReferenceValue = nameText;
                so.FindProperty("_actionButtonPanel").objectReferenceValue = actionButtonPanel;
                so.FindProperty("_actionButton").objectReferenceValue = actionButton;
                so.FindProperty("_actionButtonText").objectReferenceValue = actionButtonText;
                so.ApplyModifiedPropertiesWithoutUndo();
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

        // ==================== action button ====================

        private static (Button button, GlowPanel panel, TextMeshProUGUI label) BuildActionButton(
            Transform parent, TMP_FontAsset font, ThemePalette palette)
        {
            var go = new GameObject("ActionButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button), typeof(LayoutElement), typeof(AnimatedButton));
            go.transform.SetParent(parent, false);

            var layoutElement = go.GetComponent<LayoutElement>();
            layoutElement.minHeight = ActionButtonHeight;
            layoutElement.preferredHeight = ActionButtonHeight;

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(StyleFactory.BtnNormal()); // initial default — SkinCard.SetData restyles per state at runtime.

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // GlowPanel owns the visual, matching every other button in this codebase.

            // ownerStyled: true — SkinCard.SetData rewrites this exact panel's style per skin state
            // (locked/owned/equipped), so AnimatedButton must never fight it with its own hover/press style.
            var animatedButton = go.GetComponent<AnimatedButton>();
            var animatedSo = new SerializedObject(animatedButton);
            animatedSo.FindProperty("_glowPanel").objectReferenceValue = panel;
            animatedSo.FindProperty("_ownerStyled").boolValue = true;
            animatedSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animatedButton);

            var text = CreateText(panel.ContentRect, "Label", "EQUIP", 0f, 0f, palette.SizeScale.SM, font, TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);
            text.fontStyle = FontStyles.Bold;

            return (button, panel, text);
        }

        // ==================== small uGUI/TMP helpers (mirrors SettingsModalPrefabBuilder's own) ====================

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
