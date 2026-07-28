using System.IO;
using TMPro;
using CapySwarm.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    public static class TutorialOverlayPrefabBuilder
    {
        public const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/TutorialOverlay.prefab";

        private const float PanelWidth = 540f;
        private const float PanelHeight = 560f;
        private const float PagesHeight = 280f;
        private const float DotSize = 12f;
        private const float NavButtonHeight = 56f;
        private const float CloseButtonHeight = 56f;

        private static readonly (string Header, string Body)[] Pages =
        {
            ("🕹️ Movement",
                "Touch: Drag the joystick to move\nDesktop: WASD or Arrow keys\n\nYour capy follows where you lead!"),
            ("🍎 Food & Growth",
                "Collect food to grow your swarm\nEach food = +1 follower\n\nBigger swarm = higher score!"),
            ("⚔️ Battles & Obstacles",
                "Collide with smaller herds to absorb them\nAvoid larger herds — you'll shrink!\n\nWatch out for obstacles ⚠️"),
            ("🎮 Modes & Power-ups",
                "BATTLE: 3 lives, survive as long as you can\nChoose upgrades every score threshold\n\nPickups:\n🛡️ Shield — blocks one hit\n💚 Energy — restores a life (Battle only)"),
        };

        [MenuItem("CapySwarm/Rebuild Tutorial Overlay Prefab")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Tutorial Overlay Prefab", "Built TutorialOverlay.prefab.", "OK");
        }

        public static GameObject BuildAll()
        {
            EnsureFolder("Assets/CapySwarm/Content/Prefabs");
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/UI");

            var palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("TutorialOverlayPrefabBuilder: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");
            TMP_FontAsset font = palette.KenneyFuture;
            if (font == null)
                throw new FileNotFoundException("TutorialOverlayPrefabBuilder: ThemePalette.KenneyFuture is unset.");

            var root = new GameObject("TutorialOverlay", typeof(RectTransform));
            try
            {
                var rootRt = (RectTransform)root.transform;
                StretchFull(rootRt);

                BuildBackground(rootRt);
                GlowPanel panel = BuildPanel(rootRt, palette);
                RectTransform content = panel.ContentRect;

                var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(24, 24, 20, 20);
                layout.spacing = 14f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                CreateRowText(content, "TitleLabel", "❓ How to Play", 50f, palette.SizeScale.XL, font, FontStyles.Bold);

                GameObject[] pageObjects = BuildPages(content, font, palette);
                Image[] dots = BuildPageIndicator(content, Pages.Length);
                (Button prevButton, Button nextButton) = BuildNavRow(content, font, palette);
                Button closeButton = BuildCloseButton(content, font, palette);

                var overlay = root.AddComponent<TutorialOverlay>();
                var so = new SerializedObject(overlay);
                var pagesProp = so.FindProperty("_pages");
                pagesProp.arraySize = pageObjects.Length;
                for (int i = 0; i < pageObjects.Length; i++)
                    pagesProp.GetArrayElementAtIndex(i).objectReferenceValue = pageObjects[i];

                var dotsProp = so.FindProperty("_dots");
                dotsProp.arraySize = dots.Length;
                for (int i = 0; i < dots.Length; i++)
                    dotsProp.GetArrayElementAtIndex(i).objectReferenceValue = dots[i];

                so.FindProperty("_prevButton").objectReferenceValue = prevButton;
                so.FindProperty("_nextButton").objectReferenceValue = nextButton;
                so.FindProperty("_closeButton").objectReferenceValue = closeButton;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(overlay);

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (prefab == null)
                    throw new System.InvalidOperationException($"Failed to save Tutorial overlay prefab '{PrefabPath}'.");

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("TutorialOverlayPrefabBuilder: BuildAll complete (TutorialOverlay.prefab).");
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
            image.color = new Color(0f, 0f, 0f, 0.75f);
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

        // ==================== pages ====================

        private static GameObject[] BuildPages(Transform parent, TMP_FontAsset font, ThemePalette palette)
        {
            var pagesRootGo = new GameObject("Pages", typeof(RectTransform), typeof(LayoutElement));
            pagesRootGo.transform.SetParent(parent, false);
            var layoutElement = pagesRootGo.GetComponent<LayoutElement>();
            layoutElement.minHeight = PagesHeight;
            layoutElement.preferredHeight = PagesHeight;

            var pageObjects = new GameObject[Pages.Length];
            for (int i = 0; i < Pages.Length; i++)
            {
                var (header, body) = Pages[i];
                var pageGo = new GameObject($"Page{i + 1}", typeof(RectTransform));
                pageGo.transform.SetParent(pagesRootGo.transform, false);
                StretchFull((RectTransform)pageGo.transform);

                var pageLayout = pageGo.AddComponent<VerticalLayoutGroup>();
                pageLayout.spacing = 10f;
                pageLayout.childAlignment = TextAnchor.UpperCenter;
                pageLayout.childControlWidth = true;
                pageLayout.childControlHeight = true;
                pageLayout.childForceExpandWidth = true;
                pageLayout.childForceExpandHeight = false;

                CreateRowText(pageGo.transform, "Header", header, 40f, palette.SizeScale.LG, font, FontStyles.Bold);
                var bodyText = CreateRowText(pageGo.transform, "Body", body, 200f, palette.SizeScale.SM, font, FontStyles.Normal);
                bodyText.textWrappingMode = TextWrappingModes.Normal;

                pageGo.SetActive(i == 0);
                pageObjects[i] = pageGo;
            }

            return pageObjects;
        }

        private static Image[] BuildPageIndicator(Transform parent, int count)
        {
            var rowGo = new GameObject("PageIndicator", typeof(RectTransform), typeof(LayoutElement));
            rowGo.transform.SetParent(parent, false);
            var rowLayoutElement = rowGo.GetComponent<LayoutElement>();
            rowLayoutElement.minHeight = DotSize;
            rowLayoutElement.preferredHeight = DotSize;

            var layout = rowGo.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var dots = new Image[count];
            for (int i = 0; i < count; i++)
            {
                var dotGo = new GameObject($"Dot{i + 1}", typeof(RectTransform), typeof(Image));
                dotGo.transform.SetParent(rowGo.transform, false);
                var rt = (RectTransform)dotGo.transform;
                rt.sizeDelta = new Vector2(DotSize, DotSize);

                var image = dotGo.GetComponent<Image>();
                image.color = i == 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                image.raycastTarget = false;
                dots[i] = image;
            }

            return dots;
        }

        // ==================== nav / close ====================

        private static (Button prev, Button next) BuildNavRow(Transform parent, TMP_FontAsset font, ThemePalette palette)
        {
            var rowGo = new GameObject("Nav", typeof(RectTransform), typeof(LayoutElement));
            rowGo.transform.SetParent(parent, false);
            var rowLayoutElement = rowGo.GetComponent<LayoutElement>();
            rowLayoutElement.minHeight = NavButtonHeight;
            rowLayoutElement.preferredHeight = NavButtonHeight;

            var layout = rowGo.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            Button prevButton = CreateActionButton(rowGo.transform, "PrevButton", "Prev", StyleFactory.BtnSecondary(), Color.black, font, palette.SizeScale.SM, ownerStyled: true);
            Button nextButton = CreateActionButton(rowGo.transform, "NextButton", "Next", StyleFactory.BtnSecondary(), Color.black, font, palette.SizeScale.SM, ownerStyled: true);

            return (prevButton, nextButton);
        }

        private static Button BuildCloseButton(Transform parent, TMP_FontAsset font, ThemePalette palette)
        {
            return CreateActionButton(parent, "CloseButton", "Close", StyleFactory.BtnNormal(), palette.ButtonFontColor, font, palette.SizeScale.MD, ownerStyled: false, fixedHeight: CloseButtonHeight);
        }

        private static Button CreateActionButton(Transform parent, string name, string label, GlowStyle style,
            Color textColor, TMP_FontAsset font, float fontSize, bool ownerStyled, float? fixedHeight = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button), typeof(AnimatedButton));
            go.transform.SetParent(parent, false);

            if (fixedHeight.HasValue)
            {
                var layoutElement = go.AddComponent<LayoutElement>();
                layoutElement.minHeight = fixedHeight.Value;
                layoutElement.preferredHeight = fixedHeight.Value;
            }

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(style);

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // GlowPanel owns the visual, matching every other button in this codebase.

            // Close is component-styled (gold btn_normal family — AnimatedButton drives its own
            // hover/press/disabled restyle). Prev/Next are owner-styled instead: they're authored with
            // the cyan btn_secondary family, which StyleFactory.ButtonStyle doesn't know about, so
            // AnimatedButton must drive scale/haptics only and never touch their GlowPanel (see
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

            return button;
        }

        // ==================== rows / small uGUI/TMP helpers (mirrors ConfirmModalPrefabBuilder's own) ====================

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
            EmojiTextUtil.Apply(tmp, text);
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
