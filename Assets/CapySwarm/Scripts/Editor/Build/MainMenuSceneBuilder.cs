using System.IO;
using System.Linq;
using TMPro;
using CapySwarm.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors <c>Assets/CapySwarm/Content/Scenes/MainMenu.unity</c> PROGRAMMATICALLY, same full-scene-rebuild-
    /// every-call pattern as <see cref="GameSceneBuilder"/>/
    /// <see cref="BootstrapSceneBuilder"/> — idempotent by construction, no GUID/fileID risk.
    ///
    /// Hierarchy:
    ///   Camera        — orthographic + AudioListener (standalone scene loaded Single — see the
    ///                   "Scene builders omit the AudioListener" trap this mirrors the fix for)
    ///   Canvas        — Screen-Space Overlay, CanvasScaler 1080x1920 match 0.5 (same as Game.unity)
    ///     Background  — full-rect BackgroundGradient (ThemePalette.MenuGradientTop/Bottom)
    ///       PatternOverlay — tiled pattern_34 sprite, always active, above the gradient
    ///     AmbientParticles  — AmbientParticlesUI (circle_05 sprite), above Background, below Content
    ///     Content     — SafeAreaFitter root
    ///       TapArea         — full-rect-minus-nav invisible Button (tap-anywhere-to-start)
    ///       CenterContent   — TapPrompt (NeonText), StatusText
    ///       VersionLabel    — bottom-left small text
    ///       BottomNavBar    — 3 GlowPanel-backed tabs (Home/Skins/Settings)
    ///   EventSystem   — InputSystemUIInputModule (required for uGUI input)
    ///
    /// GlobalState/AudioManager are NOT built here — they're DontDestroyOnLoad singletons that
    /// already exist by the time any scene switch reaches MainMenu (Bootstrap.unity's own, same
    /// convention Game.unity relies on — see BootstrapSceneBuilder's class doc).
    ///
    /// Headless entry:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Build.MainMenuSceneBuilder.BuildAll
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";

        private const float BottomNavHeight = 140f;

        [MenuItem("CapySwarm/Rebuild Main Menu Scene")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Main Menu Scene", "Built MainMenu.unity.", "OK");
        }

        public static void BuildAll()
        {
            EnsureFolder("Assets/CapySwarm/Content/Scenes");

            var palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("MainMenuSceneBuilder: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");
            TMP_FontAsset font = palette.KenneyFuture;
            if (font == null)
                throw new FileNotFoundException("MainMenuSceneBuilder: ThemePalette.KenneyFuture is unset.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildCamera();
            RectTransform canvasRt = BuildCanvas();
            RectTransform backgroundRt = BuildBackground(canvasRt, palette);

            // Loaded here, close to point of use — same ordering convention as settingsModalPrefab
            // below (these are plain project assets, not scene-authored, so the load itself is safe at
            // any point, but every other builder loads its non-scene assets right where they're used).
            Sprite patternSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Patterns/pattern_34.png");
            if (patternSprite == null)
                throw new FileNotFoundException("MainMenuSceneBuilder: pattern_34 sprite missing at Assets/CapySwarm/Content/Art/UI/Patterns/pattern_34.png.");
            BuildPatternOverlay(backgroundRt, patternSprite);

            Sprite particleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png");
            if (particleSprite == null)
                throw new FileNotFoundException("MainMenuSceneBuilder: circle_05 sprite missing at Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png.");
            BuildAmbientParticles(canvasRt, particleSprite);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(canvasRt, false);
            var contentRt = (RectTransform)contentGo.transform;
            StretchFull(contentRt);
            contentGo.AddComponent<SafeAreaFitter>();

            Button tapArea = BuildTapArea(contentRt);
            (TextMeshProUGUI tapPrompt, _) = BuildCenterContent(contentRt, font, palette);
            TextMeshProUGUI versionLabel = BuildVersionLabel(contentRt, font);
            BottomNavBar bottomNav = BuildBottomNavBar(contentRt, font, palette);

            BuildEventSystem();

            // Loaded here (well after NewScene above), close to its point of use — the ordering
            // rule (GameSceneBuilder.BuildScene's own doc): an AssetDatabase ref taken BEFORE NewScene
            // goes stale. This asset isn't scene-authored (it's a prefab, built independently by
            // SettingsModalPrefabBuilder), so the load itself is safe at any point; kept here anyway
            // for consistency with every other builder's convention.
            GameObject settingsModalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                SettingsModalPrefabBuilder.PrefabPath);
            if (settingsModalPrefab == null)
                throw new FileNotFoundException(
                    $"MainMenuSceneBuilder: SettingsModal prefab missing at {SettingsModalPrefabBuilder.PrefabPath} — run SettingsModalPrefabBuilder.BuildAll first.");

            var controllerGo = new GameObject("MainMenuController");
            var controller = controllerGo.AddComponent<MainMenuController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_tapArea").objectReferenceValue = tapArea;
            so.FindProperty("_tapPrompt").objectReferenceValue = tapPrompt;
            so.FindProperty("_versionLabel").objectReferenceValue = versionLabel;
            so.FindProperty("_bottomNav").objectReferenceValue = bottomNav;
            so.FindProperty("_settingsModalPrefab").objectReferenceValue = settingsModalPrefab;
            so.FindProperty("_modalRoot").objectReferenceValue = canvasRt;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);

            RegisterSceneInBuildSettings();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("MainMenuSceneBuilder: BuildAll complete (MainMenu.unity).");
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
            camera.cullingMask = 0; // pure UI scene — nothing in World space to render, canvas is ScreenSpaceOverlay anyway.
            // Standalone scene loaded Single (unloads whatever DontDestroyOnLoad-exempt listener was
            // in the previous scene) — needs its own AudioListener or AudioManager goes silent (same
            // fix GameSceneBuilder's Camera needed; see that builder's identical comment).
            cameraGo.AddComponent<AudioListener>();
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

        // ==================== content ====================

        private static Button BuildTapArea(Transform contentRt)
        {
            var go = new GameObject("TapArea", typeof(RectTransform));
            go.transform.SetParent(contentRt, false);
            var rt = (RectTransform)go.transform;
            // Full screen minus the bottom nav strip — tapping the nav itself must reach its own
            // buttons, not this whole-screen tap-to-start catcher underneath it.
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(0f, BottomNavHeight);
            rt.offsetMax = Vector2.zero;

            var image = go.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f); // invisible but still raycastable.

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // no default white-flash tint on an invisible hit area.

            WireAnimatedButton(button, glowPanel: null, ownerStyled: false); // plain image, no GlowPanel to restyle.
            return button;
        }

        private static (TextMeshProUGUI tapPrompt, TextMeshProUGUI statusText) BuildCenterContent(Transform contentRt, TMP_FontAsset font, ThemePalette palette)
        {
            var centerGo = new GameObject("CenterContent", typeof(RectTransform));
            centerGo.transform.SetParent(contentRt, false);
            var centerRt = (RectTransform)centerGo.transform;
            centerRt.anchorMin = new Vector2(0.5f, 0.5f);
            centerRt.anchorMax = new Vector2(0.5f, 0.5f);
            centerRt.pivot = new Vector2(0.5f, 0.5f);
            centerRt.sizeDelta = new Vector2(800f, 300f);
            centerRt.anchoredPosition = Vector2.zero;

            var title = CreateText(centerRt, "Title", "CAPY SWARM", 800f, 90f, palette.SizeScale.XXL, font, TextAlignmentOptions.Center);
            title.rectTransform.anchoredPosition = new Vector2(0f, 80f);
            title.color = Color.white;

            var tapPrompt = CreateText(centerRt, "TapPrompt", "TAP TO START", 800f, 60f, palette.SizeScale.LG, font, TextAlignmentOptions.Center);
            tapPrompt.rectTransform.anchoredPosition = new Vector2(0f, -20f);

            var statusText = CreateText(centerRt, "StatusText", string.Empty, 800f, 44f, palette.SizeScale.SM, font, TextAlignmentOptions.Center);
            statusText.rectTransform.anchoredPosition = new Vector2(0f, -80f);
            statusText.color = palette.NeonCyan;

            return (tapPrompt, statusText);
        }

        private static TextMeshProUGUI BuildVersionLabel(Transform contentRt, TMP_FontAsset font)
        {
            var go = new GameObject("VersionLabel", typeof(RectTransform));
            go.transform.SetParent(contentRt, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.sizeDelta = new Vector2(200f, 40f);
            rt.anchoredPosition = new Vector2(16f, BottomNavHeight + 8f);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = 16f;
            tmp.text = Application.version;
            tmp.alignment = TextAlignmentOptions.BottomLeft;
            tmp.color = new Color(1f, 1f, 1f, 0.5f);
            tmp.raycastTarget = false;
            return tmp;
        }

        // ==================== bottom nav ====================

        private static BottomNavBar BuildBottomNavBar(Transform contentRt, TMP_FontAsset font, ThemePalette palette)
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
            barImage.raycastTarget = false; // the row of tab buttons underneath handles input, the bar itself is just a backing color.

            var layout = rootGo.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 12, 12);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            (Button homeButton, GlowPanel homePanel, TextMeshProUGUI homeLabel) = CreateNavTab(rootRt, "HomeTab", "Home", font);
            (Button skinsButton, GlowPanel skinsPanel, TextMeshProUGUI skinsLabel) = CreateNavTab(rootRt, "SkinsTab", "Skins", font);
            (Button settingsButton, GlowPanel settingsPanel, TextMeshProUGUI settingsLabel) = CreateNavTab(rootRt, "SettingsTab", "Settings", font);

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

            return navBar;
        }

        private static (Button button, GlowPanel panel, TextMeshProUGUI label) CreateNavTab(Transform parent, string name, string label, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button));
            go.transform.SetParent(parent, false);

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None); // inactive by default; BottomNavBar.SetActiveTab restyles at runtime.

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // GlowPanel owns the active/inactive visual, not Selectable's built-in tint.

            // ownerStyled: true — BottomNavBar.SetActiveTab rewrites this exact panel's style at
            // runtime, so AnimatedButton must drive scale/haptics only and never fight it.
            WireAnimatedButton(button, panel, ownerStyled: true);

            var text = CreateText(panel.ContentRect, "Label", label, 0f, 0f, 22f, font, TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);
            // Initial color doesn't matter — BottomNavBar.UpdateVisuals (driven by MainMenuController.
            // OnEnable's SetActiveTab(Home)) overwrites it with TextActiveColor/TextInactiveColor the
            // moment the scene actually runs.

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

        // ==================== small uGUI/TMP helpers (mirrors GameSceneBuilder's) ====================

        /// <summary>Attaches <see cref="AnimatedButton"/> beside <paramref name="button"/> and
        /// serializes its <c>_glowPanel</c>/<c>_ownerStyled</c> fields explicitly — mirrors every
        /// other persisted-reference wire-up in this builder (SerializedObject + SetDirty) rather
        /// than relying on AnimatedButton.Awake's own GetComponent fallback to run at build time.</summary>
        private static void WireAnimatedButton(Button button, GlowPanel glowPanel, bool ownerStyled)
        {
            var animated = button.gameObject.AddComponent<AnimatedButton>();
            var so = new SerializedObject(animated);
            so.FindProperty("_glowPanel").objectReferenceValue = glowPanel;
            so.FindProperty("_ownerStyled").boolValue = ownerStyled;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animated);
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
