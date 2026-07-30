namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.Types;
    using CapySwarm.UI;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using SetUp = NUnit.Framework.SetUpAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    /// <summary>
    /// <see cref="SkinsShopController"/>: card generation off the real
    /// <see cref="GlobalState"/> skin roster (equipped/owned/purchasable/locked all represented,
    /// StyleFactory.GetSkinVisualState wired correctly), the coins label, the Equip-direct and
    /// Buy-via-ConfirmModal purchase flows, and Settings-tab/Skins-tab bottom-nav handling. Mirrors
    /// <see cref="SettingsModalTests"/>'s SetUp/TearDown convention (real GlobalState singleton +
    /// redirected SavePathProvider) since card affordability reads live GlobalState.State.
    ///
    /// Stand-in prefab templates (<see cref="BuildSkinCardTemplate"/>/<see cref="BuildConfirmModalTemplate"/>/
    /// <see cref="BuildSettingsModalTemplate"/>) mirror <see cref="MainMenuControllerTests"/>'s own
    /// "loose GameObject wired via SerializedObject, not the real saved prefab asset" convention —
    /// EXCEPT the SkinCard/ConfirmModal templates wire real Button/TMP children (not bare components)
    /// so <c>SkinsShopController.Instantiate(...)</c>'s clones come out with WORKING onClick/Awake
    /// wiring (Unity clones a template's serialized fields before ever invoking the clone's own
    /// Awake, so this needs no manual reflection-based Awake call the way hand-built/late-wired test
    /// objects do — see class docs on that distinction across this codebase).
    ///
    /// NOTE (same EditMode/PlayMode trap MainMenuControllerTests/ArenaSelectControllerTests document):
    /// the Home tab and the Back button both reach
    /// <c>SceneTransition.EnsureInstance().TransitionTo(...)</c> -&gt; <c>SceneManager.LoadScene</c>,
    /// which throws outside real Play Mode. See <see cref="SkinsShopPlayModeTests"/> for the real,
    /// unambiguous proof of both.
    /// </summary>
    [TestSuite]
    public class SkinsShopControllerTests
    {
        private const string ArtCatalogPath = "Assets/CapySwarm/Content/Prefabs/ArtCatalog.asset";

        private string _tempDir;
        private GameObject _globalStateGo;
        private GameObject _controllerGo;
        private GameObject _skinCardTemplateGo;
        private GameObject _confirmModalTemplateGo;
        private GameObject _settingsModalTemplateGo;
        private GameObject _navGo;
        private GameObject _eventSystemGo;
        private ArtCatalog _testArtCatalog;
        private CharacterAnimationSet _testAnimationSet;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_skinsshop_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);

            _globalStateGo = new GameObject("GlobalStateHost");
            var globalState = _globalStateGo.AddComponent<GlobalState>();
            _ = globalState.State; // force EnsureInitialized (EditMode Awake ordering — see GlobalState's own doc).
        }

        [TearDown]
        public void TearDown()
        {
            if (_controllerGo != null) UnityEngine.Object.DestroyImmediate(_controllerGo);
            if (_skinCardTemplateGo != null) UnityEngine.Object.DestroyImmediate(_skinCardTemplateGo);
            if (_confirmModalTemplateGo != null) UnityEngine.Object.DestroyImmediate(_confirmModalTemplateGo);
            if (_settingsModalTemplateGo != null) UnityEngine.Object.DestroyImmediate(_settingsModalTemplateGo);
            if (_navGo != null) UnityEngine.Object.DestroyImmediate(_navGo);
            if (_eventSystemGo != null)
            {
                EventSystem eventSystem = _eventSystemGo.GetComponent<EventSystem>();
                if (eventSystem != null)
                    InvokePrivate(eventSystem, "OnDisable");
                UnityEngine.Object.DestroyImmediate(_eventSystemGo);
            }
            if (_testArtCatalog != null) UnityEngine.Object.DestroyImmediate(_testArtCatalog);
            if (_testAnimationSet != null) UnityEngine.Object.DestroyImmediate(_testAnimationSet);
            if (_globalStateGo != null) UnityEngine.Object.DestroyImmediate(_globalStateGo);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private (SkinsShopController controller, TextMeshProUGUI coinsLabel, RectTransform skinsGrid,
            Button backButton, BottomNavBar navBar, Button skinsButton, Button settingsButton, RectTransform modalRoot) Build(
                bool wireArtCatalog = true,
                ArtCatalog artCatalogOverride = null)
        {
            var modalRootGo = new GameObject("ModalRoot", typeof(RectTransform));
            var modalRoot = (RectTransform)modalRootGo.transform;

            _navGo = new GameObject("BottomNavBar");
            var (homeButton, homePanel, homeLabel) = CreateTab(_navGo.transform, "HomeTab");
            var (skinsButton, skinsPanel, skinsLabel) = CreateTab(_navGo.transform, "SkinsTab");
            var (settingsButton, settingsPanel, settingsLabel) = CreateTab(_navGo.transform, "SettingsTab");
            var navBar = _navGo.AddComponent<BottomNavBar>();
            var navSo = new SerializedObject(navBar);
            navSo.FindProperty("_homeButton").objectReferenceValue = homeButton;
            navSo.FindProperty("_skinsButton").objectReferenceValue = skinsButton;
            navSo.FindProperty("_settingsButton").objectReferenceValue = settingsButton;
            navSo.FindProperty("_homePanel").objectReferenceValue = homePanel;
            navSo.FindProperty("_skinsPanel").objectReferenceValue = skinsPanel;
            navSo.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;
            navSo.FindProperty("_homeLabel").objectReferenceValue = homeLabel;
            navSo.FindProperty("_skinsLabel").objectReferenceValue = skinsLabel;
            navSo.FindProperty("_settingsLabel").objectReferenceValue = settingsLabel;
            navSo.ApplyModifiedPropertiesWithoutUndo();
            InvokePrivate(navBar, "Awake");

            _controllerGo = new GameObject("SkinsShopController");

            var coinsLabelGo = new GameObject("CoinsLabel", typeof(RectTransform));
            coinsLabelGo.transform.SetParent(_controllerGo.transform, false);
            var coinsLabel = coinsLabelGo.AddComponent<TextMeshProUGUI>();

            var skinsGridGo = new GameObject("SkinsGrid", typeof(RectTransform));
            skinsGridGo.transform.SetParent(_controllerGo.transform, false);
            var skinsGrid = (RectTransform)skinsGridGo.transform;

            var backButtonGo = new GameObject("BackButton", typeof(RectTransform), typeof(Image), typeof(Button));
            backButtonGo.transform.SetParent(_controllerGo.transform, false);
            var backButton = backButtonGo.GetComponent<Button>();
            backButton.targetGraphic = backButtonGo.GetComponent<Image>();

            _skinCardTemplateGo = BuildSkinCardTemplate();
            _confirmModalTemplateGo = BuildConfirmModalTemplate();
            _settingsModalTemplateGo = BuildSettingsModalTemplate();

            var controller = _controllerGo.AddComponent<SkinsShopController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_coinsLabel").objectReferenceValue = coinsLabel;
            so.FindProperty("_skinsGrid").objectReferenceValue = skinsGrid;
            so.FindProperty("_skinCardPrefab").objectReferenceValue = _skinCardTemplateGo;
            so.FindProperty("_artCatalog").objectReferenceValue = wireArtCatalog
                ? artCatalogOverride ?? AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath)
                : null;
            so.FindProperty("_backButton").objectReferenceValue = backButton;
            so.FindProperty("_bottomNav").objectReferenceValue = navBar;
            so.FindProperty("_homeTabButton").objectReferenceValue = homeButton;
            so.FindProperty("_skinsTabButton").objectReferenceValue = skinsButton;
            so.FindProperty("_settingsTabButton").objectReferenceValue = settingsButton;
            so.FindProperty("_settingsModalPrefab").objectReferenceValue = _settingsModalTemplateGo;
            so.FindProperty("_modalRoot").objectReferenceValue = modalRoot;
            so.FindProperty("_confirmModalPrefab").objectReferenceValue = _confirmModalTemplateGo;
            so.ApplyModifiedPropertiesWithoutUndo();

            InvokePrivate(controller, "Awake");
            InvokePrivate(controller, "OnEnable");

            return (controller, coinsLabel, skinsGrid, backButton, navBar, skinsButton, settingsButton, modalRoot);
        }

        // ==================== stand-in "prefab" templates ====================

        /// <summary>Wires real Button/TMP children (not a bare component) so a clone's own Awake
        /// wires working onClick/state — see class doc.</summary>
        private static GameObject BuildSkinCardTemplate()
        {
            var template = new GameObject("SkinCardTemplate", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel));
            var framePanel = template.GetComponent<GlowPanel>();
            framePanel.ApplyStyle(GlowStyle.None);

            var previewBackingGo = new GameObject("PreviewBacking", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            previewBackingGo.transform.SetParent(template.transform, false);
            var previewBacking = previewBackingGo.GetComponent<Image>();

            var previewImageGo = new GameObject("PreviewImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            previewImageGo.transform.SetParent(previewBackingGo.transform, false);
            var previewImage = previewImageGo.GetComponent<Image>();

            var fallbackGo = new GameObject("PreviewFallbackText", typeof(RectTransform));
            fallbackGo.transform.SetParent(previewBackingGo.transform, false);
            var previewFallbackText = fallbackGo.AddComponent<TextMeshProUGUI>();
            previewFallbackText.text = "?";

            var nameGo = new GameObject("NameText", typeof(RectTransform));
            nameGo.transform.SetParent(template.transform, false);
            var nameText = nameGo.AddComponent<TextMeshProUGUI>();

            var buttonGo = new GameObject("ActionButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button));
            buttonGo.transform.SetParent(template.transform, false);
            var actionButtonPanel = buttonGo.GetComponent<GlowPanel>();
            actionButtonPanel.ApplyStyle(GlowStyle.None);
            var actionButton = buttonGo.GetComponent<Button>();
            actionButton.targetGraphic = buttonGo.GetComponent<Image>();

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(buttonGo.transform, false);
            var actionButtonText = labelGo.AddComponent<TextMeshProUGUI>();

            var card = template.AddComponent<SkinCard>();
            var so = new SerializedObject(card);
            so.FindProperty("_framePanel").objectReferenceValue = framePanel;
            so.FindProperty("_previewBacking").objectReferenceValue = previewBacking;
            so.FindProperty("_previewImage").objectReferenceValue = previewImage;
            so.FindProperty("_previewFallbackText").objectReferenceValue = previewFallbackText;
            so.FindProperty("_nameText").objectReferenceValue = nameText;
            so.FindProperty("_actionButtonPanel").objectReferenceValue = actionButtonPanel;
            so.FindProperty("_actionButton").objectReferenceValue = actionButton;
            so.FindProperty("_actionButtonText").objectReferenceValue = actionButtonText;
            so.ApplyModifiedPropertiesWithoutUndo();

            return template;
        }

        private static GameObject BuildConfirmModalTemplate()
        {
            var template = new GameObject("ConfirmModalTemplate");
            var titleGo = new GameObject("TitleLabel", typeof(RectTransform));
            titleGo.transform.SetParent(template.transform, false);
            var title = titleGo.AddComponent<TextMeshProUGUI>();

            var bodyGo = new GameObject("BodyLabel", typeof(RectTransform));
            bodyGo.transform.SetParent(template.transform, false);
            var body = bodyGo.AddComponent<TextMeshProUGUI>();

            var confirmButtonGo = new GameObject("ConfirmButton", typeof(RectTransform), typeof(Image), typeof(Button));
            confirmButtonGo.transform.SetParent(template.transform, false);
            var confirmButton = confirmButtonGo.GetComponent<Button>();
            confirmButton.targetGraphic = confirmButtonGo.GetComponent<Image>();

            var cancelButtonGo = new GameObject("CancelButton", typeof(RectTransform), typeof(Image), typeof(Button));
            cancelButtonGo.transform.SetParent(template.transform, false);
            var cancelButton = cancelButtonGo.GetComponent<Button>();
            cancelButton.targetGraphic = cancelButtonGo.GetComponent<Image>();

            var modal = template.AddComponent<ConfirmModal>();
            var so = new SerializedObject(modal);
            so.FindProperty("_titleLabel").objectReferenceValue = title;
            so.FindProperty("_bodyLabel").objectReferenceValue = body;
            so.FindProperty("_confirmButton").objectReferenceValue = confirmButton;
            so.FindProperty("_cancelButton").objectReferenceValue = cancelButton;
            so.ApplyModifiedPropertiesWithoutUndo();

            return template;
        }

        /// <summary>Bare component, no wiring — SkinsShopController only needs to prove a
        /// <see cref="SettingsModal"/> got instantiated under <c>_modalRoot</c>; SettingsModal's own
        /// internal behavior is fully covered by <c>SettingsModalTests</c>.</summary>
        private static GameObject BuildSettingsModalTemplate()
        {
            var template = new GameObject("SettingsModalTemplate");
            template.AddComponent<SettingsModal>();
            return template;
        }

        private static (Button, GlowPanel, TextMeshProUGUI) CreateTab(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button));
            go.transform.SetParent(parent, false);
            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var label = labelGo.AddComponent<TextMeshProUGUI>();

            return (button, panel, label);
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            var method = target.GetType().GetMethod(methodName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            AssertThat(method).IsNotNull();
            method.Invoke(target, args);
        }

        private static SkinCard FindCard(RectTransform grid, string skinId) =>
            grid.GetComponentsInChildren<SkinCard>(true).FirstOrDefault(c => c.CurrentSkinId == skinId);

        private static TextMeshProUGUI ActionText(SkinCard card) => card.GetComponentInChildren<Button>(true).GetComponentInChildren<TextMeshProUGUI>(true);
        private static Button ActionButton(SkinCard card) => card.GetComponentInChildren<Button>(true);
        private static Image PreviewBacking(SkinCard card) => card.transform.Find("PreviewBacking").GetComponent<Image>();
        private static Image PreviewImage(SkinCard card) => card.transform.Find("PreviewBacking/PreviewImage").GetComponent<Image>();
        private static TextMeshProUGUI PreviewFallback(SkinCard card) =>
            card.transform.Find("PreviewBacking/PreviewFallbackText").GetComponent<TextMeshProUGUI>();

        private static Sprite ExpectedPreview(string skinId)
        {
            CapySkin skin = GlobalState.Instance.State.Skins.First(candidate => candidate.Id == skinId);
            ArtCatalog catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath);
            return catalog.GetCharacterAnimationSet(skin.SpriteFramesPath)
                .GetWalkFrames(AnimDirection.Right)[0];
        }

        /// <summary>Invokes <see cref="SkinCard"/>'s private click handler directly rather than
        /// <c>Button.onClick.Invoke()</c> — a cloned card's <c>Awake</c> (where
        /// <c>_actionButton.onClick.AddListener</c> happens) is not reliably re-run by
        /// <c>Instantiate()</c> inside this headless EditMode test runner (proven by an earlier failed
        /// run of this exact suite: onClick had zero listeners on the clone), the same class of
        /// EditMode-only unreliability this codebase already documents for other lifecycle callbacks
        /// (see GlobalState's Awake doc). ArenaCardTests/SkinCardTests already reach the analogous
        /// handler via reflection for this exact reason.</summary>
        private static void ClickAction(SkinCard card) => InvokePrivate(card, "OnActionClicked");

        private EventSystem CreateEventSystem()
        {
            _eventSystemGo = new GameObject("EventSystem");
            _eventSystemGo.SetActive(false);
            EventSystem eventSystem = _eventSystemGo.AddComponent<EventSystem>();
            InvokePrivate(eventSystem, "OnEnable");
            EventSystem.current = eventSystem;
            return eventSystem;
        }

        // ==================== card generation ====================

        [TestCase]
        public void OnEnable_GeneratesOneCardPerSkin_WithMatchingIds()
        {
            var (_, _, skinsGrid, _, _, _, _, _) = Build();

            var cards = skinsGrid.GetComponentsInChildren<SkinCard>(true);
            var expectedIds = GlobalState.Instance.State.Skins.Select(s => s.Id).ToArray();

            AssertInt(expectedIds.Length).IsEqual(10);
            AssertInt(cards.Length).IsEqual(expectedIds.Length);
            NUnit.Framework.CollectionAssert.AreEquivalent(expectedIds, cards.Select(c => c.CurrentSkinId).ToArray());
        }

        [TestCase]
        public void OnEnable_EveryCardUsesTheFirstRightFacingSpriteForItsOwnCatalogKey()
        {
            var (_, _, skinsGrid, _, _, _, _, _) = Build();

            foreach (SkinCard card in skinsGrid.GetComponentsInChildren<SkinCard>(true))
            {
                NUnit.Framework.Assert.AreSame(
                    ExpectedPreview(card.CurrentSkinId),
                    PreviewImage(card).sprite,
                    $"Skin '{card.CurrentSkinId}' borrowed or omitted its first right-facing frame.");
                NUnit.Framework.Assert.IsTrue(PreviewImage(card).enabled, card.CurrentSkinId);
                NUnit.Framework.Assert.IsFalse(PreviewFallback(card).enabled, card.CurrentSkinId);
            }
        }

        [TestCase]
        public void OnEnable_DefaultSkin_IsEquipped_ButtonDisabled_TextEquipped()
        {
            var (_, _, skinsGrid, _, _, _, _, _) = Build();

            var card = FindCard(skinsGrid, "default");
            AssertBool(card != null).IsTrue();
            AssertString(ActionText(card).text).IsEqual("EQUIPPED");
            AssertBool(ActionButton(card).interactable).IsFalse();
            NUnit.Framework.Assert.AreSame(ExpectedPreview("default"), PreviewImage(card).sprite);
            NUnit.Framework.Assert.AreEqual(Color.white, PreviewImage(card).color);
            NUnit.Framework.Assert.AreEqual(Color.clear, PreviewBacking(card).color);
            NUnit.Framework.Assert.IsFalse(PreviewFallback(card).enabled);
        }

        [TestCase]
        public void OnEnable_LockedUnaffordableSkin_ButtonDisabled_TextShowsBuyPrice()
        {
            var (_, _, skinsGrid, _, _, _, _, _) = Build();

            var card = FindCard(skinsGrid, "crown"); // price 800, fresh save has 0 coins.
            AssertBool(card != null).IsTrue();
            AssertString(ActionText(card).text).Contains("BUY 800");
            AssertBool(ActionButton(card).interactable).IsFalse();
            NUnit.Framework.Assert.AreSame(ExpectedPreview("crown"), PreviewImage(card).sprite);
            NUnit.Framework.Assert.AreEqual(Color.black, PreviewImage(card).color);
            NUnit.Framework.Assert.AreEqual(ThemePalette.Load().NeonCyanMuted, PreviewBacking(card).color);
            NUnit.Framework.Assert.IsFalse(PreviewFallback(card).enabled);
        }

        [TestCase]
        public void OnEnable_LockedAffordableSkin_ButtonEnabled_TextShowsBuyPrice()
        {
            GlobalState.Instance.AddCoins(1000);
            var (_, _, skinsGrid, _, _, _, _, _) = Build();

            var card = FindCard(skinsGrid, "banana"); // price 200.
            AssertBool(card != null).IsTrue();
            AssertString(ActionText(card).text).Contains("BUY 200");
            AssertBool(ActionButton(card).interactable).IsTrue();
        }

        [TestCase]
        public void Navigation_DownFallsAcrossColumnsWhenSameColumnCellsAreDisabled()
        {
            GlobalState.Instance.AddCoins(1200);
            var (controller, _, skinsGrid, _, _, _, _, _) = Build();
            SkinCard crown = FindCard(skinsGrid, "crown");
            SkinCard frogSuit = FindCard(skinsGrid, "frog_suit");
            SkinCard astronaut = FindCard(skinsGrid, "astronaut");
            ActionButton(astronaut).interactable = false;
            InvokePrivate(controller, "WireExplicitNavigation");

            NUnit.Framework.Assert.IsTrue(ActionButton(crown).interactable);
            NUnit.Framework.Assert.IsTrue(ActionButton(frogSuit).interactable);
            NUnit.Framework.Assert.AreSame(
                ActionButton(frogSuit),
                ActionButton(crown).navigation.selectOnDown,
                "Down from the right column must fall back to the available control in the next row.");
        }

        [TestCase]
        public void Navigation_FinalRowConnectsToBackAndBackReturnsToLastAvailableCard()
        {
            GlobalState.Instance.AddCoins(1200);
            var (_, _, skinsGrid, backButton, _, _, _, _) = Build();
            Button astronautAction = ActionButton(FindCard(skinsGrid, "astronaut"));

            NUnit.Framework.Assert.IsTrue(astronautAction.interactable);
            NUnit.Framework.Assert.AreSame(
                backButton,
                astronautAction.navigation.selectOnDown,
                "Down from the final card must move to Back.");
            NUnit.Framework.Assert.AreSame(
                astronautAction,
                backButton.navigation.selectOnUp,
                "Up from Back must return to the last available card.");
        }

        [TestCase]
        public void OnEnable_WhenAllCardActionsAreUnavailable_SelectsBack()
        {
            EventSystem eventSystem = CreateEventSystem();
            var (_, _, _, backButton, _, _, _, _) = Build();

            NUnit.Framework.Assert.AreSame(backButton.gameObject, eventSystem.currentSelectedGameObject);
        }

        [TestCase]
        public void OnEnable_OwnedNotEquippedSkin_ButtonEnabled_TextEquip()
        {
            GlobalState.Instance.AddCoins(1000);
            GlobalState.Instance.PurchaseSkin("banana"); // owned, but "default" stays SelectedSkinId.
            var (_, _, skinsGrid, _, _, _, _, _) = Build();

            var card = FindCard(skinsGrid, "banana");
            AssertBool(card != null).IsTrue();
            AssertString(ActionText(card).text).IsEqual("EQUIP");
            AssertBool(ActionButton(card).interactable).IsTrue();
            NUnit.Framework.Assert.AreSame(ExpectedPreview("banana"), PreviewImage(card).sprite);
            NUnit.Framework.Assert.AreEqual(Color.white, PreviewImage(card).color);
            NUnit.Framework.Assert.AreEqual(Color.clear, PreviewBacking(card).color);
        }

        [TestCase]
        public void OnEnable_WithoutArtCatalog_ShowsFallbackForEveryCard()
        {
            var (_, _, skinsGrid, _, _, _, _, _) = Build(wireArtCatalog: false);

            foreach (SkinCard card in skinsGrid.GetComponentsInChildren<SkinCard>(true))
            {
                NUnit.Framework.Assert.IsNull(PreviewImage(card).sprite, card.CurrentSkinId);
                NUnit.Framework.Assert.IsFalse(PreviewImage(card).enabled, card.CurrentSkinId);
                NUnit.Framework.Assert.IsTrue(PreviewFallback(card).enabled, card.CurrentSkinId);
                NUnit.Framework.Assert.AreEqual("?", PreviewFallback(card).text, card.CurrentSkinId);
                NUnit.Framework.Assert.AreEqual(ThemePalette.Load().NeonCyanMuted, PreviewBacking(card).color, card.CurrentSkinId);
            }
        }

        [TestCase]
        public void OnEnable_WithoutRightOrIdleFrame_ShowsFallbackWithoutThrowing()
        {
            _testAnimationSet = ScriptableObject.CreateInstance<CharacterAnimationSet>();
            _testArtCatalog = ScriptableObject.CreateInstance<ArtCatalog>();
            CapySkin defaultSkin = GlobalState.Instance.State.Skins.First(candidate => candidate.Id == "default");
            var serializedCatalog = new SerializedObject(_testArtCatalog);
            SerializedProperty entries = serializedCatalog.FindProperty("_characterAnimationSets");
            entries.arraySize = 1;
            entries.GetArrayElementAtIndex(0).FindPropertyRelative("Key").stringValue = defaultSkin.SpriteFramesPath;
            entries.GetArrayElementAtIndex(0).FindPropertyRelative("AnimationSet").objectReferenceValue = _testAnimationSet;
            serializedCatalog.ApplyModifiedPropertiesWithoutUndo();

            var (_, _, skinsGrid, _, _, _, _, _) = Build(artCatalogOverride: _testArtCatalog);
            SkinCard card = FindCard(skinsGrid, "default");

            NUnit.Framework.Assert.IsNull(PreviewImage(card).sprite);
            NUnit.Framework.Assert.IsFalse(PreviewImage(card).enabled);
            NUnit.Framework.Assert.IsTrue(PreviewFallback(card).enabled);
            NUnit.Framework.Assert.AreEqual(ThemePalette.Load().NeonCyanMuted, PreviewBacking(card).color);
        }

        [TestCase]
        public void OnEnable_WithoutRightFrame_UsesIdleFrameFallback()
        {
            ArtCatalog productionCatalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath);
            CapySkin defaultSkin = GlobalState.Instance.State.Skins.First(candidate => candidate.Id == "default");
            Sprite idleFrame = productionCatalog
                .GetCharacterAnimationSet(defaultSkin.SpriteFramesPath)
                .IdleFrame;

            _testAnimationSet = ScriptableObject.CreateInstance<CharacterAnimationSet>();
            _testAnimationSet.IdleFrame = idleFrame;
            _testArtCatalog = ScriptableObject.CreateInstance<ArtCatalog>();
            var serializedCatalog = new SerializedObject(_testArtCatalog);
            SerializedProperty entries = serializedCatalog.FindProperty("_characterAnimationSets");
            entries.arraySize = 1;
            entries.GetArrayElementAtIndex(0).FindPropertyRelative("Key").stringValue = defaultSkin.SpriteFramesPath;
            entries.GetArrayElementAtIndex(0).FindPropertyRelative("AnimationSet").objectReferenceValue = _testAnimationSet;
            serializedCatalog.ApplyModifiedPropertiesWithoutUndo();

            var (_, _, skinsGrid, _, _, _, _, _) = Build(artCatalogOverride: _testArtCatalog);
            SkinCard card = FindCard(skinsGrid, "default");

            NUnit.Framework.Assert.AreSame(idleFrame, PreviewImage(card).sprite);
            NUnit.Framework.Assert.IsTrue(PreviewImage(card).enabled);
            NUnit.Framework.Assert.IsFalse(PreviewFallback(card).enabled);
        }

        [TestCase]
        public void OnEnable_WithNullFirstRightFrame_UsesIdleFrameFallback()
        {
            ArtCatalog productionCatalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath);
            CapySkin defaultSkin = GlobalState.Instance.State.Skins.First(candidate => candidate.Id == "default");
            Sprite idleFrame = productionCatalog
                .GetCharacterAnimationSet(defaultSkin.SpriteFramesPath)
                .IdleFrame;

            _testAnimationSet = ScriptableObject.CreateInstance<CharacterAnimationSet>();
            _testAnimationSet.IdleFrame = idleFrame;
            _testAnimationSet.WalkAnimations = new[]
            {
                new DirectionalWalk
                {
                    Direction = AnimDirection.Right,
                    Frames = new Sprite[] { null },
                },
            };
            _testArtCatalog = ScriptableObject.CreateInstance<ArtCatalog>();
            var serializedCatalog = new SerializedObject(_testArtCatalog);
            SerializedProperty entries = serializedCatalog.FindProperty("_characterAnimationSets");
            entries.arraySize = 1;
            entries.GetArrayElementAtIndex(0).FindPropertyRelative("Key").stringValue = defaultSkin.SpriteFramesPath;
            entries.GetArrayElementAtIndex(0).FindPropertyRelative("AnimationSet").objectReferenceValue = _testAnimationSet;
            serializedCatalog.ApplyModifiedPropertiesWithoutUndo();

            var (_, _, skinsGrid, _, _, _, _, _) = Build(artCatalogOverride: _testArtCatalog);
            SkinCard card = FindCard(skinsGrid, "default");

            NUnit.Framework.Assert.AreSame(idleFrame, PreviewImage(card).sprite);
            NUnit.Framework.Assert.IsTrue(PreviewImage(card).enabled);
            NUnit.Framework.Assert.IsFalse(PreviewFallback(card).enabled);
        }

        // ==================== coins display ====================

        [TestCase]
        public void OnEnable_CoinsLabel_ShowsCurrentBalance()
        {
            GlobalState.Instance.AddCoins(150);
            var (_, coinsLabel, _, _, _, _, _, _) = Build();

            AssertString(coinsLabel.text).Contains("150");
        }

        [TestCase]
        public void CoinsChanged_UpdatesLabel_AndRefreshesCardAffordability()
        {
            var (_, coinsLabel, skinsGrid, _, _, _, _, _) = Build();
            var lockedCardBefore = FindCard(skinsGrid, "banana");
            AssertBool(ActionButton(lockedCardBefore).interactable).IsFalse();

            GlobalState.Instance.AddCoins(500);

            AssertString(coinsLabel.text).Contains("500");
            var refreshedCard = FindCard(skinsGrid, "banana");
            AssertBool(ActionButton(refreshedCard).interactable).IsTrue();
            NUnit.Framework.Assert.AreEqual(Color.black, PreviewImage(refreshedCard).color);
            NUnit.Framework.Assert.AreEqual(ThemePalette.Load().NeonCyanMuted, PreviewBacking(refreshedCard).color);
        }

        // ==================== equip flow ====================

        [TestCase]
        public void ClickingEquip_OnOwnedNotEquippedCard_SelectsSkin_AndRefreshesCards()
        {
            GlobalState.Instance.AddCoins(1000);
            GlobalState.Instance.PurchaseSkin("banana");
            var (_, _, skinsGrid, _, _, _, _, _) = Build();

            var bananaCard = FindCard(skinsGrid, "banana");
            ClickAction(bananaCard);

            AssertString(GlobalState.Instance.State.SelectedSkinId).IsEqual("banana");
            var refreshedBanana = FindCard(skinsGrid, "banana");
            AssertString(ActionText(refreshedBanana).text).IsEqual("EQUIPPED");
            NUnit.Framework.Assert.AreSame(ExpectedPreview("banana"), PreviewImage(refreshedBanana).sprite);
            NUnit.Framework.Assert.AreEqual(Color.white, PreviewImage(refreshedBanana).color);
            NUnit.Framework.Assert.AreEqual(Color.clear, PreviewBacking(refreshedBanana).color);
            var refreshedDefault = FindCard(skinsGrid, "default");
            AssertString(ActionText(refreshedDefault).text).IsEqual("EQUIP"); // no longer equipped.
        }

        // ==================== purchase flow (confirm modal) ====================

        [TestCase]
        public void ClickingBuy_OnAffordableCard_OpensConfirmModal_WithSkinNameAndPriceInBody()
        {
            GlobalState.Instance.AddCoins(1000);
            var (_, _, skinsGrid, _, _, _, _, modalRoot) = Build();

            var bananaCard = FindCard(skinsGrid, "banana"); // price 200.
            ClickAction(bananaCard);

            var modal = modalRoot.GetComponentInChildren<ConfirmModal>(true);
            AssertBool(modal != null).IsTrue();
            var body = modal.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.gameObject.name == "BodyLabel");
            AssertString(body.text).Contains("Banana Suit");
            AssertString(body.text).Contains("200");
        }

        [TestCase]
        public void ConfirmingPurchase_SpendsCoins_UnlocksAndEquipsSkin_ThenRefreshesCards()
        {
            GlobalState.Instance.AddCoins(1000);
            var (_, _, skinsGrid, _, _, _, _, modalRoot) = Build();

            var bananaCard = FindCard(skinsGrid, "banana");
            ClickAction(bananaCard);
            var modal = modalRoot.GetComponentInChildren<ConfirmModal>(true);

            InvokePrivate(modal, "OnConfirmPressed");

            AssertInt(GlobalState.Instance.State.Coins).IsEqual(800); // 1000 - 200.
            AssertString(GlobalState.Instance.State.SelectedSkinId).IsEqual("banana"); // auto-equipped.
            var refreshedBanana = FindCard(skinsGrid, "banana");
            AssertString(ActionText(refreshedBanana).text).IsEqual("EQUIPPED");
            NUnit.Framework.Assert.AreSame(ExpectedPreview("banana"), PreviewImage(refreshedBanana).sprite);
            NUnit.Framework.Assert.AreEqual(Color.white, PreviewImage(refreshedBanana).color);
            NUnit.Framework.Assert.AreEqual(Color.clear, PreviewBacking(refreshedBanana).color);
        }

        [TestCase]
        public void RefreshCards_RestoresFocusToRegeneratedPurchasableCard()
        {
            EventSystem eventSystem = CreateEventSystem();
            GlobalState.Instance.AddCoins(1000);
            var (controller, _, skinsGrid, _, _, _, _, _) = Build();
            SkinCard bananaCard = FindCard(skinsGrid, "banana");
            eventSystem.SetSelectedGameObject(ActionButton(bananaCard).gameObject);

            InvokePrivate(controller, "RefreshCards");

            GameObject selectedObject = eventSystem.currentSelectedGameObject;
            SkinCard selectedCard = selectedObject != null
                ? selectedObject.GetComponentInParent<SkinCard>()
                : null;
            NUnit.Framework.Assert.IsNotNull(selectedCard);
            NUnit.Framework.Assert.AreEqual("banana", selectedCard.CurrentSkinId);
            NUnit.Framework.Assert.AreSame(skinsGrid, selectedCard.transform.parent);
            NUnit.Framework.Assert.AreNotSame(
                bananaCard,
                selectedCard,
                "Focus must move from the replaced card to its regenerated counterpart.");
        }

        [TestCase]
        public void CancellingPurchase_DoesNotSpendCoinsOrEquip_ClearsGuardSoASecondRequestReopensModal()
        {
            GlobalState.Instance.AddCoins(1000);
            var (_, _, skinsGrid, _, _, _, _, modalRoot) = Build();

            var bananaCard = FindCard(skinsGrid, "banana");
            ClickAction(bananaCard);
            var firstModal = modalRoot.GetComponentInChildren<ConfirmModal>(true);

            InvokePrivate(firstModal, "OnCancelPressed");

            AssertInt(GlobalState.Instance.State.Coins).IsEqual(1000); // untouched.
            AssertString(GlobalState.Instance.State.SelectedSkinId).IsEqual("default"); // untouched.
            NUnit.Framework.Assert.AreEqual(Color.black, PreviewImage(FindCard(skinsGrid, "banana")).color);

            // Guard must have cleared — pressing Buy again must open a fresh modal.
            var refreshedBanana = FindCard(skinsGrid, "banana");
            ClickAction(refreshedBanana);
            AssertInt(modalRoot.GetComponentsInChildren<ConfirmModal>(true).Length).IsEqual(1);
        }

        [TestCase]
        public void PressingBuyTwice_WhileModalAlreadyOpen_DoesNotOpenASecondModal()
        {
            GlobalState.Instance.AddCoins(1000);
            var (_, _, skinsGrid, _, _, _, _, modalRoot) = Build();

            var bananaCard = FindCard(skinsGrid, "banana");
            ClickAction(bananaCard);
            // RefreshCards was NOT called by opening the modal, so the same card reference is still valid.
            ClickAction(bananaCard);

            AssertInt(modalRoot.GetComponentsInChildren<ConfirmModal>(true).Length).IsEqual(1);
        }

        // ==================== bottom nav ====================

        [TestCase]
        public void SkinsTab_IsAGenuineNoOp()
        {
            var (_, _, skinsGrid, _, _, skinsButton, _, modalRoot) = Build();
            int cardCountBefore = skinsGrid.GetComponentsInChildren<SkinCard>(true).Length;

            skinsButton.onClick.Invoke();

            AssertInt(skinsGrid.GetComponentsInChildren<SkinCard>(true).Length).IsEqual(cardCountBefore);
            AssertInt(modalRoot.GetComponentsInChildren<SettingsModal>(true).Length).IsEqual(0);
        }

        [TestCase]
        public void SettingsTab_OpensSettingsModal_AndResetsActiveTabBackToSkins_NotHome()
        {
            var (_, _, _, _, navBar, _, settingsButton, modalRoot) = Build();

            settingsButton.onClick.Invoke();

            AssertBool(modalRoot.GetComponentInChildren<SettingsModal>(true) != null).IsTrue();
            AssertInt(navBar.ActiveTabIndex).IsEqual(BottomNavBar.SkinsTabIndex);
        }

        [TestCase]
        public void OnDestroy_UnwiresBottomNav_NoExceptionOnLaterTabPress()
        {
            var (controller, _, _, _, _, skinsButton, _, _) = Build();

            UnityEngine.Object.DestroyImmediate(controller);
            _controllerGo = null;

            // Must not throw despite the controller being gone.
            skinsButton.onClick.Invoke();
        }
    }
}
