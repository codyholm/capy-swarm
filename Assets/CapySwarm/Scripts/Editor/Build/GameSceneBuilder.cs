using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using CapySwarm.Editor.Import;
using CapySwarm.Game;
using CapySwarm.Rendering;
using CapySwarm.Types;
using CapySwarm.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors <c>Assets/CapySwarm/Content/Scenes/Game.unity</c> (the playable Mall round) + <c>Bot.prefab</c>
    /// programmatically, following this codebase's builder precedent — a full scene with wired
    /// cross-references beats hand-authored YAML for GUID/fileID safety, and re-runs idempotently
    /// (the whole scene is rebuilt from an empty scene every call, so idempotence is automatic — no
    /// "does this already exist" branching needed).
    ///
    /// Hierarchy:
    ///   Game            — GameController shell (all serialized refs wired here)
    ///   World           — arena mount (arena instance is added under here at runtime)
    ///     PlayerHerd    — HerdView (player = capybara set)
    ///     Bots          — empty container for BotManager-spawned bot HerdViews
    ///     Pickups       — PickupPool (4 pickup prefabs wired)
    ///   Camera          — orthographic Camera + FollowCamera
    ///   Canvas          — Screen-Space Overlay, CanvasScaler 1080×1920 match 0.5
    ///     HUD           — Joystick, PauseMenu overlay,
    ///                     HudSafeContent (SafeAreaFitter — TopBar time/herd/lives/score/coins/pause
    ///                     + GoalChips), Results overlay
    ///   EventSystem     — EventSystem + InputSystemUIInputModule (required for uGUI input
    ///                     since the project's activeInputHandler is Input-System-only —
    ///                     the legacy StandaloneInputModule would not work)
    ///
    /// Headless entry:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Build.GameSceneBuilder.BuildAll
    /// </summary>
    public static class GameSceneBuilder
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";

        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";
        private const string ArtCatalogPath = "Assets/CapySwarm/Content/Prefabs/ArtCatalog.asset";
        private const string CapySetPath = "Assets/CapySwarm/Content/Art/Characters/Player/Base/CapybaraAnimationSet.asset";
        private const string HedgehogSetPath = "Assets/CapySwarm/Content/Art/Characters/Enemies/Hedgehog/HedgehogAnimationSet.asset";
        private const string EnemyAnimationCatalogPath = "Assets/CapySwarm/Content/Prefabs/Herd/EnemyAnimationCatalog.asset";
        private const string ShadowSpritePath = "Assets/CapySwarm/Content/Art/Arenas/Shared/prop_shadow.png";
        private const string AbilityLineMaterialPath = "Assets/CapySwarm/Content/Art/Materials/AbilityLine.mat";

        // Terresquall Virtual Joystick Pack's vendored visual pair -- replaces the old
        // base.png/knob.png custom art.
        private const string JoystickBaseSpritePath = "Assets/ThirdParty/VirtualJoystick/Skins/Base_Split.png";
        private const string JoystickKnobSpritePath = "Assets/ThirdParty/VirtualJoystick/Skins/ButtonBase_Split.png";

        // Pooled particle prefab authored by DefeatBurstPrefabBuilder.
        private const string DefeatBurstPrefabPath = "Assets/CapySwarm/Content/Prefabs/VFX/DefeatBurst.prefab";

        private const string FoodPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Food.prefab";
        private const string CoinPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Coin.prefab";
        private const string ShieldPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Shield.prefab";
        private const string EnergyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Energy.prefab";

        private const string TmpFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static readonly Color PanelDim = new Color(0f, 0f, 0f, 0.7f);
        private static readonly Color ButtonColor = new Color(1f, 1f, 1f, 0.16f);
        private static readonly Color TextColor = Color.white;

        private readonly struct ResultsTopScoreRowReferences
        {
            public readonly GameObject Root;
            public readonly TextMeshProUGUI PositionText;
            public readonly TextMeshProUGUI ScoreText;
            public readonly TextMeshProUGUI FinishedMarkerText;

            public ResultsTopScoreRowReferences(
                GameObject root,
                TextMeshProUGUI positionText,
                TextMeshProUGUI scoreText,
                TextMeshProUGUI finishedMarkerText)
            {
                Root = root;
                PositionText = positionText;
                ScoreText = scoreText;
                FinishedMarkerText = finishedMarkerText;
            }
        }

        [MenuItem("CapySwarm/Rebuild Game Scene")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Game Scene", "Built Game.unity + Bot.prefab.", "OK");
        }

        public static void BuildAll()
        {
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/Herd");
            EnsureFolder("Assets/CapySwarm/Content/Scenes");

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
            // Species dispatch catalog (Hedgehog + the other 8 enemy species) — HerdView.SetEnemyType
            // swaps hero/follower to the matching set when this is wired; the Bot prefab defaults to
            // the Hedgehog set above ONLY as the pre-SetEnemyType fallback (matches prior behavior for
            // any spawn path that skips SetEnemyType entirely).
            // LoadRequired (not a bare LoadAssetAtPath) like its sibling loads on this same line — a
            // plain LoadAssetAtPath silently returns null if the catalog asset is missing/misnamed,
            // which would (re)build Bot.prefab with a null catalog field and report BUILD SUCCESS:
            // every bot would silently render as Hedgehog again with no error anywhere.
            var enemyAnimationCatalog = LoadRequired<EnemyAnimationCatalog>(EnemyAnimationCatalogPath);

            var root = new GameObject("Bot");
            try
            {
                var view = root.AddComponent<HerdView>();
                ConfigureHerdView(view, isPlayer: false, hedgehogSet, hedgehogSet, shadow, enemyAnimationCatalog);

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
            // NOTE: asset references loaded via AssetDatabase.LoadAssetAtPath BEFORE
            // EditorSceneManager.NewScene(...) go stale — the managed wrapper reports `== null`
            // afterward, even though nothing touches that specific object. Empirically confirmed with
            // a diagnostic Debug.Log (registry was non-null right after LoadRequired, then null
            // immediately after the very next line, NewScene). This is why the original build shipped
            // Pickup/CharacterAnimationSet refs as `{fileID: 0}` silently (nothing asserted their
            // non-nullness) — only `_arenaRegistry` had a `ValidateWiring` check, which is what caught
            // it here. Fix: switch scenes FIRST, and load every persistent asset reference AFTER, as
            // close to its point of use as practical.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- World + herds + pickups ---
            var world = new GameObject("World");

            var playerHerdGo = new GameObject("PlayerHerd");
            playerHerdGo.transform.SetParent(world.transform, false);
            var playerHerd = playerHerdGo.AddComponent<HerdView>();
            var capySet = LoadRequired<CharacterAnimationSet>(CapySetPath);
            var shadow = LoadRequired<Sprite>(ShadowSpritePath);
            // Player HerdView never calls SetEnemyType, so it gets no catalog (null is the correct,
            // intentional value here — see HerdView's _enemyAnimationCatalog tooltip).
            ConfigureHerdView(playerHerd, isPlayer: true, capySet, capySet, shadow, enemyAnimationCatalog: null);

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
            camera.orthographicSize = ResponsiveZoomMath.ReferenceOrthographicSize;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.12f, 0.16f, 1f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            var followCamera = cameraGo.AddComponent<FollowCamera>();
            // NewSceneSetup.EmptyScene omits Unity's default camera+listener, so without this the
            // whole AudioManager pipeline is silent in every build — grep confirmed zero AudioListener
            // anywhere in the project. AudioManager's sources are all spatialBlend=0 (non-positional,
            // DontDestroyOnLoad), so a listener here on the FollowCamera GameObject is correct and its
            // exact position doesn't matter.
            cameraGo.AddComponent<AudioListener>();

            // --- canvas skeleton ---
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

            // --- HUD/joystick/pause/results, EventSystem ---
            var font = LoadRequired<TMP_FontAsset>(TmpFontPath);
            (TouchJoystick joystick, PauseMenu pauseMenu, AbilityChoiceOverlayController abilityOverlay,
                DemoLabPanelController demoLabPanel, InGameOnboardingOverlay onboardingOverlay) =
                BuildHud(hudGo.transform, controller, font);
            BuildEventSystem();

            // WireGameController is called ONCE, LAST, wiring `_arenaRegistry`/`_artCatalog` from FRESH
            // LoadAssetAtPath calls taken right here (see the staleness note above).
            WireGameController(controller, LoadRequired<ArenaRegistry>(RegistryPath),
                LoadRequired<ArtCatalog>(ArtCatalogPath), world.transform,
                playerHerd, botsGo.transform, botPrefab, pickupPool, followCamera, joystick, pauseMenu,
                abilityOverlay, demoLabPanel, onboardingOverlay);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // ==================== HUD / joystick / pause / results ====================

        private static (TouchJoystick joystick, PauseMenu pauseMenu, AbilityChoiceOverlayController abilityOverlay,
            DemoLabPanelController demoLabPanel, InGameOnboardingOverlay onboardingOverlay) BuildHud(
            Transform hudParent, GameController controller, TMP_FontAsset font)
        {
            TouchJoystick joystick = BuildJoystick(hudParent);
            PauseMenu pauseMenu = BuildPauseMenu(hudParent, controller, font);

            // The top HUD (TopBar stats + GoalChips) lives under a full-stretch SafeAreaFitter
            // container so its timer/stats/Pause button stay inside Screen.safeArea on notched or
            // rounded-corner devices instead of being occluded. Created here -- after PauseMenu,
            // before the overlays -- so it takes TopBar's former child slot: above JoystickLayer
            // (index 0) and PauseMenu, below every overlay, so the overlays still draw over it.
            var safeContentGo = new GameObject("HudSafeContent", typeof(RectTransform));
            safeContentGo.transform.SetParent(hudParent, false);
            StretchFull((RectTransform)safeContentGo.transform);
            safeContentGo.AddComponent<SafeAreaFitter>();
            Transform hudSafeContent = safeContentGo.transform;

            BuildTopBar(hudSafeContent, controller, pauseMenu, font);
            BuildGoalChips(hudSafeContent, controller, font);
            BuildResultsOverlay(hudParent, controller, font);
            AbilityChoiceOverlayController abilityOverlay = BuildAbilityChoiceOverlay(hudParent, controller, font);
            DemoLabPanelController demoLabPanel = BuildDemoLabPanel(hudParent, controller, font);
            InGameOnboardingOverlay onboardingOverlay = BuildInGameOnboardingOverlay(hudParent, font);
            return (joystick, pauseMenu, abilityOverlay, demoLabPanel, onboardingOverlay);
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

        /// <summary>Up to 3 compact HUD chips surfacing
        /// <c>GameController.ActiveGoals</c> (Endless-only -- empty in Arcade, so
        /// <see cref="GoalChipsController"/> hides every chip there for free). A separate row below
        /// <see cref="BuildTopBar"/> rather than an addition to it -- title+progress chips are a
        /// different shape than TopBar's compact stat labels, and this way TopBar's own
        /// layout/wiring is untouched. No background of its own: the
        /// row is a bare HorizontalLayoutGroup, so when every chip is inactive (0 active goals) nothing
        /// renders at all rather than leaving an empty translucent strip.</summary>
        private static void BuildGoalChips(Transform hudParent, GameController controller, TMP_FontAsset font)
        {
            var rowGo = new GameObject("GoalChips", typeof(RectTransform));
            rowGo.transform.SetParent(hudParent, false);
            var rowRt = (RectTransform)rowGo.transform;
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, -96f); // sits directly below the 96px-tall TopBar
            rowRt.sizeDelta = new Vector2(0f, 80f); // chip height 64 + 8/8 vertical padding below

            var layout = rowGo.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 8, 8);
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            GoalChipView chip1 = BuildGoalChip(rowRt, "GoalChip1", 220f, 64f, font);
            GoalChipView chip2 = BuildGoalChip(rowRt, "GoalChip2", 220f, 64f, font);
            GoalChipView chip3 = BuildGoalChip(rowRt, "GoalChip3", 220f, 64f, font);

            var controllerGo = new GameObject("GoalChipsController");
            controllerGo.transform.SetParent(hudParent, false);
            var chipsController = controllerGo.AddComponent<GoalChipsController>();

            var so = new SerializedObject(chipsController);
            so.FindProperty("_controller").objectReferenceValue = controller;
            SerializedProperty chips = so.FindProperty("_chips");
            chips.arraySize = 3;
            SetGoalChipElement(chips.GetArrayElementAtIndex(0), chip1);
            SetGoalChipElement(chips.GetArrayElementAtIndex(1), chip2);
            SetGoalChipElement(chips.GetArrayElementAtIndex(2), chip3);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chipsController);
        }

        private static GoalChipView BuildGoalChip(Transform parent, string name, float width, float height, TMP_FontAsset font)
        {
            var rootGo = new GameObject(name, typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.sizeDelta = new Vector2(width, height);

            // Deliberately an Image, never a Selectable -- chips are display-only (class doc on
            // GoalChipsController); the touch-target audit only walks Selectables, so this never needs
            // 44px sizing. GoalChipsController re-tints this every frame (normal/completed/celebrating).
            var background = rootGo.AddComponent<Image>();
            background.color = new Color(0f, 0f, 0f, 0.35f);
            background.raycastTarget = false;

            var label = CreateText(rootRt, "Label", string.Empty, width, height, 18, font, TextAlignmentOptions.Center);
            label.enableWordWrapping = true;
            StretchFull((RectTransform)label.transform);

            rootGo.SetActive(false); // GoalChipsController activates only the slots with a live goal this round.

            return new GoalChipView { Root = rootGo, Label = label, Background = background };
        }

        private static void SetGoalChipElement(SerializedProperty element, GoalChipView chip)
        {
            element.FindPropertyRelative("Root").objectReferenceValue = chip.Root;
            element.FindPropertyRelative("Label").objectReferenceValue = chip.Label;
            element.FindPropertyRelative("Background").objectReferenceValue = chip.Background;
        }

        /// <summary>
        /// Authors the joystick hierarchy: JoystickLayer (TouchJoystick facade) as the FIRST HUD
        /// sibling, so every interactive control raycasts above it, containing a SafeRegion (Fixed
        /// root + Dynamic activation surface, safe-area-fitted) and a full-canvas-stretch
        /// DynamicVisualRoot (Dynamic's art, nudge-offset target). Two <see cref="OnScreenStick"/>
        /// instances -- Fixed: RelativePositionWithStaticOrigin; Dynamic:
        /// ExactPositionWithDynamicOrigin -- both targeting <c>&lt;Gamepad&gt;/leftStick</c>; only the
        /// selected mode's <see cref="JoystickActivationSurface"/> ever accepts a press, so the shared
        /// virtual gamepad control never receives competing writers.
        /// </summary>
        private static TouchJoystick BuildJoystick(Transform hudParent)
        {
            var layerGo = new GameObject("JoystickLayer", typeof(RectTransform));
            layerGo.transform.SetParent(hudParent, false);
            layerGo.transform.SetAsFirstSibling();
            StretchFull((RectTransform)layerGo.transform);

            // --- SafeRegion: safe-viewport-fitted; hosts the Dynamic activation surface + Fixed root ---
            var safeRegionGo = new GameObject("SafeRegion", typeof(RectTransform));
            safeRegionGo.transform.SetParent(layerGo.transform, false);
            var safeRegionRt = (RectTransform)safeRegionGo.transform;
            StretchFull(safeRegionRt);
            safeRegionGo.AddComponent<SafeAreaFitter>();

            // --- DynamicSurface: invisible raycast target spanning the lower third of SafeRegion ---
            var dynamicSurfaceGo = new GameObject("DynamicSurface", typeof(RectTransform));
            dynamicSurfaceGo.transform.SetParent(safeRegionRt, false);
            var dynamicSurfaceRt = (RectTransform)dynamicSurfaceGo.transform;
            dynamicSurfaceRt.anchorMin = new Vector2(0f, 0f);
            dynamicSurfaceRt.anchorMax = new Vector2(1f, JoystickGeometry.DynamicRegionTopFraction);
            dynamicSurfaceRt.offsetMin = Vector2.zero;
            dynamicSurfaceRt.offsetMax = Vector2.zero;
            var dynamicSurfaceImage = dynamicSurfaceGo.AddComponent<Image>();
            dynamicSurfaceImage.color = new Color(0f, 0f, 0f, 0f);
            var dynamicActivationSurface = dynamicSurfaceGo.AddComponent<JoystickActivationSurface>();

            // --- FixedRoot: anchored 50% x, 20% y of SafeRegion (reference 540,384 at zero inset) ---
            var fixedRootGo = new GameObject("FixedRoot", typeof(RectTransform));
            fixedRootGo.transform.SetParent(safeRegionRt, false);
            var fixedRootRt = (RectTransform)fixedRootGo.transform;
            fixedRootRt.anchorMin = fixedRootRt.anchorMax = new Vector2(JoystickGeometry.FixedAnchorX, JoystickGeometry.FixedAnchorY);
            fixedRootRt.pivot = new Vector2(0.5f, 0.5f);
            fixedRootRt.sizeDelta = Vector2.zero;
            fixedRootRt.anchoredPosition = Vector2.zero;
            var fixedCanvasGroup = fixedRootGo.AddComponent<CanvasGroup>();
            fixedCanvasGroup.alpha = 0f; // TouchJoystick.Awake applies the real idle visibility.
            // Mirrors TouchJoystick.ApplyIdleVisibility's runtime-initial state: FixedSurface is a
            // child of this CanvasGroup, so the authored scene must not leave it raycast-active before
            // TouchJoystick.Awake ever runs (e.g. a direct-scene-open dev flow).
            fixedCanvasGroup.blocksRaycasts = false;
            fixedCanvasGroup.interactable = false;

            // 128/64 px vendor base/knob art. Loaded via LoadRequired AFTER the scene switch above
            // (BuildJoystick runs from BuildHud, which BuildScene calls post-NewScene) — see
            // BuildScene's staleness note.
            var fixedBaseRt = CreateJoystickVisual(fixedRootRt, "FixedBase",
                LoadRequired<Sprite>(JoystickBaseSpritePath), JoystickGeometry.BaseDiameterPx);

            var fixedSurfaceGo = new GameObject("FixedSurface", typeof(RectTransform));
            fixedSurfaceGo.transform.SetParent(fixedRootRt, false);
            var fixedSurfaceRt = (RectTransform)fixedSurfaceGo.transform;
            fixedSurfaceRt.anchorMin = fixedSurfaceRt.anchorMax = new Vector2(0.5f, 0.5f);
            fixedSurfaceRt.pivot = new Vector2(0.5f, 0.5f);
            // Matches the base diameter by design: CircularHitFilter inscribes the acquisition circle
            // in this rect, so the Fixed hit area tracks the visible base rather than a separate size.
            fixedSurfaceRt.sizeDelta = new Vector2(JoystickGeometry.BaseDiameterPx, JoystickGeometry.BaseDiameterPx);
            fixedSurfaceRt.anchoredPosition = Vector2.zero;
            var fixedSurfaceImage = fixedSurfaceGo.AddComponent<Image>();
            fixedSurfaceImage.color = new Color(0f, 0f, 0f, 0f);
            fixedSurfaceGo.AddComponent<CircularHitFilter>();
            var fixedActivationSurface = fixedSurfaceGo.AddComponent<JoystickActivationSurface>();

            var fixedStickGo = new GameObject("FixedStick", typeof(RectTransform));
            fixedStickGo.transform.SetParent(fixedRootRt, false);
            var fixedStickRt = (RectTransform)fixedStickGo.transform;
            fixedStickRt.anchorMin = fixedStickRt.anchorMax = new Vector2(0.5f, 0.5f);
            fixedStickRt.pivot = new Vector2(0.5f, 0.5f);
            fixedStickRt.sizeDelta = Vector2.zero;
            fixedStickRt.anchoredPosition = Vector2.zero;
            var fixedStick = fixedStickGo.AddComponent<OnScreenStick>();
            fixedStick.behaviour = OnScreenStick.Behaviour.RelativePositionWithStaticOrigin;
            fixedStick.controlPath = "<Gamepad>/leftStick";
            // TouchJoystick.ApplyModeAndSize overrides this at runtime; authoring the same shared value
            // (not the misleading OnScreenStick class default of 50) keeps the baked scene and the
            // runtime range from diverging, now that both read one owner.
            fixedStick.movementRange = JoystickGeometry.MovementRangePx;
            var fixedKnobRt = CreateJoystickVisual(fixedStickRt, "Knob",
                LoadRequired<Sprite>(JoystickKnobSpritePath), JoystickGeometry.KnobDiameterPx);

            // --- DynamicVisualRoot: full-canvas-stretch, center pivot; nudge offset applied here ---
            var dynamicVisualRootGo = new GameObject("DynamicVisualRoot", typeof(RectTransform));
            dynamicVisualRootGo.transform.SetParent(layerGo.transform, false);
            var dynamicVisualRootRt = (RectTransform)dynamicVisualRootGo.transform;
            StretchFull(dynamicVisualRootRt);
            dynamicVisualRootRt.pivot = new Vector2(0.5f, 0.5f);
            var dynamicCanvasGroup = dynamicVisualRootGo.AddComponent<CanvasGroup>();
            dynamicCanvasGroup.alpha = 0f;
            dynamicCanvasGroup.interactable = false;
            dynamicCanvasGroup.blocksRaycasts = false; // art only -- DynamicSurface (sibling) owns raycasting.

            var dynamicBaseRt = CreateJoystickVisual(dynamicVisualRootRt, "DynamicBase",
                LoadRequired<Sprite>(JoystickBaseSpritePath), JoystickGeometry.BaseDiameterPx);

            var dynamicStickGo = new GameObject("DynamicStick", typeof(RectTransform));
            dynamicStickGo.transform.SetParent(dynamicVisualRootRt, false);
            var dynamicStickRt = (RectTransform)dynamicStickGo.transform;
            dynamicStickRt.anchorMin = dynamicStickRt.anchorMax = new Vector2(0.5f, 0.5f);
            dynamicStickRt.pivot = new Vector2(0.5f, 0.5f);
            dynamicStickRt.sizeDelta = Vector2.zero;
            dynamicStickRt.anchoredPosition = Vector2.zero;
            var dynamicStick = dynamicStickGo.AddComponent<OnScreenStick>();
            dynamicStick.behaviour = OnScreenStick.Behaviour.ExactPositionWithDynamicOrigin;
            dynamicStick.controlPath = "<Gamepad>/leftStick";
            // TouchJoystick.ApplyModeAndSize overrides this at runtime; authoring the same shared value
            // (not the misleading OnScreenStick class default of 50) keeps the baked scene and the
            // runtime range from diverging, now that both read one owner.
            dynamicStick.movementRange = JoystickGeometry.MovementRangePx;
            var dynamicKnobRt = CreateJoystickVisual(dynamicStickRt, "Knob",
                LoadRequired<Sprite>(JoystickKnobSpritePath), JoystickGeometry.KnobDiameterPx);

            // --- Cross-wire the two activation surfaces to their sticks + the facade ---
            var touchJoystick = layerGo.AddComponent<TouchJoystick>();
            WireActivationSurface(fixedActivationSurface, VirtualJoystickMode.Fixed, touchJoystick, fixedStick);
            WireActivationSurface(dynamicActivationSurface, VirtualJoystickMode.Dynamic, touchJoystick, dynamicStick);

            var so = new SerializedObject(touchJoystick);
            so.FindProperty("_safeRegion").objectReferenceValue = safeRegionRt;
            so.FindProperty("_fixedSurface").objectReferenceValue = fixedActivationSurface;
            so.FindProperty("_fixedCanvasGroup").objectReferenceValue = fixedCanvasGroup;
            so.FindProperty("_fixedBase").objectReferenceValue = fixedBaseRt;
            so.FindProperty("_fixedKnob").objectReferenceValue = fixedKnobRt;
            so.FindProperty("_fixedStick").objectReferenceValue = fixedStick;
            so.FindProperty("_dynamicSurface").objectReferenceValue = dynamicActivationSurface;
            so.FindProperty("_dynamicVisualRoot").objectReferenceValue = dynamicVisualRootRt;
            so.FindProperty("_dynamicCanvasGroup").objectReferenceValue = dynamicCanvasGroup;
            so.FindProperty("_dynamicBase").objectReferenceValue = dynamicBaseRt;
            so.FindProperty("_dynamicKnob").objectReferenceValue = dynamicKnobRt;
            so.FindProperty("_dynamicStick").objectReferenceValue = dynamicStick;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(touchJoystick);

            return touchJoystick;
        }

        private static void WireActivationSurface(JoystickActivationSurface surface, VirtualJoystickMode mode,
            TouchJoystick touchJoystick, OnScreenStick stick)
        {
            var so = new SerializedObject(surface);
            so.FindProperty("_mode").enumValueIndex = (int)mode;
            so.FindProperty("_touchJoystick").objectReferenceValue = touchJoystick;
            so.FindProperty("_stick").objectReferenceValue = stick;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(surface);
        }

        private static RectTransform CreateJoystickVisual(Transform parent, string name, Sprite sprite, float size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = Vector2.zero;

            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.color = Color.white;
            image.raycastTarget = false;

            return rt;
        }

        private static PauseMenu BuildPauseMenu(Transform hudParent, GameController controller, TMP_FontAsset font)
        {
            var rootGo = new GameObject("PauseMenu", typeof(RectTransform));
            rootGo.transform.SetParent(hudParent, false);
            StretchFull((RectTransform)rootGo.transform);

            RectTransform panel = CreatePanel(rootGo.transform, "Panel", PanelDim);
            // Bumped from the original 320 (Title+Resume+Quit+Status; already a slightly under-sized
            // fit at 346 needed) to fit the new Settings button — 5 children now need ~432
            // (60+70+70+70+50 content, 4×16 spacing, 24+24 padding); 460 leaves a small buffer.
            RectTransform box = CreateCenteredBox(panel, "Box", 420f, 460f);

            CreateText(box, "Title", "Paused", 360f, 60f, 40, font, TextAlignmentOptions.Center);
            Button resume = CreateButton(box, "ResumeButton", "Resume", 300f, 70f, font);
            Button settings = CreateButton(box, "SettingsButton", "Settings", 300f, 70f, font);
            Button quit = CreateButton(box, "QuitButton", "Quit to Menu", 300f, 70f, font);
            CreateText(box, "QuitStatusText", string.Empty, 360f, 50f, 20, font, TextAlignmentOptions.Center);

            // Loaded here (well after BuildScene's NewScene call above), close to its point of use —
            // see MainMenuSceneBuilder's identical note on this asset load's ordering.
            GameObject settingsModalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                SettingsModalPrefabBuilder.PrefabPath);
            if (settingsModalPrefab == null)
                throw new FileNotFoundException(
                    $"GameSceneBuilder: SettingsModal prefab missing at {SettingsModalPrefabBuilder.PrefabPath} — run SettingsModalPrefabBuilder.BuildAll first.");

            var pauseMenu = rootGo.AddComponent<PauseMenu>();
            var so = new SerializedObject(pauseMenu);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_panelRoot").objectReferenceValue = panel.gameObject;
            so.FindProperty("_resumeButton").objectReferenceValue = resume;
            so.FindProperty("_settingsButton").objectReferenceValue = settings;
            so.FindProperty("_quitButton").objectReferenceValue = quit;
            so.FindProperty("_settingsModalPrefab").objectReferenceValue = settingsModalPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pauseMenu);

            return pauseMenu;
        }

        /// <summary>Authors the complete Results presentation as one safe-area-fitted capped scroll
        /// surface. The inactive full-screen panel remains the visibility boundary wired to
        /// <see cref="ResultsOverlay"/>, while the active Results root can continue listening for the
        /// round-end event without taking EventSystem selection during gameplay.</summary>
        private static void BuildResultsOverlay(Transform hudParent, GameController controller, TMP_FontAsset font)
        {
            ThemePalette palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("GameSceneBuilder: ThemePalette.Load() returned null while building Results.");
            if (font == null || palette.KenneyFuture == null || palette.NunitoBold == null || palette.NunitoRegular == null)
                throw new FileNotFoundException(
                    "GameSceneBuilder: Results requires the scene font plus KenneyFuture, NunitoBold, and NunitoRegular.");

            var rootGo = new GameObject("Results", typeof(RectTransform));
            rootGo.transform.SetParent(hudParent, false);
            StretchFull((RectTransform)rootGo.transform);

            RectTransform panel = CreatePanel(rootGo.transform, "Panel", PanelDim);
            RectTransform safeRegion = BuildResultsSafeRegion(panel);
            GlowPanel resultsCard = BuildResultsCard(safeRegion);
            CappedScrollPanel cappedPanel = resultsCard.gameObject.AddComponent<CappedScrollPanel>();
            RectTransform cardContent = resultsCard.ContentRect;
            ConfigureResultsCardLayout(cardContent);
            (ScrollRect scrollRect, RectTransform resultsContent, LayoutElement viewportLayout) =
                BuildResultsScrollBody(cardContent, palette.MinTouchTargetPx);

            TextMeshProUGUI title = CreateResultsText(
                resultsContent, "Title", "Game Over", 52f, palette.SizeScale.XL,
                palette.KenneyFuture, TextAlignmentOptions.Center);
            title.color = palette.NeonCyan;
            TextMeshProUGUI score = CreateResultsText(
                resultsContent, "ScoreText", "Score: 0", 72f, palette.SizeScale.XXL,
                palette.KenneyFuture, TextAlignmentOptions.Center);
            TextMeshProUGUI badge = CreateResultsText(
                resultsContent, "BadgeCalloutText", string.Empty, 44f, palette.SizeScale.MD,
                palette.NunitoBold, TextAlignmentOptions.Center, wordWrapping: true);

            GlowPanel runStats = BuildResultsSectionCard(resultsContent, "RunStatsCard", 128f);
            TextMeshProUGUI coins = CreateResultsText(
                runStats.ContentRect, "CoinsText", "+0 coins", 44f, palette.SizeScale.LG,
                palette.NunitoBold, TextAlignmentOptions.Center);
            coins.color = palette.CoinGold;
            TextMeshProUGUI maxHerd = CreateResultsText(
                runStats.ContentRect, "MaxHerdText", "Max Herd: 0", 32f, palette.SizeScale.SM,
                palette.NunitoRegular, TextAlignmentOptions.Center);
            TextMeshProUGUI botsDefeated = CreateResultsText(
                runStats.ContentRect, "BotsDefeatedText", "Bots Defeated: 0", 32f,
                palette.SizeScale.SM, palette.NunitoRegular, TextAlignmentOptions.Center);

            GlowPanel rankSlot = BuildResultsSectionCard(resultsContent, "RankSlot", 100f);
            RankBadge rankBadge = BuildResultsRankBadge(
                rankSlot.ContentRect,
                palette.KenneyFuture,
                palette);

            GlowPanel topScores = BuildResultsSectionCard(
                resultsContent,
                "TopScoresCard",
                232f);
            topScores.GetComponent<Image>().raycastTarget = false;
            TextMeshProUGUI topScoresHeading = CreateResultsText(
                topScores.ContentRect,
                "TopScoresHeading",
                "BATTLE TOP SCORES",
                32f,
                palette.SizeScale.SM,
                palette.KenneyFuture,
                TextAlignmentOptions.MidlineLeft);
            topScoresHeading.color = palette.NeonCyan;
            ResultsTopScoreRowReferences[] topScoreRows = BuildResultsTopScoreRows(
                topScores.ContentRect,
                palette);

            GlowPanel progression = BuildResultsSectionCard(resultsContent, "ProgressionCard", 64f);
            TextMeshProUGUI unlocks = CreateResultsText(
                progression.ContentRect, "UnlocksText", string.Empty, 44f,
                palette.SizeScale.SM, palette.NunitoRegular, TextAlignmentOptions.Center,
                wordWrapping: true);

            Transform missionsContainer = BuildResultsLinesSection(
                resultsContent,
                "MissionsSection",
                "MISSIONS",
                "MissionsContainer",
                palette);
            Transform achievementsContainer = BuildResultsLinesSection(
                resultsContent,
                "AchievementsSection",
                "ACHIEVEMENTS",
                "AchievementsContainer",
                palette);
            TextMeshProUGUI nextGoal = CreateResultsText(
                resultsContent, "NextGoalText", string.Empty, 44f, palette.SizeScale.SM,
                palette.NunitoBold, TextAlignmentOptions.Center, wordWrapping: true);
            nextGoal.color = palette.NeonCyan;

            Transform actions = BuildResultsActions(resultsContent);
            Button playAgain = BuildResultsButton(
                actions,
                "PlayAgainButton",
                "PLAY AGAIN",
                StyleFactory.BtnNormal(),
                palette.ButtonFontColor,
                palette,
                ownerStyled: false);
            GlowStyle secondaryRest = StyleFactory.Panel().WithAccent(
                palette.NeonCyan,
                palette.NeonCyanMuted);
            GlowStyle secondaryFocused = secondaryRest.WithAccent(
                palette.NeonCyan,
                palette.NeonCyan);
            Button changeArena = BuildResultsButton(
                actions, "ChangeArenaButton", "CHANGE ARENA", secondaryRest,
                palette.NeonCyan, palette, ownerStyled: true);
            Button home = BuildResultsButton(
                actions, "HomeButton", "HOME", secondaryRest,
                palette.NeonCyan, palette, ownerStyled: true);
            Button shop = BuildResultsButton(
                actions, "ShopButton", "SHOP", secondaryRest,
                palette.NeonCyan, palette, ownerStyled: true);
            CreateResultsText(
                resultsContent, "NavStatusText", string.Empty, 44f, palette.SizeScale.XS,
                palette.NunitoRegular, TextAlignmentOptions.Center);

            var navigationOrder = new Selectable[] { playAgain, changeArena, home, shop };
            WireResultsNavigation(navigationOrder);
            AddResultsFocusTarget(playAgain, cappedPanel, palette, null, null);
            AddResultsFocusTarget(changeArena, cappedPanel, palette, secondaryRest, secondaryFocused);
            AddResultsFocusTarget(home, cappedPanel, palette, secondaryRest, secondaryFocused);
            AddResultsFocusTarget(shop, cappedPanel, palette, secondaryRest, secondaryFocused);
            WireResultsCappedPanel(
                cappedPanel,
                safeRegion,
                resultsCard,
                cardContent,
                scrollRect,
                resultsContent,
                viewportLayout,
                playAgain);

            var results = rootGo.AddComponent<ResultsOverlay>();
            var so = new SerializedObject(results);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_panelRoot").objectReferenceValue = panel.gameObject;
            so.FindProperty("_scoreText").objectReferenceValue = score;
            so.FindProperty("_rankBadge").objectReferenceValue = rankBadge;
            so.FindProperty("_maxHerdText").objectReferenceValue = maxHerd;
            so.FindProperty("_botsDefeatedText").objectReferenceValue = botsDefeated;
            so.FindProperty("_coinsText").objectReferenceValue = coins;
            so.FindProperty("_badgeCalloutText").objectReferenceValue = badge;
            so.FindProperty("_topScoresRoot").objectReferenceValue = topScores.gameObject;
            so.FindProperty("_topScoresHeading").objectReferenceValue = topScoresHeading;
            SerializedProperty topScoreRowsProperty = so.FindProperty("_topScoreRows");
            topScoreRowsProperty.arraySize = topScoreRows.Length;
            for (int index = 0; index < topScoreRows.Length; index++)
            {
                SetResultsTopScoreRowElement(
                    topScoreRowsProperty.GetArrayElementAtIndex(index),
                    topScoreRows[index]);
            }
            so.FindProperty("_unlocksRoot").objectReferenceValue = progression.gameObject;
            so.FindProperty("_unlocksText").objectReferenceValue = unlocks;
            so.FindProperty("_nextGoalText").objectReferenceValue = nextGoal;
            so.FindProperty("_missionsContainer").objectReferenceValue = missionsContainer;
            so.FindProperty("_achievementsContainer").objectReferenceValue = achievementsContainer;
            so.FindProperty("_playAgainButton").objectReferenceValue = playAgain;
            so.FindProperty("_changeArenaButton").objectReferenceValue = changeArena;
            so.FindProperty("_homeButton").objectReferenceValue = home;
            so.FindProperty("_shopButton").objectReferenceValue = shop;
            so.FindProperty("_dynamicLabelFont").objectReferenceValue = palette.NunitoRegular;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(results);

            panel.gameObject.SetActive(false);
        }

        private static RectTransform BuildResultsSafeRegion(Transform parent)
        {
            var gameObject = new GameObject(
                "SafeRegion",
                typeof(RectTransform),
                typeof(SafeAreaFitter));
            gameObject.transform.SetParent(parent, false);
            RectTransform rectTransform = (RectTransform)gameObject.transform;
            StretchFull(rectTransform);
            return rectTransform;
        }

        private static GlowPanel BuildResultsCard(Transform parent)
        {
            var gameObject = new GameObject(
                "ResultsCard",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel));
            gameObject.transform.SetParent(parent, false);
            RectTransform rectTransform = (RectTransform)gameObject.transform;
            rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.sizeDelta = new Vector2(MenuSurfaceLayout.ResultsMaxWidth, 0f);
            rectTransform.anchoredPosition = Vector2.zero;

            GlowPanel panel = gameObject.GetComponent<GlowPanel>();
            panel.ApplyStyle(StyleFactory.Modal());
            return panel;
        }

        private static void ConfigureResultsCardLayout(RectTransform content)
        {
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(28, 28, 28, 28);
            layout.spacing = 0f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        private static (ScrollRect scrollRect, RectTransform scrollContent, LayoutElement viewportLayout)
            BuildResultsScrollBody(Transform parent, float minimumViewportHeight)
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
            viewportLayout.preferredHeight = minimumViewportHeight;
            viewportLayout.flexibleHeight = 0f;

            var contentObject = new GameObject(
                "ResultsContent",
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

        private static TextMeshProUGUI CreateResultsText(
            Transform parent,
            string name,
            string text,
            float height,
            float fontSize,
            TMP_FontAsset font,
            TextAlignmentOptions alignment,
            bool wordWrapping = false)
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
            label.color = TextColor;
            label.enableWordWrapping = wordWrapping;
            label.raycastTarget = false;
            return label;
        }

        private static RankBadge BuildResultsRankBadge(
            Transform parent,
            TMP_FontAsset font,
            ThemePalette palette)
        {
            VerticalLayoutGroup slotLayout = parent.GetComponent<VerticalLayoutGroup>();
            slotLayout.childControlWidth = false;
            slotLayout.childControlHeight = false;
            slotLayout.childForceExpandWidth = false;
            slotLayout.childForceExpandHeight = false;

            Sprite solidSprite = LoadResultsRankBadgeSprite(
                RankBadgeSpriteGenerator.SolidSpriteName);
            Sprite glowSprite = LoadResultsRankBadgeSprite(
                RankBadgeSpriteGenerator.GlowSpriteName);
            Sprite progressSprite =
                AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (progressSprite == null)
            {
                throw new FileNotFoundException(
                    "GameSceneBuilder: builtin UI sprite missing for the Results rank progress bar.");
            }

            var badgeObject = new GameObject(
                "RankBadge",
                typeof(RectTransform),
                typeof(RankBadge));
            badgeObject.transform.SetParent(parent, false);
            RectTransform badge = (RectTransform)badgeObject.transform;
            badge.sizeDelta = new Vector2(448f, 80f);

            Image glow = CreateResultsImage(badge, "Glow", glowSprite);
            SetResultsFixedRect(
                glow.rectTransform,
                new Vector2(40f, 0f),
                new Vector2(80f, 80f));

            Image outerHex = CreateResultsImage(badge, "OuterHex", solidSprite);
            SetResultsFixedRect(
                outerHex.rectTransform,
                new Vector2(40f, 0f),
                new Vector2(64f, 64f));

            Image innerFace = CreateResultsImage(badge, "InnerFace", solidSprite);
            SetResultsFixedRect(
                innerFace.rectTransform,
                new Vector2(40f, 0f),
                new Vector2(50f, 50f));
            innerFace.color = palette.DarkSurface;

            TextMeshProUGUI tierNumeral = CreateResultsText(
                badge,
                "TierNumeral",
                string.Empty,
                40f,
                24f,
                font,
                TextAlignmentOptions.Center);
            SetResultsFixedRect(
                tierNumeral.rectTransform,
                new Vector2(40f, 0f),
                new Vector2(64f, 40f));
            tierNumeral.textWrappingMode = TextWrappingModes.NoWrap;

            TextMeshProUGUI rankName = CreateResultsText(
                badge,
                "RankName",
                string.Empty,
                34f,
                30f,
                font,
                TextAlignmentOptions.MidlineLeft);
            SetResultsLeftFixedRect(
                rankName.rectTransform,
                new Vector2(88f, 13f),
                new Vector2(360f, 34f));
            rankName.textWrappingMode = TextWrappingModes.NoWrap;

            Image progressTrack = CreateResultsImage(
                badge,
                "ProgressTrack",
                progressSprite);
            SetResultsLeftFixedRect(
                progressTrack.rectTransform,
                new Vector2(88f, -17f),
                new Vector2(210f, 3f));
            progressTrack.type = Image.Type.Simple;
            progressTrack.preserveAspect = false;

            Image progressFill = CreateResultsImage(
                progressTrack.transform,
                "ProgressFill",
                progressSprite);
            StretchFull(progressFill.rectTransform);
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressFill.preserveAspect = false;

            RankBadge rankBadge = badgeObject.GetComponent<RankBadge>();
            var badgeObjectProperties = new SerializedObject(rankBadge);
            badgeObjectProperties.FindProperty("_glow").objectReferenceValue = glow;
            badgeObjectProperties.FindProperty("_outerHex").objectReferenceValue = outerHex;
            badgeObjectProperties.FindProperty("_innerFace").objectReferenceValue = innerFace;
            badgeObjectProperties.FindProperty("_tierNumeral").objectReferenceValue = tierNumeral;
            badgeObjectProperties.FindProperty("_rankName").objectReferenceValue = rankName;
            badgeObjectProperties.FindProperty("_progressTrack").objectReferenceValue = progressTrack;
            badgeObjectProperties.FindProperty("_progressFill").objectReferenceValue = progressFill;
            badgeObjectProperties.ApplyModifiedPropertiesWithoutUndo();
            rankBadge.SetRank(RankHelper.GetProgress(0));
            EditorUtility.SetDirty(rankBadge);
            return rankBadge;
        }

        private static Sprite LoadResultsRankBadgeSprite(string spriteName)
        {
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(RankBadgeSpriteGenerator.AtlasPath)
                .OfType<Sprite>()
                .FirstOrDefault(candidate => candidate.name == spriteName);
            if (sprite == null)
            {
                throw new FileNotFoundException(
                    $"GameSceneBuilder: sprite '{spriteName}' missing from " +
                    $"'{RankBadgeSpriteGenerator.AtlasPath}'. Run RankBadgeSpriteGenerator first.");
            }

            return sprite;
        }

        private static Image CreateResultsImage(
            Transform parent,
            string name,
            Sprite sprite)
        {
            var gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            gameObject.transform.SetParent(parent, false);
            Image image = gameObject.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static void SetResultsFixedRect(
            RectTransform rectTransform,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            rectTransform.anchorMin = new Vector2(0f, 0.5f);
            rectTransform.anchorMax = new Vector2(0f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.anchoredPosition = anchoredPosition;
            rectTransform.sizeDelta = size;
        }

        private static void SetResultsLeftFixedRect(
            RectTransform rectTransform,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            rectTransform.anchorMin = new Vector2(0f, 0.5f);
            rectTransform.anchorMax = new Vector2(0f, 0.5f);
            rectTransform.pivot = new Vector2(0f, 0.5f);
            rectTransform.anchoredPosition = anchoredPosition;
            rectTransform.sizeDelta = size;
        }

        private static ResultsTopScoreRowReferences[] BuildResultsTopScoreRows(
            Transform parent,
            ThemePalette palette)
        {
            var rowsObject = new GameObject(
                "TopScoresRows",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup));
            rowsObject.transform.SetParent(parent, false);
            VerticalLayoutGroup rowsLayout = rowsObject.GetComponent<VerticalLayoutGroup>();
            rowsLayout.spacing = MenuSurfaceLayout.SmallGap;
            rowsLayout.childAlignment = TextAnchor.UpperCenter;
            rowsLayout.childControlWidth = true;
            rowsLayout.childControlHeight = true;
            rowsLayout.childForceExpandWidth = true;
            rowsLayout.childForceExpandHeight = false;

            var rows = new ResultsTopScoreRowReferences[3];
            for (int index = 0; index < rows.Length; index++)
            {
                rows[index] = BuildResultsTopScoreRow(
                    rowsObject.transform,
                    index + 1,
                    palette);
            }

            return rows;
        }

        private static ResultsTopScoreRowReferences BuildResultsTopScoreRow(
            Transform parent,
            int position,
            ThemePalette palette)
        {
            var rowObject = new GameObject(
                $"Row{position}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(LayoutElement),
                typeof(HorizontalLayoutGroup));
            rowObject.transform.SetParent(parent, false);

            LayoutElement rowLayoutElement = rowObject.GetComponent<LayoutElement>();
            rowLayoutElement.minHeight = 48f;
            rowLayoutElement.preferredHeight = 48f;

            Image background = rowObject.GetComponent<Image>();
            background.color = StyleFactory.Panel().Fill;
            background.raycastTarget = false;

            HorizontalLayoutGroup rowLayout = rowObject.GetComponent<HorizontalLayoutGroup>();
            rowLayout.padding = new RectOffset(12, 12, 0, 0);
            rowLayout.spacing = MenuSurfaceLayout.SmallGap;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = true;

            TextMeshProUGUI positionText = CreateResultsText(
                rowObject.transform,
                "PositionText",
                $"#{position}",
                48f,
                palette.SizeScale.MD,
                palette.NunitoBold,
                TextAlignmentOptions.MidlineLeft);
            positionText.fontStyle = FontStyles.Bold;
            positionText.textWrappingMode = TextWrappingModes.NoWrap;
            ConfigureResultsScoreColumn(positionText, 64f, 64f, 0f);

            TextMeshProUGUI scoreText = CreateResultsText(
                rowObject.transform,
                "ScoreText",
                "0",
                48f,
                palette.SizeScale.MD,
                palette.NunitoRegular,
                TextAlignmentOptions.MidlineLeft);
            scoreText.textWrappingMode = TextWrappingModes.NoWrap;
            ConfigureResultsScoreColumn(scoreText, 0f, 0f, 1f);

            TextMeshProUGUI finishedMarkerText = CreateResultsText(
                rowObject.transform,
                "FinishedMarkerText",
                "THIS RUN",
                48f,
                palette.SizeScale.SM,
                palette.NunitoBold,
                TextAlignmentOptions.MidlineRight);
            finishedMarkerText.color = palette.NeonCyan;
            finishedMarkerText.fontStyle = FontStyles.Bold;
            finishedMarkerText.textWrappingMode = TextWrappingModes.NoWrap;
            ConfigureResultsScoreColumn(finishedMarkerText, 120f, 120f, 0f);
            finishedMarkerText.gameObject.SetActive(false);

            rowObject.SetActive(false);
            return new ResultsTopScoreRowReferences(
                rowObject,
                positionText,
                scoreText,
                finishedMarkerText);
        }

        private static void ConfigureResultsScoreColumn(
            TextMeshProUGUI label,
            float minimumWidth,
            float preferredWidth,
            float flexibleWidth)
        {
            LayoutElement layoutElement = label.GetComponent<LayoutElement>();
            layoutElement.minWidth = minimumWidth;
            layoutElement.preferredWidth = preferredWidth;
            layoutElement.flexibleWidth = flexibleWidth;
        }

        private static void SetResultsTopScoreRowElement(
            SerializedProperty element,
            ResultsTopScoreRowReferences row)
        {
            element.FindPropertyRelative("Root").objectReferenceValue = row.Root;
            element.FindPropertyRelative("PositionText").objectReferenceValue = row.PositionText;
            element.FindPropertyRelative("ScoreText").objectReferenceValue = row.ScoreText;
            element.FindPropertyRelative("FinishedMarkerText").objectReferenceValue =
                row.FinishedMarkerText;
        }

        private static GlowPanel BuildResultsSectionCard(
            Transform parent,
            string name,
            float contentHeight)
        {
            var gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel),
                typeof(LayoutElement));
            gameObject.transform.SetParent(parent, false);
            GlowStyle style = StyleFactory.Panel();
            Vector2 bleed = GlowPanel.ComputeBleedPadding(style);
            float outerHeight = contentHeight + bleed.y * 2f;
            LayoutElement layoutElement = gameObject.GetComponent<LayoutElement>();
            layoutElement.minHeight = outerHeight;
            layoutElement.preferredHeight = outerHeight;
            GlowPanel panel = gameObject.GetComponent<GlowPanel>();
            panel.ApplyStyle(style);
            VerticalLayoutGroup layout = panel.ContentRect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 10, 10);
            layout.spacing = 4f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return panel;
        }

        private static Transform BuildResultsLinesSection(
            Transform parent,
            string sectionName,
            string title,
            string containerName,
            ThemePalette palette)
        {
            var sectionObject = new GameObject(sectionName, typeof(RectTransform));
            sectionObject.transform.SetParent(parent, false);
            VerticalLayoutGroup sectionLayout = sectionObject.AddComponent<VerticalLayoutGroup>();
            sectionLayout.spacing = MenuSurfaceLayout.SmallGap;
            sectionLayout.childAlignment = TextAnchor.UpperCenter;
            sectionLayout.childControlWidth = true;
            sectionLayout.childControlHeight = true;
            sectionLayout.childForceExpandWidth = true;
            sectionLayout.childForceExpandHeight = false;

            TextMeshProUGUI header = CreateResultsText(
                sectionObject.transform,
                "Header",
                title,
                32f,
                palette.SizeScale.SM,
                palette.KenneyFuture,
                TextAlignmentOptions.MidlineLeft);
            header.color = palette.NeonCyan;

            var containerObject = new GameObject(containerName, typeof(RectTransform));
            containerObject.transform.SetParent(sectionObject.transform, false);
            VerticalLayoutGroup containerLayout = containerObject.AddComponent<VerticalLayoutGroup>();
            containerLayout.spacing = MenuSurfaceLayout.SmallGap;
            containerLayout.childAlignment = TextAnchor.UpperCenter;
            containerLayout.childControlWidth = true;
            containerLayout.childControlHeight = true;
            containerLayout.childForceExpandWidth = true;
            containerLayout.childForceExpandHeight = false;
            return containerObject.transform;
        }

        private static Transform BuildResultsActions(Transform parent)
        {
            var gameObject = new GameObject("Actions", typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            VerticalLayoutGroup layout = gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = MenuSurfaceLayout.SmallGap;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return gameObject.transform;
        }

        private static Button BuildResultsButton(
            Transform parent,
            string name,
            string label,
            GlowStyle style,
            Color textColor,
            ThemePalette palette,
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
            GlowPanel panel = gameObject.GetComponent<GlowPanel>();
            panel.ApplyStyle(style);
            Vector2 bleed = GlowPanel.ComputeBleedPadding(style);
            float outerHeight = MenuSurfaceLayout.ControlHeight + bleed.y * 2f;
            LayoutElement layoutElement = gameObject.GetComponent<LayoutElement>();
            layoutElement.minHeight = outerHeight;
            layoutElement.preferredHeight = outerHeight;
            Button button = gameObject.GetComponent<Button>();
            button.targetGraphic = gameObject.GetComponent<Image>();
            button.transition = Selectable.Transition.None;

            AnimatedButton animatedButton = gameObject.GetComponent<AnimatedButton>();
            var animatedObject = new SerializedObject(animatedButton);
            animatedObject.FindProperty("_glowPanel").objectReferenceValue = panel;
            animatedObject.FindProperty("_ownerStyled").boolValue = ownerStyled;
            animatedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animatedButton);

            TextMeshProUGUI text = CreateResultsText(
                panel.ContentRect,
                "Label",
                label,
                MenuSurfaceLayout.ControlHeight,
                palette.SizeScale.MD,
                palette.KenneyFuture,
                TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);
            text.color = textColor;
            return button;
        }

        private static void WireResultsNavigation(IReadOnlyList<Selectable> order)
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

        private static void AddResultsFocusTarget(
            Selectable selectable,
            CappedScrollPanel owner,
            ThemePalette palette,
            GlowStyle? restStyle,
            GlowStyle? focusedStyle)
        {
            GameObject indicator = BuildResultsFocusIndicator(selectable.transform, palette.NeonCyan);
            ScrollFocusTarget focusTarget = selectable.gameObject.AddComponent<ScrollFocusTarget>();
            var focusObject = new SerializedObject(focusTarget);
            focusObject.FindProperty("_owner").objectReferenceValue = owner;
            focusObject.FindProperty("_focusIndicator").objectReferenceValue = indicator;
            if (restStyle.HasValue && focusedStyle.HasValue)
            {
                focusObject.FindProperty("_glowPanel").objectReferenceValue =
                    selectable.GetComponent<GlowPanel>();
                focusObject.FindProperty("_applyGlowStyles").boolValue = true;
                SetResultsGlowStyle(focusObject.FindProperty("_restStyle"), restStyle.Value);
                SetResultsGlowStyle(focusObject.FindProperty("_focusedStyle"), focusedStyle.Value);
            }
            focusObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(focusTarget);
        }

        private static void SetResultsGlowStyle(SerializedProperty property, GlowStyle style)
        {
            property.FindPropertyRelative("Fill").colorValue = style.Fill;
            property.FindPropertyRelative("BorderColor").colorValue = style.BorderColor;
            property.FindPropertyRelative("BorderWidth").floatValue = style.BorderWidth;
            property.FindPropertyRelative("CornerRadius").floatValue = style.CornerRadius;
            property.FindPropertyRelative("GlowColor").colorValue = style.GlowColor;
            property.FindPropertyRelative("GlowSize").floatValue = style.GlowSize;
            property.FindPropertyRelative("GlowOffset").vector2Value = style.GlowOffset;
        }

        private static GameObject BuildResultsFocusIndicator(Transform parent, Color color)
        {
            var indicator = new GameObject("FocusIndicator", typeof(RectTransform));
            indicator.transform.SetParent(parent, false);
            StretchFull((RectTransform)indicator.transform);
            BuildResultsFocusEdge(indicator.transform, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-2f, 2f), new Vector2(2f, 5f), color);
            BuildResultsFocusEdge(indicator.transform, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-2f, -5f), new Vector2(2f, -2f), color);
            BuildResultsFocusEdge(indicator.transform, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-5f, -2f), new Vector2(-2f, 2f), color);
            BuildResultsFocusEdge(indicator.transform, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(2f, -2f), new Vector2(5f, 2f), color);
            indicator.SetActive(false);
            return indicator;
        }

        private static void BuildResultsFocusEdge(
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

        private static void WireResultsCappedPanel(
            CappedScrollPanel cappedPanel,
            RectTransform safeRegion,
            GlowPanel panel,
            RectTransform panelContent,
            ScrollRect scrollRect,
            RectTransform scrollContent,
            LayoutElement viewportLayout,
            Selectable initialSelection)
        {
            var cappedObject = new SerializedObject(cappedPanel);
            cappedObject.FindProperty("_safeRegion").objectReferenceValue = safeRegion;
            cappedObject.FindProperty("_panel").objectReferenceValue = panel;
            cappedObject.FindProperty("_panelContent").objectReferenceValue = panelContent;
            cappedObject.FindProperty("_scrollRect").objectReferenceValue = scrollRect;
            cappedObject.FindProperty("_scrollContent").objectReferenceValue = scrollContent;
            cappedObject.FindProperty("_viewportLayout").objectReferenceValue = viewportLayout;
            cappedObject.FindProperty("_initialSelection").objectReferenceValue = initialSelection;
            cappedObject.FindProperty("_surfaceMaxWidth").floatValue = MenuSurfaceLayout.ResultsMaxWidth;
            cappedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cappedPanel);
        }

        /// <summary>In-game onboarding tips shown on the first eligible unseen round.</summary>
        private static InGameOnboardingOverlay BuildInGameOnboardingOverlay(Transform hudParent, TMP_FontAsset font)
        {
            var rootGo = new GameObject("InGameOnboarding", typeof(RectTransform));
            rootGo.transform.SetParent(hudParent, false);
            StretchFull((RectTransform)rootGo.transform);

            RectTransform panel = CreatePanel(rootGo.transform, "Panel", PanelDim);

            // Automatic presentation disables gameplay input, while presentation-only callers may
            // show it over a live round. Keep the decoration non-interactive in both cases; the Got
            // It button remains the only raycast target. Awake also enforces this runtime invariant.
            var panelImage = panel.GetComponent<Image>();
            if (panelImage != null) panelImage.raycastTarget = false;

            RectTransform box = CreateCenteredBox(panel, "Box", 420f, 380f);

            CreateText(box, "Title", "Tips", 360f, 50f, 32, font, TextAlignmentOptions.Center);
            var tip1 = CreateText(box, "Tip1Label", string.Empty, 360f, 40f, 20, font, TextAlignmentOptions.Center);
            var tip2 = CreateText(box, "Tip2Label", string.Empty, 360f, 40f, 20, font, TextAlignmentOptions.Center);
            var tip3 = CreateText(box, "Tip3Label", string.Empty, 360f, 40f, 20, font, TextAlignmentOptions.Center);
            Button gotIt = CreateButton(box, "GotItButton", "Got It", 260f, 64f, font);

            var overlayGo = new GameObject("InGameOnboardingOverlay");
            overlayGo.transform.SetParent(hudParent, false);
            var overlay = overlayGo.AddComponent<InGameOnboardingOverlay>();

            var so = new SerializedObject(overlay);
            so.FindProperty("_panelRoot").objectReferenceValue = panel.gameObject;
            so.FindProperty("_tip1Label").objectReferenceValue = tip1;
            so.FindProperty("_tip2Label").objectReferenceValue = tip2;
            so.FindProperty("_tip3Label").objectReferenceValue = tip3;
            so.FindProperty("_gotItButton").objectReferenceValue = gotIt;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(overlay);

            return overlay;
        }

        private static AbilityChoiceOverlayController BuildAbilityChoiceOverlay(Transform hudParent, GameController controller, TMP_FontAsset font)
        {
            var rootGo = new GameObject("AbilityChoiceOverlay", typeof(RectTransform));
            rootGo.transform.SetParent(hudParent, false);
            StretchFull((RectTransform)rootGo.transform);

            RectTransform panel = CreatePanel(rootGo.transform, "Panel", PanelDim);
            RectTransform box = CreateCenteredBox(panel, "Box", 620f, 620f);

            CreateText(box, "Title", "Choose an Ability", 560f, 60f, 36, font, TextAlignmentOptions.Center);

            AbilityCardView card1 = BuildAbilityCard(box, "Option1Button", 560f, 130f, font);
            AbilityCardView card2 = BuildAbilityCard(box, "Option2Button", 560f, 130f, font);
            AbilityCardView card3 = BuildAbilityCard(box, "Option3Button", 560f, 130f, font);
            Button reroll = CreateButton(box, "RerollButton", "Reroll Choices", 300f, 60f, font);
            var rerollStatus = CreateText(box, "RerollStatusText", string.Empty, 560f, 40f, 18, font, TextAlignmentOptions.Center);

            var overlayGo = new GameObject("AbilityChoiceOverlayController");
            overlayGo.transform.SetParent(hudParent, false);
            var overlay = overlayGo.AddComponent<AbilityChoiceOverlayController>();

            var so = new SerializedObject(overlay);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_panelRoot").objectReferenceValue = panel.gameObject;
            SerializedProperty cards = so.FindProperty("_cards");
            cards.arraySize = 3;
            SetCardElement(cards.GetArrayElementAtIndex(0), card1);
            SetCardElement(cards.GetArrayElementAtIndex(1), card2);
            SetCardElement(cards.GetArrayElementAtIndex(2), card3);
            so.FindProperty("_rerollButton").objectReferenceValue = reroll;
            so.FindProperty("_rerollStatusText").objectReferenceValue = rerollStatus;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(overlay);

            return overlay;
        }

        private static AbilityCardView BuildAbilityCard(Transform parent, string name, float width, float height, TMP_FontAsset font)
        {
            Button button = CreateButton(parent, name, string.Empty, width, height, font);
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
            {
                label.fontSize = 20;
                label.enableWordWrapping = true;
                label.alignment = TextAlignmentOptions.Center;
            }

            // Evolution-card treatment -- a tint-able background frame (sibling index 0, so it
            // draws BEHIND the label) and a small "EVOLUTION" header (drawn on top, pinned to the top
            // edge). Both start hidden; AbilityChoiceOverlayController.ApplyCardContent activates them
            // only for a tier-3/tier-5 stage-crossing card. Colors/tints are the runtime controller's
            // own data (Evolution1FrameTint/Evolution2FrameTint) -- this Editor-only builder just
            // constructs the swappable surface.
            var frameGo = new GameObject("Frame", typeof(RectTransform));
            frameGo.transform.SetParent(button.transform, false);
            StretchFull((RectTransform)frameGo.transform);
            var frame = frameGo.AddComponent<Image>();
            frame.raycastTarget = false;
            frameGo.transform.SetSiblingIndex(0);
            frameGo.SetActive(false);

            var header = CreateText(button.transform, "Header", "EVOLUTION", width, 24f, 16, font, TextAlignmentOptions.Top);
            var headerRt = (RectTransform)header.transform;
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = new Vector2(0f, -2f);
            headerRt.sizeDelta = new Vector2(0f, 24f);
            header.fontStyle = FontStyles.Bold;
            header.gameObject.SetActive(false);

            // The Unity-only entrance stagger (AbilityChoiceFlow.IsCardRevealed) fades this in per
            // card; start at full alpha so a scene opened directly in the Editor (no ShowChoices call
            // yet) never shows an invisible card.
            var group = button.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f;

            return new AbilityCardView { Button = button, Label = label, Group = group, Frame = frame, Header = header };
        }

        private static void SetCardElement(SerializedProperty element, AbilityCardView card)
        {
            element.FindPropertyRelative("Button").objectReferenceValue = card.Button;
            element.FindPropertyRelative("Label").objectReferenceValue = card.Label;
            element.FindPropertyRelative("Group").objectReferenceValue = card.Group;
            element.FindPropertyRelative("Frame").objectReferenceValue = card.Frame;
            element.FindPropertyRelative("Header").objectReferenceValue = card.Header;
        }

        private static DemoLabPanelController BuildDemoLabPanel(Transform hudParent, GameController controller, TMP_FontAsset font)
        {
            const float rowWidth = 320f;
            const float buttonHeight = 44f;

            var rootGo = new GameObject("DemoLabPanel", typeof(RectTransform));
            rootGo.transform.SetParent(hudParent, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = new Vector2(1f, 0f);
            rootRt.anchorMax = new Vector2(1f, 1f);
            rootRt.pivot = new Vector2(1f, 0.5f);
            rootRt.sizeDelta = new Vector2(360f, 0f);
            rootRt.anchoredPosition = Vector2.zero;

            var panelImage = rootGo.AddComponent<Image>();
            panelImage.color = new Color(0f, 0f, 0f, 0.55f);

            var layout = rootGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 16, 16);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            CreateText(rootRt, "Title", "Demo Lab", rowWidth, 32f, 24, font, TextAlignmentOptions.Center);

            (TextMeshProUGUI abilityLabel, Button abilityPrev, Button abilityNext) = BuildCycleRow(rootRt, "AbilityRow", rowWidth, font);
            (TextMeshProUGUI tierLabel, Button tierMinus, Button tierPlus) = BuildCycleRow(rootRt, "TierRow", rowWidth, font);
            Button offer = CreateButton(rootRt, "OfferButton", "Offer Ability", rowWidth, buttonHeight, font);
            Button reroll = CreateButton(rootRt, "RerollButton", "Reroll", rowWidth, buttonHeight, font);
            Button grant = CreateButton(rootRt, "GrantButton", "Grant", rowWidth, buttonHeight, font);
            Button upgrade = CreateButton(rootRt, "UpgradeButton", "Upgrade", rowWidth, buttonHeight, font);
            Button maxTier = CreateButton(rootRt, "MaxTierButton", "Max Tier", rowWidth, buttonHeight, font);
            Button resetCooldowns = CreateButton(rootRt, "ResetCooldownsButton", "Reset Cooldowns", rowWidth, buttonHeight, font);

            (TextMeshProUGUI enemyLabel, Button enemyPrev, Button enemyNext) = BuildCycleRow(rootRt, "EnemyRow", rowWidth, font);
            (TextMeshProUGUI countLabel, Button countMinus, Button countPlus) = BuildCycleRow(rootRt, "CountRow", rowWidth, font);
            Button spawnSelected = CreateButton(rootRt, "SpawnSelectedEnemyButton", "Spawn Selected", rowWidth, buttonHeight, font);
            Button spawnAll = CreateButton(rootRt, "SpawnAllEnemiesButton", "Spawn All", rowWidth, buttonHeight, font);
            Button clearEnemies = CreateButton(rootRt, "ClearEnemiesButton", "Clear Enemies", rowWidth, buttonHeight, font);
            Button spawnCombatTargets = CreateButton(rootRt, "SpawnCombatTargetsButton", "Spawn Combat Targets", rowWidth, buttonHeight, font);

            TextMeshProUGUI status = CreateText(rootRt, "StatusText", string.Empty, rowWidth, 220f, 16, font, TextAlignmentOptions.TopLeft);
            status.enableWordWrapping = true;

            var panelGo = new GameObject("DemoLabPanelController");
            panelGo.transform.SetParent(hudParent, false);
            var panel = panelGo.AddComponent<DemoLabPanelController>();

            var so = new SerializedObject(panel);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_panelRoot").objectReferenceValue = rootGo;
            so.FindProperty("_abilityLabel").objectReferenceValue = abilityLabel;
            so.FindProperty("_tierLabel").objectReferenceValue = tierLabel;
            so.FindProperty("_enemyLabel").objectReferenceValue = enemyLabel;
            so.FindProperty("_countLabel").objectReferenceValue = countLabel;
            so.FindProperty("_statusLabel").objectReferenceValue = status;
            so.FindProperty("_abilityPrevButton").objectReferenceValue = abilityPrev;
            so.FindProperty("_abilityNextButton").objectReferenceValue = abilityNext;
            so.FindProperty("_tierMinusButton").objectReferenceValue = tierMinus;
            so.FindProperty("_tierPlusButton").objectReferenceValue = tierPlus;
            so.FindProperty("_enemyPrevButton").objectReferenceValue = enemyPrev;
            so.FindProperty("_enemyNextButton").objectReferenceValue = enemyNext;
            so.FindProperty("_countMinusButton").objectReferenceValue = countMinus;
            so.FindProperty("_countPlusButton").objectReferenceValue = countPlus;
            so.FindProperty("_offerButton").objectReferenceValue = offer;
            so.FindProperty("_rerollButton").objectReferenceValue = reroll;
            so.FindProperty("_grantButton").objectReferenceValue = grant;
            so.FindProperty("_upgradeButton").objectReferenceValue = upgrade;
            so.FindProperty("_maxTierButton").objectReferenceValue = maxTier;
            so.FindProperty("_resetCooldownsButton").objectReferenceValue = resetCooldowns;
            so.FindProperty("_spawnSelectedEnemyButton").objectReferenceValue = spawnSelected;
            so.FindProperty("_spawnAllEnemiesButton").objectReferenceValue = spawnAll;
            so.FindProperty("_clearEnemiesButton").objectReferenceValue = clearEnemies;
            so.FindProperty("_spawnCombatTargetsButton").objectReferenceValue = spawnCombatTargets;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(panel);

            return panel;
        }

        private static (TextMeshProUGUI label, Button prev, Button next) BuildCycleRow(Transform parent, string name, float width, TMP_FontAsset font)
        {
            var rowGo = new GameObject(name, typeof(RectTransform));
            rowGo.transform.SetParent(parent, false);
            var rowRt = (RectTransform)rowGo.transform;
            rowRt.sizeDelta = new Vector2(width, 44f);

            var rowLayout = rowGo.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 4f;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.childControlWidth = false;
            rowLayout.childControlHeight = false;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            // 44x44, not 40x40 (touch-target audit finding, 2026-07-10): the label width below was
            // already computed as `width - 96` = width - 2*44 - spacing(8), i.e. it always assumed a
            // 44px button — these two were the one place in this row actually hardcoded to 40.
            Button prev = CreateButton(rowRt, "PrevButton", "<", 44f, 44f, font);
            TextMeshProUGUI label = CreateText(rowRt, "Label", string.Empty, width - 96f, 40f, 18, font, TextAlignmentOptions.Center);
            Button next = CreateButton(rowRt, "NextButton", ">", 44f, 44f, font);

            return (label, prev, next);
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
            go.AddComponent<AnimatedButton>(); // plain Image/Button, no GlowPanel — _glowPanel stays null, scale + haptics only.

            var text = CreateText(go.transform, "Label", label, width, height, 24, font, TextAlignmentOptions.Center);
            StretchFull((RectTransform)text.transform);

            return button;
        }

        // ==================== serialized-field wiring ====================

        private static void ConfigureHerdView(HerdView view, bool isPlayer,
            CharacterAnimationSet heroSet, CharacterAnimationSet followerSet, Sprite shadow,
            EnemyAnimationCatalog enemyAnimationCatalog)
        {
            var so = new SerializedObject(view);
            so.FindProperty("_isPlayer").boolValue = isPlayer;
            so.FindProperty("_heroAnimationSet").objectReferenceValue = heroSet;
            so.FindProperty("_followerAnimationSet").objectReferenceValue = followerSet;
            so.FindProperty("_segmentShadowSprite").objectReferenceValue = shadow;
            so.FindProperty("_enemyAnimationCatalog").objectReferenceValue = enemyAnimationCatalog;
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
            ArtCatalog artCatalog, Transform worldMount, HerdView playerHerd, Transform botsContainer,
            GameObject botPrefab, PickupPool pickups, FollowCamera camera, TouchJoystick joystick,
            PauseMenu pauseMenu, AbilityChoiceOverlayController abilityOverlay,
            DemoLabPanelController demoLabPanel, InGameOnboardingOverlay onboardingOverlay)
        {
            var so = new SerializedObject(controller);
            so.FindProperty("_arenaRegistry").objectReferenceValue = registry;
            so.FindProperty("_artCatalog").objectReferenceValue = artCatalog;
            so.FindProperty("_worldMount").objectReferenceValue = worldMount;
            so.FindProperty("_startArena").enumValueIndex = (int)ArenaId.Mall;
            so.FindProperty("_startMode").enumValueIndex = (int)GameMode.Endless;
            so.FindProperty("_playerHerd").objectReferenceValue = playerHerd;
            so.FindProperty("_botsContainer").objectReferenceValue = botsContainer;
            so.FindProperty("_botPrefab").objectReferenceValue = botPrefab;
            so.FindProperty("_pickups").objectReferenceValue = pickups;
            so.FindProperty("_camera").objectReferenceValue = camera;
            so.FindProperty("_joystick").objectReferenceValue = joystick;
            // GameController needs its own PauseMenu reference to hide it when the ability overlay
            // opens over it (see GameController.OpenAbilityOverlay / PauseMenu.HideForOverlay).
            so.FindProperty("_pauseMenu").objectReferenceValue = pauseMenu;
            so.FindProperty("_abilityOverlay").objectReferenceValue = abilityOverlay;
            so.FindProperty("_abilityLineMaterial").objectReferenceValue =
                LoadRequired<Material>(AbilityLineMaterialPath);
            so.FindProperty("_demoLabPanel").objectReferenceValue = demoLabPanel;
            so.FindProperty("_onboardingOverlay").objectReferenceValue = onboardingOverlay;
            // ArenaFillBackground asset refs, loaded fresh here (same staleness-avoidance rule as
            // _arenaRegistry/_artCatalog above). mallFloorTile/backroomsCarpet are OPTIONAL --
            // EnsureArenaFillBackground falls back to a flat Configure(ownColor) if either is missing,
            // so a null LoadAssetAtPath here is a degraded-but-safe result, not a build failure.
            so.FindProperty("_solidWhiteSprite").objectReferenceValue =
                LoadRequired<Sprite>(ArenaSharedAssets.SolidWhitePath);
            so.FindProperty("_mallFloorTileSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/Arenas/Mall/Textures/mall_floor_tile.png");
            so.FindProperty("_backroomsCarpetSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/Arenas/Backrooms/Textures/backrooms_carpet.png");
            // Optional (SpawnDefeatBurst no-ops if unwired, same degrade-not-fail convention as
            // _solidWhiteSprite above) -- loaded fresh here regardless, same staleness-avoidance rule
            // as every other asset ref in this method.
            so.FindProperty("_defeatBurstPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>(DefeatBurstPrefabPath);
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
