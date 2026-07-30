using System.IO;
using System.Linq;
using CapySwarm.Config;
using TMPro;
using CapySwarm.Game;
using CapySwarm.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    public static class SkinsShopSceneBuilder
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/SkinsShop.unity";
        private const string ArtCatalogPath = "Assets/CapySwarm/Content/Prefabs/ArtCatalog.asset";
        private const float BottomNavHeight = 140f;
        private const int SkinGridColumns = 2;

        [MenuItem("CapySwarm/Rebuild Skins Shop Scene")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Skins Shop Scene", "Built SkinsShop.unity.", "OK");
        }

        public static void BuildAll()
        {
            EnsureFolder("Assets/CapySwarm/Content/Scenes");

            var palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("SkinsShopSceneBuilder: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");
            TMP_FontAsset font = palette.KenneyFuture;
            if (font == null)
                throw new FileNotFoundException("SkinsShopSceneBuilder: ThemePalette.KenneyFuture is unset.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildCamera();
            RectTransform canvasRt = BuildCanvas();
            RectTransform backgroundRt = BuildBackground(canvasRt, palette);

            // Loaded here, close to point of use — same ordering convention as the prefab loads below
            // (these are plain project assets, not scene-authored, so the load itself is safe at any
            // point, but every other builder loads its non-scene assets right where they're used).
            Sprite patternSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Patterns/pattern_34.png");
            if (patternSprite == null)
                throw new FileNotFoundException("SkinsShopSceneBuilder: pattern_34 sprite missing at Assets/CapySwarm/Content/Art/UI/Patterns/pattern_34.png.");
            BuildPatternOverlay(backgroundRt, patternSprite);

            Sprite particleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png");
            if (particleSprite == null)
                throw new FileNotFoundException("SkinsShopSceneBuilder: circle_05 sprite missing at Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png.");
            BuildAmbientParticles(canvasRt, particleSprite);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(canvasRt, false);
            var contentRt = (RectTransform)contentGo.transform;
            StretchFull(contentRt);
            contentGo.AddComponent<SafeAreaFitter>();

            TextMeshProUGUI titleText = BuildTitleText(contentRt, font, palette);
            TextMeshProUGUI coinsLabel = BuildCoinsLabel(contentRt, font, palette);
            RectTransform skinsGrid = BuildSkinsGrid(contentRt);
            Button backButton = BuildBackButton(contentRt, font, palette);
            (BottomNavBar bottomNav, Button homeTabButton, Button skinsTabButton, Button settingsTabButton) =
                BuildBottomNavBar(contentRt, font, palette);

            BuildEventSystem();

            // Loaded here, close to point of use, matching the other menu scene builders.
            GameObject settingsModalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                SettingsModalPrefabBuilder.PrefabPath);
            if (settingsModalPrefab == null)
                throw new FileNotFoundException(
                    $"SkinsShopSceneBuilder: SettingsModal prefab missing at {SettingsModalPrefabBuilder.PrefabPath} — run SettingsModalPrefabBuilder.BuildAll first.");

            GameObject confirmModalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                ConfirmModalPrefabBuilder.PrefabPath);
            if (confirmModalPrefab == null)
                throw new FileNotFoundException(
                    $"SkinsShopSceneBuilder: ConfirmModal prefab missing at {ConfirmModalPrefabBuilder.PrefabPath} — run ConfirmModalPrefabBuilder.BuildAll first.");

            GameObject skinCardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                SkinCardPrefabBuilder.PrefabPath);
            if (skinCardPrefab == null)
                throw new FileNotFoundException(
                    $"SkinsShopSceneBuilder: SkinCard prefab missing at {SkinCardPrefabBuilder.PrefabPath} — run SkinCardPrefabBuilder.BuildAll first.");

            ArtCatalog artCatalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath);
            if (artCatalog == null)
                throw new FileNotFoundException(
                    $"SkinsShopSceneBuilder: ArtCatalog missing at {ArtCatalogPath} — run ArtCatalogBuilder.BuildAll first.");

            var controllerGo = new GameObject("SkinsShopController");
            var controller = controllerGo.AddComponent<SkinsShopController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_coinsLabel").objectReferenceValue = coinsLabel;
            so.FindProperty("_skinsGrid").objectReferenceValue = skinsGrid;
            so.FindProperty("_skinCardPrefab").objectReferenceValue = skinCardPrefab;
            so.FindProperty("_artCatalog").objectReferenceValue = artCatalog;
            so.FindProperty("_backButton").objectReferenceValue = backButton;
            so.FindProperty("_bottomNav").objectReferenceValue = bottomNav;
            so.FindProperty("_homeTabButton").objectReferenceValue = homeTabButton;
            so.FindProperty("_skinsTabButton").objectReferenceValue = skinsTabButton;
            so.FindProperty("_settingsTabButton").objectReferenceValue = settingsTabButton;
            so.FindProperty("_settingsModalPrefab").objectReferenceValue = settingsModalPrefab;
            so.FindProperty("_modalRoot").objectReferenceValue = canvasRt;
            so.FindProperty("_confirmModalPrefab").objectReferenceValue = confirmModalPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);

            // Title text isn't wired into the controller (no live state drives it — the same "self-
            // contained decoration" treatment MainMenuSceneBuilder gives its own Title text).
            _ = titleText;

            RegisterSceneInBuildSettings();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("SkinsShopSceneBuilder: BuildAll complete (SkinsShop.unity).");
        }

        // ==================== camera / canvas / background ====================

        private static void BuildCamera()
        {
            var cameraGo = new GameObject("Camera");
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 10f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.cullingMask = 0; // pure UI scene.
            cameraGo.AddComponent<AudioListener>(); // standalone Single-loaded scene needs its own (GameSceneBuilder/MainMenuSceneBuilder's identical fix).
        }

        private static RectTransform BuildCanvas()
        {
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return (RectTransform)canvasGo.transform;
        }

        private static RectTransform BuildBackground(Transform canvasRt, ThemePalette palette)
        {
            var go = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(BackgroundGradient));
            go.transform.SetParent(canvasRt, false);
            var rt = (RectTransform)go.transform;
            StretchFull(rt);

            var gradient = go.GetComponent<BackgroundGradient>();
            gradient.Apply(palette.MenuGradientTop, palette.MenuGradientBottom);
            return rt;
        }

        private static void BuildPatternOverlay(Transform backgroundRt, Sprite patternSprite)
        {
            var go = new GameObject("PatternOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(backgroundRt, false);
            StretchFull((RectTransform)go.transform);

            var image = go.GetComponent<Image>();
            image.sprite = patternSprite;
            image.type = Image.Type.Tiled;
            image.color = new Color(1f, 1f, 1f, 0.005f);
            image.raycastTarget = false;
            EditorUtility.SetDirty(image);
        }

        private static void BuildAmbientParticles(Transform canvasRt, Sprite particleSprite)
        {
            var go = new GameObject("AmbientParticles", typeof(RectTransform));
            go.transform.SetParent(canvasRt, false);
            StretchFull((RectTransform)go.transform);

            var particles = go.AddComponent<AmbientParticlesUI>();
            var so = new SerializedObject(particles);
            so.FindProperty("_particleSprite").objectReferenceValue = particleSprite;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(particles);
        }

        // ==================== header ====================

        private static TextMeshProUGUI BuildTitleText(Transform contentRt, TMP_FontAsset font, ThemePalette palette)
        {
            var text = CreateText(contentRt, "TitleText", string.Empty, 800f, 70f, palette.SizeScale.XL, font, TextAlignmentOptions.Center);
            text.fontStyle = FontStyles.Bold;
            EmojiTextUtil.Apply(text, "👗 SKINS SHOP");
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -60f);
            return text;
        }

        private static TextMeshProUGUI BuildCoinsLabel(Transform contentRt, TMP_FontAsset font, ThemePalette palette)
        {
            var text = CreateText(contentRt, "CoinsLabel", string.Empty, 400f, 50f, palette.SizeScale.LG, font, TextAlignmentOptions.Center);
            // Baked through EmojiTextUtil.Apply rather than a raw literal (real tofu bug, QA-20): this
            // design-time text ships in the scene file as-is until SkinsShopController.OnEnable ever
            // runs, which never happens under Edit-Mode-only tooling — a raw "💰 0" literal on the base
            // font (no emoji glyphs) rendered as a missing-glyph tofu box in exactly that capture.
            EmojiTextUtil.Apply(text, "💰 0");
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -140f);
            return text;
        }

        // ==================== skins grid (populated at runtime by SkinsShopController) ====================

        private static RectTransform BuildSkinsGrid(Transform contentRt)
        {
            int rowCount = (Skins.DefaultSkins.Count + SkinGridColumns - 1) / SkinGridColumns;
            var go = new GameObject("SkinsGrid", typeof(RectTransform));
            go.transform.SetParent(contentRt, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(
                SkinGridColumns * MenuSurfaceLayout.SkinCardWidth +
                    (SkinGridColumns - 1) * MenuSurfaceLayout.SkinGridGap,
                rowCount * MenuSurfaceLayout.SkinCardHeight +
                    (rowCount - 1) * MenuSurfaceLayout.SkinGridGap);
            rt.anchoredPosition = new Vector2(0f, -220f);

            var grid = go.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(
                MenuSurfaceLayout.SkinCardWidth,
                MenuSurfaceLayout.SkinCardHeight);
            grid.spacing = new Vector2(
                MenuSurfaceLayout.SkinGridGap,
                MenuSurfaceLayout.SkinGridGap);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = SkinGridColumns;

            return rt;
        }

        // ==================== back button ====================

        private static Button BuildBackButton(Transform contentRt, TMP_FontAsset font, ThemePalette palette)
        {
            var go = new GameObject("BackButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button));
            go.transform.SetParent(contentRt, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(360f, 72f);
            rt.anchoredPosition = new Vector2(0f, BottomNavHeight + 40f);

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(StyleFactory.BtnSecondary());

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // GlowPanel owns the visual, matching every other button in this codebase.
            SetEmptyExplicitNavigation(button);

            // ownerStyled: true — BackButton is authored with the cyan btn_secondary family, which
            // StyleFactory.ButtonStyle doesn't know about (it only maps the gold btn_normal/hover/
            // pressed/disabled family), so AnimatedButton must drive scale/haptics only and never
            // touch this GlowPanel (see AnimatedButton._ownerStyled's own doc). Unlike the bottom-nav
            // tabs below, nothing else ever rewrites BackButton's panel — the bypass is for the
            // authored-style-family reason, not the owner-rewrites-it reason.
            WireAnimatedButton(button, panel, ownerStyled: true);
            AddFocusTarget(button, palette.NeonCyan);

            var label = CreateText(panel.ContentRect, "Label", "BACK", 0f, 0f, palette.SizeScale.MD, font, TextAlignmentOptions.Center);
            StretchFull(label.rectTransform);
            label.color = Color.black;
            label.fontStyle = FontStyles.Bold;

            return button;
        }

        // ==================== bottom nav (mirrors MainMenuSceneBuilder's/ArenaSelectSceneBuilder's own) ====================

        private static (BottomNavBar navigation, Button home, Button skins, Button settings) BuildBottomNavBar(
            Transform contentRt,
            TMP_FontAsset font,
            ThemePalette palette)
        {
            var rootGo = new GameObject("BottomNavBar", typeof(RectTransform));
            rootGo.transform.SetParent(contentRt, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = new Vector2(0f, 0f);
            rootRt.anchorMax = new Vector2(1f, 0f);
            rootRt.pivot = new Vector2(0.5f, 0f);
            rootRt.sizeDelta = new Vector2(0f, BottomNavHeight);
            rootRt.anchoredPosition = Vector2.zero;

            var barImage = rootGo.AddComponent<Image>();
            barImage.color = palette.BottomNavBg;
            barImage.raycastTarget = false;

            var layout = rootGo.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 12, 12);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            (Button homeButton, GlowPanel homePanel, TextMeshProUGUI homeLabel) = CreateNavTab(rootRt, "HomeTab", "Home", font, palette);
            (Button skinsButton, GlowPanel skinsPanel, TextMeshProUGUI skinsLabel) = CreateNavTab(rootRt, "SkinsTab", "Skins", font, palette);
            (Button settingsButton, GlowPanel settingsPanel, TextMeshProUGUI settingsLabel) = CreateNavTab(rootRt, "SettingsTab", "Settings", font, palette);

            var navBar = rootGo.AddComponent<BottomNavBar>();
            var so = new SerializedObject(navBar);
            so.FindProperty("_homeButton").objectReferenceValue = homeButton;
            so.FindProperty("_skinsButton").objectReferenceValue = skinsButton;
            so.FindProperty("_settingsButton").objectReferenceValue = settingsButton;
            so.FindProperty("_homePanel").objectReferenceValue = homePanel;
            so.FindProperty("_skinsPanel").objectReferenceValue = skinsPanel;
            so.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;
            so.FindProperty("_homeLabel").objectReferenceValue = homeLabel;
            so.FindProperty("_skinsLabel").objectReferenceValue = skinsLabel;
            so.FindProperty("_settingsLabel").objectReferenceValue = settingsLabel;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(navBar);

            return (navBar, homeButton, skinsButton, settingsButton);
        }

        private static (Button button, GlowPanel panel, TextMeshProUGUI label) CreateNavTab(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            ThemePalette palette)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button));
            go.transform.SetParent(parent, false);

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None);

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            SetEmptyExplicitNavigation(button);

            // ownerStyled: true — BottomNavBar.SetActiveTab rewrites this exact panel's style at
            // runtime, so AnimatedButton must drive scale/haptics only and never fight it.
            WireAnimatedButton(button, panel, ownerStyled: true);
            AddFocusTarget(button, palette.NeonCyan);

            var text = CreateText(panel.ContentRect, "Label", label, 0f, 0f, 22f, font, TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);

            return (button, panel, text);
        }

        private static void BuildEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        // ==================== build settings ====================

        private static void RegisterSceneInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath))
                return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ==================== small uGUI/TMP helpers (mirrors MainMenuSceneBuilder's/ArenaSelectSceneBuilder's) ====================

        /// <summary>Attaches <see cref="AnimatedButton"/> beside <paramref name="button"/> and
        /// serializes its <c>_glowPanel</c>/<c>_ownerStyled</c> fields explicitly — mirrors
        /// MainMenuSceneBuilder's identical helper.</summary>
        private static void WireAnimatedButton(Button button, GlowPanel glowPanel, bool ownerStyled)
        {
            var animated = button.gameObject.AddComponent<AnimatedButton>();
            var so = new SerializedObject(animated);
            so.FindProperty("_glowPanel").objectReferenceValue = glowPanel;
            so.FindProperty("_ownerStyled").boolValue = ownerStyled;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animated);
        }

        private static void SetEmptyExplicitNavigation(Selectable selectable)
        {
            Navigation navigation = selectable.navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnUp = null;
            navigation.selectOnDown = null;
            navigation.selectOnLeft = null;
            navigation.selectOnRight = null;
            selectable.navigation = navigation;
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
