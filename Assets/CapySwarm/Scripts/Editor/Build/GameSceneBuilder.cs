using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using CapySwarm.Game;
using CapySwarm.Rendering;
using CapySwarm.Types;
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
    /// Authors <c>Assets/CapySwarm/Content/Scenes/Game.unity</c> (the playable Mall round) + <c>Bot.prefab</c>
    /// cross-references beats hand-authored YAML for GUID/fileID safety, and re-runs idempotently
    /// (the whole scene is rebuilt from an empty scene every call, so idempotence is automatic — no
    /// "does this already exist" branching needed).
    ///
    ///   Game            — GameController shell (all serialized refs wired here)
    ///   World           — arena mount (arena instance is added under here at runtime)
    ///     PlayerHerd    — HerdView (player = capybara set)
    ///     Bots          — empty container for BotManager-spawned bot HerdViews
    ///     Pickups       — PickupPool (4 pickup prefabs wired)
    ///   Camera          — orthographic Camera + FollowCamera
    ///   Canvas          — Screen-Space Overlay, CanvasScaler 1080×1920 match 0.5
    ///                     since the project's activeInputHandler is Input-System-only, mapping 04
    ///                     §4 touch/click routing — the legacy StandaloneInputModule would not work)
    ///
    /// Headless entry:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Build.GameSceneBuilder.BuildAll
    /// </summary>
    public static class GameSceneBuilder
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";

        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";
        private const string CapySetPath = "Assets/CapySwarm/Content/Art/Characters/Player/Base/CapybaraAnimationSet.asset";
        private const string HedgehogSetPath = "Assets/CapySwarm/Content/Art/Characters/Enemies/Hedgehog/HedgehogAnimationSet.asset";
        private const string ShadowSpritePath = "Assets/CapySwarm/Content/Art/Arenas/Shared/prop_shadow.png";

        private const string FoodPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Food.prefab";
        private const string CoinPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Coin.prefab";
        private const string ShieldPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Shield.prefab";
        private const string EnergyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Energy.prefab";

        private const string TmpFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static readonly Color PanelDim = new Color(0f, 0f, 0f, 0.7f);
        private static readonly Color ButtonColor = new Color(1f, 1f, 1f, 0.16f);
        private static readonly Color TextColor = Color.white;

        [MenuItem("CapySwarm/Rebuild Game Scene")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Game Scene", "Built Game.unity + Bot.prefab.", "OK");
        }

        public static void BuildAll()
        {
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/Herd");
            EnsureFolder("Assets/Scenes");

            GameObject botPrefab = BuildBotPrefab();
            BuildScene(botPrefab);
            RegisterSceneInBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("GameSceneBuilder: BuildAll complete (Game.unity + Bot.prefab).");
        }

        // ==================== Bot prefab ====================

        private static GameObject BuildBotPrefab()
        {
            var hedgehogSet = LoadRequired<CharacterAnimationSet>(HedgehogSetPath);
            var shadow = LoadRequired<Sprite>(ShadowSpritePath);

            var root = new GameObject("Bot");
            try
            {
                var view = root.AddComponent<HerdView>();
                ConfigureHerdView(view, isPlayer: false, hedgehogSet, hedgehogSet, shadow);

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BotPrefabPath);
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ==================== Scene ====================

        private static void BuildScene(GameObject botPrefab)
        {
            // AssetDatabase.LoadAssetAtPath BEFORE EditorSceneManager.NewScene(...) go stale — the
            // managed wrapper reports `== null` afterward, even though nothing touches that specific
            // object. Empirically confirmed with a diagnostic Debug.Log (registry was non-null right
            // after LoadRequired, then null immediately after the very next line, NewScene). This is
            // silently (nothing asserted their non-nullness) — only `_arenaRegistry` had a
            // `ValidateWiring` check, which is what caught it here. Fix: switch scenes FIRST, and load
            // every persistent asset reference AFTER, as close to its point of use as practical.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- World + herds + pickups ---
            var world = new GameObject("World");

            var playerHerdGo = new GameObject("PlayerHerd");
            playerHerdGo.transform.SetParent(world.transform, false);
            var playerHerd = playerHerdGo.AddComponent<HerdView>();
            var capySet = LoadRequired<CharacterAnimationSet>(CapySetPath);
            var shadow = LoadRequired<Sprite>(ShadowSpritePath);
            ConfigureHerdView(playerHerd, isPlayer: true, capySet, capySet, shadow);

            var botsGo = new GameObject("Bots");
            botsGo.transform.SetParent(world.transform, false);

            var pickupsGo = new GameObject("Pickups");
            pickupsGo.transform.SetParent(world.transform, false);
            var pickupPool = pickupsGo.AddComponent<PickupPool>();
            ConfigurePickupPool(pickupPool,
                LoadRequired<Pickup>(FoodPrefabPath), LoadRequired<Pickup>(CoinPrefabPath),
                LoadRequired<Pickup>(ShieldPrefabPath), LoadRequired<Pickup>(EnergyPrefabPath));

            // --- camera ---
            var cameraGo = new GameObject("Camera");
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 10f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.12f, 0.16f, 1f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            var followCamera = cameraGo.AddComponent<FollowCamera>();

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var hudGo = new GameObject("HUD", typeof(RectTransform));
            hudGo.transform.SetParent(canvasGo.transform, false);
            StretchFull(hudGo.GetComponent<RectTransform>());

            // --- controller (root); wiring happens LAST (see note below) ---
            var gameGo = new GameObject("Game");
            var controller = gameGo.AddComponent<GameController>();

            var font = LoadRequired<TMP_FontAsset>(TmpFontPath);
            VirtualJoystick joystick = BuildHud(hudGo.transform, controller, font);
            BuildEventSystem();

            // WireGameController is called ONCE, LAST, wiring `_arenaRegistry` from a FRESH
            // LoadAssetAtPath call taken right here (see the staleness note above).
            WireGameController(controller, LoadRequired<ArenaRegistry>(RegistryPath), world.transform,
                playerHerd, botsGo.transform, botPrefab, pickupPool, followCamera, joystick);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }


        private static VirtualJoystick BuildHud(Transform hudParent, GameController controller, TMP_FontAsset font)
        {
            VirtualJoystick joystick = BuildJoystick(hudParent);
            PauseMenu pauseMenu = BuildPauseMenu(hudParent, controller, font);
            BuildTopBar(hudParent, controller, pauseMenu, font);
            BuildResultsOverlay(hudParent, controller, font);
            return joystick;
        }

        private static void BuildTopBar(Transform hudParent, GameController controller, PauseMenu pauseMenu, TMP_FontAsset font)
        {
            var barGo = new GameObject("TopBar", typeof(RectTransform));
            barGo.transform.SetParent(hudParent, false);
            var barRt = (RectTransform)barGo.transform;
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(0f, 96f);

            var barImage = barGo.AddComponent<Image>();
            barImage.color = new Color(0f, 0f, 0f, 0.35f);
            barImage.raycastTarget = false;

            var layout = barGo.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 16, 16);
            layout.spacing = 24f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var timeText = CreateText(barRt, "TimeText", "0:00", 110f, 64f, 28, font, TextAlignmentOptions.MidlineLeft);
            var herdText = CreateText(barRt, "HerdSizeText", "Herd: 1", 150f, 64f, 28, font, TextAlignmentOptions.MidlineLeft);
            var livesText = CreateText(barRt, "LivesText", "Lives: 3", 130f, 64f, 28, font, TextAlignmentOptions.MidlineLeft);
            var scoreText = CreateText(barRt, "ScoreText", "Score: 0", 150f, 64f, 28, font, TextAlignmentOptions.MidlineLeft);
            var coinsText = CreateText(barRt, "CoinsText", "Coins: 0", 150f, 64f, 28, font, TextAlignmentOptions.MidlineLeft);
            var pauseButton = CreateButton(barRt, "PauseButton", "Pause", 140f, 64f, font);

            var hudGo = new GameObject("HUDController");
            hudGo.transform.SetParent(hudParent, false);
            var hud = hudGo.AddComponent<HUDController>();

            var so = new SerializedObject(hud);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_pauseMenu").objectReferenceValue = pauseMenu;
            so.FindProperty("_timeText").objectReferenceValue = timeText;
            so.FindProperty("_herdSizeText").objectReferenceValue = herdText;
            so.FindProperty("_livesText").objectReferenceValue = livesText;
            so.FindProperty("_scoreText").objectReferenceValue = scoreText;
            so.FindProperty("_coinsText").objectReferenceValue = coinsText;
            so.FindProperty("_pauseButton").objectReferenceValue = pauseButton;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }

        private static VirtualJoystick BuildJoystick(Transform hudParent)
        {
            var areaGo = new GameObject("Joystick", typeof(RectTransform));
            areaGo.transform.SetParent(hudParent, false);
            var areaRt = (RectTransform)areaGo.transform;
            areaRt.anchorMin = Vector2.zero;
            areaRt.anchorMax = Vector2.zero;
            areaRt.pivot = Vector2.zero;
            areaRt.sizeDelta = new Vector2(320f, 320f);
            areaRt.anchoredPosition = new Vector2(40f, 40f);

            var areaImage = areaGo.AddComponent<Image>();
            areaImage.color = new Color(0f, 0f, 0f, 0f);

            var backgroundRt = CreateJoystickVisual(areaGo.transform, "Background",
                "UI/Skin/Background.psd", 160f, new Color(1f, 1f, 1f, 0.25f));
            var knobRt = CreateJoystickVisual(areaGo.transform, "Knob",
                "UI/Skin/Knob.psd", 70f, new Color(1f, 1f, 1f, 0.6f));

            var joystick = areaGo.AddComponent<VirtualJoystick>();
            var so = new SerializedObject(joystick);
            so.FindProperty("_background").objectReferenceValue = backgroundRt;
            so.FindProperty("_knob").objectReferenceValue = knobRt;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(joystick);

            return joystick;
        }

        private static RectTransform CreateJoystickVisual(Transform parent, string name, string builtinSpritePath, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = Vector2.zero;

            var image = go.AddComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(builtinSpritePath);
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;

            return rt;
        }

        private static PauseMenu BuildPauseMenu(Transform hudParent, GameController controller, TMP_FontAsset font)
        {
            var rootGo = new GameObject("PauseMenu", typeof(RectTransform));
            rootGo.transform.SetParent(hudParent, false);
            StretchFull((RectTransform)rootGo.transform);

            RectTransform panel = CreatePanel(rootGo.transform, "Panel", PanelDim);
            RectTransform box = CreateCenteredBox(panel, "Box", 420f, 320f);

            CreateText(box, "Title", "Paused", 360f, 60f, 40, font, TextAlignmentOptions.Center);
            Button resume = CreateButton(box, "ResumeButton", "Resume", 300f, 70f, font);
            Button quit = CreateButton(box, "QuitButton", "Quit to Menu", 300f, 70f, font);
            var status = CreateText(box, "QuitStatusText", string.Empty, 360f, 50f, 20, font, TextAlignmentOptions.Center);

            var pauseMenu = rootGo.AddComponent<PauseMenu>();
            var so = new SerializedObject(pauseMenu);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_panelRoot").objectReferenceValue = panel.gameObject;
            so.FindProperty("_resumeButton").objectReferenceValue = resume;
            so.FindProperty("_quitButton").objectReferenceValue = quit;
            so.FindProperty("_quitStatusText").objectReferenceValue = status;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pauseMenu);

            return pauseMenu;
        }

        private static void BuildResultsOverlay(Transform hudParent, GameController controller, TMP_FontAsset font)
        {
            var rootGo = new GameObject("Results", typeof(RectTransform));
            rootGo.transform.SetParent(hudParent, false);
            StretchFull((RectTransform)rootGo.transform);

            RectTransform panel = CreatePanel(rootGo.transform, "Panel", PanelDim);
            RectTransform box = CreateCenteredBox(panel, "Box", 420f, 360f);

            CreateText(box, "Title", "Game Over", 360f, 60f, 40, font, TextAlignmentOptions.Center);
            var score = CreateText(box, "ScoreText", "Score: 0", 360f, 60f, 32, font, TextAlignmentOptions.Center);
            Button playAgain = CreateButton(box, "PlayAgainButton", "Play Again", 300f, 70f, font);
            Button quit = CreateButton(box, "QuitButton", "Quit to Menu", 300f, 70f, font);
            var status = CreateText(box, "QuitStatusText", string.Empty, 360f, 50f, 20, font, TextAlignmentOptions.Center);

            var results = rootGo.AddComponent<ResultsOverlay>();
            var so = new SerializedObject(results);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_panelRoot").objectReferenceValue = panel.gameObject;
            so.FindProperty("_scoreText").objectReferenceValue = score;
            so.FindProperty("_playAgainButton").objectReferenceValue = playAgain;
            so.FindProperty("_quitButton").objectReferenceValue = quit;
            so.FindProperty("_quitStatusText").objectReferenceValue = status;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(results);
        }

        private static void BuildEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        // ==================== small uGUI/TMP helpers ====================

        private static RectTransform CreatePanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            StretchFull(rt);
            var image = go.AddComponent<Image>();
            image.color = color;
            go.SetActive(false); // overlays start hidden; the owning MonoBehaviour toggles this root.
            return rt;
        }

        private static RectTransform CreateCenteredBox(Transform parent, string name, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = Vector2.zero;

            var image = go.AddComponent<Image>();
            image.color = new Color(0.08f, 0.08f, 0.1f, 0.95f);

            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 24, 24);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            return rt;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float width, float height,
            int fontSize, TMP_FontAsset font, TextAlignmentOptions alignment)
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
            tmp.color = TextColor;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(Transform parent, string name, string label, float width, float height, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);

            var image = go.AddComponent<Image>();
            image.color = ButtonColor;

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;

            var text = CreateText(go.transform, "Label", label, width, height, 24, font, TextAlignmentOptions.Center);
            StretchFull((RectTransform)text.transform);

            return button;
        }

        // ==================== serialized-field wiring ====================

        private static void ConfigureHerdView(HerdView view, bool isPlayer,
            CharacterAnimationSet heroSet, CharacterAnimationSet followerSet, Sprite shadow)
        {
            var so = new SerializedObject(view);
            so.FindProperty("_isPlayer").boolValue = isPlayer;
            so.FindProperty("_heroAnimationSet").objectReferenceValue = heroSet;
            so.FindProperty("_followerAnimationSet").objectReferenceValue = followerSet;
            so.FindProperty("_segmentShadowSprite").objectReferenceValue = shadow;
            so.ApplyModifiedPropertiesWithoutUndo();

            // SetDirty for the SAME reason WireGameController needs it: the animation-set references
            // are ScriptableObject ASSETS, which silently revert to null through SaveScene without an
            // explicit dirty (the Sprite shadow ref persists fine, the .asset refs do not). The scene
            // player HerdView shipped with null animation sets before this was added; prefab builds
            // (SaveAsPrefabAsset) persist regardless, but the scene path did not.
            EditorUtility.SetDirty(view);
        }

        private static void ConfigurePickupPool(PickupPool pool,
            Pickup food, Pickup coin, Pickup shield, Pickup energy)
        {
            var so = new SerializedObject(pool);
            so.FindProperty("_foodPrefab").objectReferenceValue = food;
            so.FindProperty("_coinPrefab").objectReferenceValue = coin;
            so.FindProperty("_shieldPrefab").objectReferenceValue = shield;
            so.FindProperty("_energyPrefab").objectReferenceValue = energy;
            so.ApplyModifiedPropertiesWithoutUndo();

            // SetDirty for the SAME reason WireGameController needs it: these four are prefab-ASSET
            // references, which silently revert to {fileID: 0} through SaveScene without an explicit
            // dirty. The scene shipped with all four null, so StartRound's initial food spawn threw
            // (PickupPool.Acquire -> InstantiatePrefab) instead of producing a playable round.
            EditorUtility.SetDirty(pool);
        }

        private static void WireGameController(GameController controller, ArenaRegistry registry,
            Transform worldMount, HerdView playerHerd, Transform botsContainer, GameObject botPrefab,
            PickupPool pickups, FollowCamera camera, VirtualJoystick joystick)
        {
            var so = new SerializedObject(controller);
            so.FindProperty("_arenaRegistry").objectReferenceValue = registry;
            so.FindProperty("_worldMount").objectReferenceValue = worldMount;
            so.FindProperty("_startArena").enumValueIndex = (int)ArenaId.Mall;
            so.FindProperty("_startMode").enumValueIndex = (int)GameMode.Endless;
            so.FindProperty("_playerHerd").objectReferenceValue = playerHerd;
            so.FindProperty("_botsContainer").objectReferenceValue = botsContainer;
            so.FindProperty("_botPrefab").objectReferenceValue = botPrefab;
            so.FindProperty("_pickups").objectReferenceValue = pickups;
            so.FindProperty("_camera").objectReferenceValue = camera;
            so.FindProperty("_joystick").objectReferenceValue = joystick;
            so.ApplyModifiedPropertiesWithoutUndo();

            // SetDirty is REQUIRED here: without it the ScriptableObject-asset reference
            // (_arenaRegistry) does not persist through SaveScene, even though scene-object and
            // prefab-GameObject references do (a Unity serialization quirk — all other refs saved fine
            // without it, but the SO asset ref silently reverted to null).
            EditorUtility.SetDirty(controller);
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

        // ==================== helpers ====================

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static T LoadRequired<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
                throw new FileNotFoundException($"GameSceneBuilder: required asset missing at {path} (type {typeof(T).Name}).");
            return asset;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
