namespace CapySwarm.Tests
{
    using System.Linq;
    using System.Reflection;
    using NUnit.Framework;
    using TMPro;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;
    using CapySwarm.Editor.Import;
    using CapySwarm.Game;
    using CapySwarm.Rendering;
    using CapySwarm.UI;
    using CapySwarm.Types;

    /// <summary>
    /// The Game.unity scene authored by <see cref="Editor.Build.GameSceneBuilder"/> loads
    /// headless without exceptions, carries the expected root hierarchy (Game/World/Camera/Canvas/
    /// EventSystem), and has every GameController serialized reference wired (arena registry, world
    /// mount, player herd, bots container, bot prefab, pickup pool, camera, joystick). Guards against a
    /// broken/unwired scene shipping green, including the UI minimum (HUD/joystick/pause/results)
    /// existing and no GameObject in the scene carrying a missing script reference.
    /// </summary>
    [TestFixture]
    public sealed class GameSceneTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";
        private const string AbilityLineMaterialPath = "Assets/CapySwarm/Content/Art/Materials/AbilityLine.mat";
        private const string JoystickBaseSpritePath = "Assets/ThirdParty/VirtualJoystick/Skins/Base_Split.png";
        private const string JoystickKnobSpritePath = "Assets/ThirdParty/VirtualJoystick/Skins/ButtonBase_Split.png";

        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), $"Game scene missing at {ScenePath} (run GameSceneBuilder.BuildAll).");
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);
        }

        [Test]
        public void GameScene_HasExpectedRootHierarchy()
        {
            var roots = _scene.GetRootGameObjects().Select(g => g.name).ToArray();
            CollectionAssert.Contains(roots, "Game");
            CollectionAssert.Contains(roots, "World");
            CollectionAssert.Contains(roots, "Camera");
            CollectionAssert.Contains(roots, "Canvas");
        }

        [Test]
        public void GameScene_GameControllerReferences_AreAllWired()
        {
            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");

            Assert.IsTrue(controller.ValidateWiring(out string error), $"GameController wiring incomplete: {error}");
        }

        [Test]
        public void GameScene_AbilityLineMaterial_IsCommittedUrp2DAsset()
        {
            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");

            var expected = AssetDatabase.LoadAssetAtPath<Material>(AbilityLineMaterialPath);
            Assert.IsNotNull(expected, $"committed ability line material missing at {AbilityLineMaterialPath}.");

            var actual = new SerializedObject(controller).FindProperty("_abilityLineMaterial").objectReferenceValue as Material;
            Assert.AreSame(expected, actual, "GameController._abilityLineMaterial must reference the committed material asset.");
            Assert.AreEqual("Universal Render Pipeline/2D/Sprite-Unlit-Default", actual.shader.name,
                "AbilityLine must use the URP 2D unlit sprite shader.");
            Assert.IsFalse(actual.IsKeywordEnabled("ETC1_EXTERNAL_ALPHA"),
                "AbilityLine must not serialize the ETC1 split-alpha keyword: it has no alpha texture and external alpha is disabled.");
        }

        [Test]
        public void GameScene_HasPlayerHerdAndPickupPoolAndCamera()
        {
            Assert.IsNotNull(FindInScene<HerdView>(), "scene must contain a player HerdView.");
            Assert.IsNotNull(FindInScene<PickupPool>(), "scene must contain a PickupPool.");
            Assert.IsNotNull(FindInScene<FollowCamera>(), "scene must contain a FollowCamera.");
        }

        /// <summary>
        /// The committed scene carries its own serialized copy of FollowCamera's framing baseline (set
        /// from the C# default at AddComponent time), so changing
        /// <see cref="ResponsiveZoomMath.ReferenceOrthographicSize"/> without regenerating the scene
        /// would leave the shipped framing stale. This pin turns that silent drift into a red test.
        /// </summary>
        [Test]
        public void GameScene_FollowCameraReferenceSize_MatchesAuthoredConstant()
        {
            var camera = FindInScene<FollowCamera>();
            Assert.IsNotNull(camera, "scene must contain a FollowCamera.");

            var so = new SerializedObject(camera);
            Assert.AreEqual(ResponsiveZoomMath.ReferenceOrthographicSize,
                so.FindProperty("_referenceOrthographicSize").floatValue, 1e-4f,
                "committed Game.unity's FollowCamera._referenceOrthographicSize must match " +
                "ResponsiveZoomMath.ReferenceOrthographicSize (regenerate the scene via GameSceneBuilder after changing the const).");
        }

        [Test]
        public void GameScene_HasEventSystem()
        {
            Assert.IsNotNull(FindInScene<UnityEngine.EventSystems.EventSystem>(),
                "scene must contain an EventSystem for uGUI input to work at all.");
        }

        [Test]
        public void GameScene_HasUiMinimum_JoystickHudPauseResults()
        {
            Assert.IsNotNull(FindInScene<TouchJoystick>(), "scene must contain a TouchJoystick.");
            Assert.IsNotNull(FindInScene<HUDController>(), "scene must contain a HUDController.");
            Assert.IsNotNull(FindInScene<PauseMenu>(), "scene must contain a PauseMenu.");
            Assert.IsNotNull(FindInScene<ResultsOverlay>(), "scene must contain a ResultsOverlay.");
        }

        [Test]
        public void GameScene_ResultsHierarchy_IsSafeCappedScrollableAndOrdered()
        {
            ResultsOverlay results = FindInScene<ResultsOverlay>();
            Assert.IsNotNull(results, "scene must contain a ResultsOverlay.");
            Assert.IsTrue(results.gameObject.activeSelf,
                "ResultsOverlay must stay active so it can receive RoundEnded while its panel is hidden.");

            var resultsObject = new SerializedObject(results);
            var panel = (GameObject)resultsObject.FindProperty("_panelRoot").objectReferenceValue;
            Assert.IsNotNull(panel, "ResultsOverlay._panelRoot must be wired.");
            Assert.IsFalse(panel.activeSelf,
                "the wired panel starts inactive so its focus scope cannot steal gameplay selection.");
            Assert.AreSame(results.transform, panel.transform.parent);

            Transform safeRegion = FindPath(panel.transform, "SafeRegion");
            Assert.IsNotNull(safeRegion.GetComponent<SafeAreaFitter>());
            RectTransform safeRect = (RectTransform)safeRegion;
            Assert.AreEqual(Vector2.zero, safeRect.anchorMin);
            Assert.AreEqual(Vector2.one, safeRect.anchorMax);
            Assert.AreEqual(Vector2.zero, safeRect.offsetMin);
            Assert.AreEqual(Vector2.zero, safeRect.offsetMax);

            GlowPanel resultsCard = FindPath(safeRegion, "ResultsCard").GetComponent<GlowPanel>();
            Assert.IsNotNull(resultsCard);
            Assert.IsTrue(resultsCard.CurrentStyle.Equals(StyleFactory.Modal()));
            Transform viewport = FindPath(resultsCard.ContentRect, "ScrollViewport");
            CollectionAssert.AreEqual(
                new[] { "ScrollViewport" },
                ChildNames(resultsCard.ContentRect),
                "the entire ResultsCard body must participate in the capped scroll view.");
            Assert.IsNotNull(viewport.GetComponent<RectMask2D>());
            ScrollRect scrollRect = viewport.GetComponent<ScrollRect>();
            Assert.IsNotNull(scrollRect);
            Assert.IsFalse(scrollRect.horizontal);
            Assert.AreEqual(ScrollRect.MovementType.Clamped, scrollRect.movementType);
            Assert.IsNull(scrollRect.verticalScrollbar);

            Transform content = FindPath(viewport, "ResultsContent");
            CollectionAssert.AreEqual(
                new[]
                {
                    "Title",
                    "ScoreText",
                    "BadgeCalloutText",
                    "RunStatsCard",
                    "RankSlot",
                    "TopScoresCard",
                    "ProgressionCard",
                    "MissionsSection",
                    "AchievementsSection",
                    "NextGoalText",
                    "Actions",
                    "NavStatusText",
                },
                ChildNames(content));
            CollectionAssert.AreEqual(
                new[] { "CoinsText", "MaxHerdText", "BotsDefeatedText" },
                ChildNames(FindPath(content, "RunStatsCard/Content")));
            CollectionAssert.AreEqual(
                new[] { "RankBadge" },
                ChildNames(FindPath(content, "RankSlot/Content")));
            CollectionAssert.AreEqual(
                new[] { "TopScoresHeading", "TopScoresRows" },
                ChildNames(FindPath(content, "TopScoresCard/Content")));
            CollectionAssert.AreEqual(
                new[] { "Row1", "Row2", "Row3" },
                ChildNames(FindPath(content, "TopScoresCard/Content/TopScoresRows")));
            CollectionAssert.AreEqual(
                new[] { "UnlocksText" },
                ChildNames(FindPath(content, "ProgressionCard/Content")));
            CollectionAssert.AreEqual(
                new[] { "Header", "MissionsContainer" },
                ChildNames(FindPath(content, "MissionsSection")));
            CollectionAssert.AreEqual(
                new[] { "Header", "AchievementsContainer" },
                ChildNames(FindPath(content, "AchievementsSection")));
            CollectionAssert.AreEqual(
                new[] { "PlayAgainButton", "ChangeArenaButton", "HomeButton", "ShopButton" },
                ChildNames(FindPath(content, "Actions")));

            TextMeshProUGUI navStatus = FindPath(content, "NavStatusText").GetComponent<TextMeshProUGUI>();
            Assert.IsTrue(navStatus.gameObject.activeSelf);
            Assert.AreEqual(string.Empty, navStatus.text);
            Assert.IsNull(navStatus.GetComponent<Selectable>(),
                "NavStatusText remains visible state, not an action in the navigation chain.");
        }

        [Test]
        public void GameScene_ResultsReferencesFontsAndCappedPanel_AreFullyWired()
        {
            ResultsOverlay results = FindInScene<ResultsOverlay>();
            var resultsObject = new SerializedObject(results);
            GameObject panel = (GameObject)resultsObject.FindProperty("_panelRoot").objectReferenceValue;
            Transform safeRegion = FindPath(panel.transform, "SafeRegion");
            GlowPanel resultsCard = FindPath(safeRegion, "ResultsCard").GetComponent<GlowPanel>();
            Transform cardContent = resultsCard.ContentRect;
            ScrollRect scrollRect = FindPath(cardContent, "ScrollViewport").GetComponent<ScrollRect>();
            RectTransform resultsContent = (RectTransform)FindPath(scrollRect.transform, "ResultsContent");
            LayoutElement viewportLayout = scrollRect.GetComponent<LayoutElement>();
            CappedScrollPanel capped = resultsCard.GetComponent<CappedScrollPanel>();
            Assert.IsNotNull(capped);

            var cappedObject = new SerializedObject(capped);
            Assert.AreSame(safeRegion, cappedObject.FindProperty("_safeRegion").objectReferenceValue);
            Assert.AreSame(resultsCard, cappedObject.FindProperty("_panel").objectReferenceValue);
            Assert.AreSame(cardContent, cappedObject.FindProperty("_panelContent").objectReferenceValue);
            Assert.AreSame(scrollRect, cappedObject.FindProperty("_scrollRect").objectReferenceValue);
            Assert.AreSame(resultsContent, cappedObject.FindProperty("_scrollContent").objectReferenceValue);
            Assert.AreSame(viewportLayout, cappedObject.FindProperty("_viewportLayout").objectReferenceValue);
            Assert.AreEqual(
                MenuSurfaceLayout.ResultsMaxWidth,
                cappedObject.FindProperty("_surfaceMaxWidth").floatValue);

            var expectedReferences = new (string field, string path)[]
            {
                ("_scoreText", "ScoreText"),
                ("_rankBadge", "RankSlot/Content/RankBadge"),
                ("_maxHerdText", "RunStatsCard/Content/MaxHerdText"),
                ("_botsDefeatedText", "RunStatsCard/Content/BotsDefeatedText"),
                ("_coinsText", "RunStatsCard/Content/CoinsText"),
                ("_badgeCalloutText", "BadgeCalloutText"),
                ("_topScoresHeading", "TopScoresCard/Content/TopScoresHeading"),
                ("_unlocksText", "ProgressionCard/Content/UnlocksText"),
                ("_nextGoalText", "NextGoalText"),
                ("_missionsContainer", "MissionsSection/MissionsContainer"),
                ("_achievementsContainer", "AchievementsSection/AchievementsContainer"),
                ("_playAgainButton", "Actions/PlayAgainButton"),
                ("_changeArenaButton", "Actions/ChangeArenaButton"),
                ("_homeButton", "Actions/HomeButton"),
                ("_shopButton", "Actions/ShopButton"),
            };
            foreach ((string field, string path) in expectedReferences)
            {
                Assert.AreSame(
                    FindPath(resultsContent, path).gameObject,
                    ((Component)resultsObject.FindProperty(field).objectReferenceValue).gameObject,
                    $"ResultsOverlay.{field} must remain wired to {path}.");
            }
            GameObject topScoresRoot =
                (GameObject)resultsObject.FindProperty("_topScoresRoot").objectReferenceValue;
            Assert.AreSame(
                FindPath(resultsContent, "TopScoresCard").gameObject,
                topScoresRoot,
                "ResultsOverlay._topScoresRoot must reference the complete optional card.");
            Assert.IsTrue(
                topScoresRoot.activeSelf,
                "TopScoresCard must be authored as an active layout child; the inactive Results " +
                "panel hides it while the active root preserves first-pass scroll measurement.");
            GameObject unlocksRoot =
                (GameObject)resultsObject.FindProperty("_unlocksRoot").objectReferenceValue;
            Assert.IsNotNull(unlocksRoot, "ResultsOverlay._unlocksRoot must be wired.");
            Assert.AreSame(
                FindPath(resultsContent, "ProgressionCard").gameObject,
                unlocksRoot,
                "ResultsOverlay._unlocksRoot must reference the complete optional card.");
            Assert.IsTrue(
                unlocksRoot.activeSelf,
                "ProgressionCard must be authored as an active layout child; the inactive Results " +
                "panel hides it while the active root preserves first-pass scroll measurement.");
            Assert.IsNotNull(resultsObject.FindProperty("_controller").objectReferenceValue);

            ThemePalette palette = ThemePalette.Load();
            Assert.AreSame(palette.KenneyFuture, FindFont(resultsContent, "Title"));
            Assert.AreSame(palette.KenneyFuture, FindFont(resultsContent, "ScoreText"));
            Assert.AreEqual(
                palette.SizeScale.XXL,
                FindPath(resultsContent, "ScoreText").GetComponent<TextMeshProUGUI>().fontSize,
                "ScoreText must remain the Results surface's largest focal type.");
            Assert.AreSame(palette.KenneyFuture, FindFont(resultsContent, "MissionsSection/Header"));
            Assert.AreSame(palette.KenneyFuture, FindFont(resultsContent, "AchievementsSection/Header"));
            foreach (string path in new[]
            {
                "Actions/PlayAgainButton/Content/Label",
                "Actions/ChangeArenaButton/Content/Label",
                "Actions/HomeButton/Content/Label",
                "Actions/ShopButton/Content/Label",
            })
            {
                Assert.AreSame(palette.KenneyFuture, FindFont(resultsContent, path));
            }
            foreach (string path in new[]
            {
                "BadgeCalloutText",
                "RunStatsCard/Content/CoinsText",
                "RunStatsCard/Content/MaxHerdText",
                "RunStatsCard/Content/BotsDefeatedText",
                "ProgressionCard/Content/UnlocksText",
                "NextGoalText",
                "NavStatusText",
            })
            {
                TMP_FontAsset font = FindFont(resultsContent, path);
                Assert.IsTrue(font == palette.NunitoBold || font == palette.NunitoRegular,
                    $"{path} must use a Nunito body face.");
            }
            Assert.AreSame(
                palette.NunitoRegular,
                resultsObject.FindProperty("_dynamicLabelFont").objectReferenceValue);
            Assert.AreSame(
                resultsObject.FindProperty("_playAgainButton").objectReferenceValue,
                cappedObject.FindProperty("_initialSelection").objectReferenceValue);
        }

        [Test]
        public void GameScene_ResultsRankBadgeAndTopScoresCard_AreFullyAuthoredAndWired()
        {
            ResultsOverlay results = FindInScene<ResultsOverlay>();
            var resultsObject = new SerializedObject(results);
            GameObject panel = (GameObject)resultsObject.FindProperty("_panelRoot").objectReferenceValue;
            Transform safeRegion = FindPath(panel.transform, "SafeRegion");
            GlowPanel resultsCard = FindPath(safeRegion, "ResultsCard").GetComponent<GlowPanel>();
            ScrollRect scrollRect = FindPath(
                resultsCard.ContentRect,
                "ScrollViewport").GetComponent<ScrollRect>();
            Transform resultsContent = FindPath(scrollRect.transform, "ResultsContent");
            ThemePalette palette = ThemePalette.Load();

            RankBadge rankBadge =
                (RankBadge)resultsObject.FindProperty("_rankBadge").objectReferenceValue;
            Assert.IsNotNull(rankBadge, "ResultsOverlay._rankBadge must be wired.");
            Assert.AreSame(
                FindPath(resultsContent, "RankSlot/Content/RankBadge").gameObject,
                rankBadge.gameObject);
            Assert.AreEqual(
                new Vector2(448f, 80f),
                ((RectTransform)rankBadge.transform).sizeDelta,
                "Results rank badge must retain the accepted Arena Select geometry.");
            CollectionAssert.AreEqual(
                new[] { "Glow", "OuterHex", "InnerFace", "TierNumeral", "RankName", "ProgressTrack" },
                ChildNames(rankBadge.transform));
            CollectionAssert.AreEqual(
                new[] { "ProgressFill" },
                ChildNames(FindPath(rankBadge.transform, "ProgressTrack")));

            var badgeObject = new SerializedObject(rankBadge);
            var expectedBadgeReferences = new (string field, string path)[]
            {
                ("_glow", "Glow"),
                ("_outerHex", "OuterHex"),
                ("_innerFace", "InnerFace"),
                ("_tierNumeral", "TierNumeral"),
                ("_rankName", "RankName"),
                ("_progressTrack", "ProgressTrack"),
                ("_progressFill", "ProgressTrack/ProgressFill"),
            };
            foreach ((string field, string path) in expectedBadgeReferences)
            {
                Assert.AreSame(
                    FindPath(rankBadge.transform, path).gameObject,
                    ((Component)badgeObject.FindProperty(field).objectReferenceValue).gameObject,
                    $"RankBadge.{field} must reference {path}.");
            }

            Image glow = (Image)badgeObject.FindProperty("_glow").objectReferenceValue;
            Image outerHex = (Image)badgeObject.FindProperty("_outerHex").objectReferenceValue;
            Image innerFace = (Image)badgeObject.FindProperty("_innerFace").objectReferenceValue;
            TextMeshProUGUI tierNumeral =
                (TextMeshProUGUI)badgeObject.FindProperty("_tierNumeral").objectReferenceValue;
            TextMeshProUGUI rankName =
                (TextMeshProUGUI)badgeObject.FindProperty("_rankName").objectReferenceValue;
            Image progressTrack =
                (Image)badgeObject.FindProperty("_progressTrack").objectReferenceValue;
            Image progressFill =
                (Image)badgeObject.FindProperty("_progressFill").objectReferenceValue;

            Assert.AreEqual(RankBadgeSpriteGenerator.GlowSpriteName, glow.sprite.name);
            Assert.AreEqual(RankBadgeSpriteGenerator.SolidSpriteName, outerHex.sprite.name);
            Assert.AreEqual(RankBadgeSpriteGenerator.SolidSpriteName, innerFace.sprite.name);
            Assert.AreEqual(palette.DarkSurface, innerFace.color);
            Assert.AreSame(palette.KenneyFuture, tierNumeral.font);
            Assert.AreSame(palette.KenneyFuture, rankName.font);
            Assert.AreEqual(new Vector2(40f, 0f), glow.rectTransform.anchoredPosition);
            Assert.AreEqual(new Vector2(80f, 80f), glow.rectTransform.sizeDelta);
            Assert.AreEqual(new Vector2(40f, 0f), outerHex.rectTransform.anchoredPosition);
            Assert.AreEqual(new Vector2(64f, 64f), outerHex.rectTransform.sizeDelta);
            Assert.AreEqual(new Vector2(40f, 0f), innerFace.rectTransform.anchoredPosition);
            Assert.AreEqual(new Vector2(50f, 50f), innerFace.rectTransform.sizeDelta);
            Assert.AreEqual(new Vector2(40f, 0f), tierNumeral.rectTransform.anchoredPosition);
            Assert.AreEqual(new Vector2(64f, 40f), tierNumeral.rectTransform.sizeDelta);
            Assert.AreEqual(new Vector2(88f, 13f), rankName.rectTransform.anchoredPosition);
            Assert.AreEqual(new Vector2(360f, 34f), rankName.rectTransform.sizeDelta);
            Assert.AreEqual(new Vector2(88f, -17f), progressTrack.rectTransform.anchoredPosition);
            Assert.AreEqual(new Vector2(210f, 3f), progressTrack.rectTransform.sizeDelta);
            Assert.AreEqual(Image.Type.Simple, progressTrack.type);
            Assert.IsFalse(progressTrack.preserveAspect);
            Assert.AreEqual(Image.Type.Filled, progressFill.type);
            Assert.AreEqual(Image.FillMethod.Horizontal, progressFill.fillMethod);
            Assert.AreEqual((int)Image.OriginHorizontal.Left, progressFill.fillOrigin);
            Assert.IsFalse(progressFill.preserveAspect);
            Assert.AreSame(progressTrack.sprite, progressFill.sprite);
            Assert.AreEqual("I", tierNumeral.text);
            Assert.AreEqual("BRONZE CAPY", rankName.text);
            Assert.AreEqual(0f, progressFill.fillAmount, 0.0001f);
            Assert.IsTrue(
                rankBadge.GetComponentsInChildren<Graphic>(true)
                    .All(graphic => !graphic.raycastTarget),
                "the Results rank badge must remain display-only.");

            var expectedSectionContentHeights = new (string path, float height)[]
            {
                ("RankSlot", 100f),
                ("TopScoresCard", 232f),
                ("ProgressionCard", 64f),
            };
            Vector2 panelBleed = GlowPanel.ComputeBleedPadding(StyleFactory.Panel());
            foreach ((string path, float height) in expectedSectionContentHeights)
            {
                LayoutElement layoutElement =
                    FindPath(resultsContent, path).GetComponent<LayoutElement>();
                Assert.AreEqual(
                    height + panelBleed.y * 2f,
                    layoutElement.minHeight,
                    0.001f,
                    $"{path} must preserve its accepted minimum content height plus glow bleed.");
                Assert.AreEqual(
                    height + panelBleed.y * 2f,
                    layoutElement.preferredHeight,
                    0.001f,
                    $"{path} must preserve its accepted content height plus glow bleed.");
            }

            GameObject topScoresRoot =
                (GameObject)resultsObject.FindProperty("_topScoresRoot").objectReferenceValue;
            Assert.AreSame(FindPath(resultsContent, "TopScoresCard").gameObject, topScoresRoot);
            Assert.IsTrue(
                topScoresRoot.activeSelf,
                "the complete top-scores card must remain an active layout child so the first " +
                "preferred-height pass measures every later Results sibling.");
            GlowPanel topScoresPanel = topScoresRoot.GetComponent<GlowPanel>();
            Assert.IsNotNull(topScoresPanel);
            Assert.IsTrue(topScoresPanel.CurrentStyle.Equals(StyleFactory.Panel()));

            TextMeshProUGUI heading =
                (TextMeshProUGUI)resultsObject.FindProperty("_topScoresHeading").objectReferenceValue;
            Assert.AreSame(
                FindPath(resultsContent, "TopScoresCard/Content/TopScoresHeading").gameObject,
                heading.gameObject);
            Assert.AreEqual("BATTLE TOP SCORES", heading.text);
            Assert.AreSame(palette.KenneyFuture, heading.font);
            Assert.AreEqual(palette.NeonCyan, heading.color);
            Assert.AreEqual(TextWrappingModes.NoWrap, heading.textWrappingMode);
            Assert.AreEqual(32f, heading.GetComponent<LayoutElement>().preferredHeight);

            Transform rowsRoot = FindPath(
                resultsContent,
                "TopScoresCard/Content/TopScoresRows");
            VerticalLayoutGroup rowsLayout = rowsRoot.GetComponent<VerticalLayoutGroup>();
            Assert.IsNotNull(rowsLayout);
            Assert.AreEqual(MenuSurfaceLayout.SmallGap, rowsLayout.spacing);

            SerializedProperty rowsProperty = resultsObject.FindProperty("_topScoreRows");
            Assert.AreEqual(3, rowsProperty.arraySize);
            for (int index = 0; index < rowsProperty.arraySize; index++)
            {
                int position = index + 1;
                Transform row = FindPath(rowsRoot, $"Row{position}");
                Assert.AreEqual(index, row.GetSiblingIndex());
                Assert.IsFalse(row.gameObject.activeSelf, $"{row.name} must start hidden.");
                CollectionAssert.AreEqual(
                    new[] { "PositionText", "ScoreText", "FinishedMarkerText" },
                    ChildNames(row));

                SerializedProperty rowProperty = rowsProperty.GetArrayElementAtIndex(index);
                Assert.AreSame(
                    row.gameObject,
                    rowProperty.FindPropertyRelative("Root").objectReferenceValue);
                TextMeshProUGUI positionText = FindPath(row, "PositionText")
                    .GetComponent<TextMeshProUGUI>();
                TextMeshProUGUI scoreText = FindPath(row, "ScoreText")
                    .GetComponent<TextMeshProUGUI>();
                TextMeshProUGUI finishedMarkerText = FindPath(row, "FinishedMarkerText")
                    .GetComponent<TextMeshProUGUI>();
                Assert.AreSame(
                    positionText,
                    rowProperty.FindPropertyRelative("PositionText").objectReferenceValue);
                Assert.AreSame(
                    scoreText,
                    rowProperty.FindPropertyRelative("ScoreText").objectReferenceValue);
                Assert.AreSame(
                    finishedMarkerText,
                    rowProperty.FindPropertyRelative("FinishedMarkerText").objectReferenceValue);

                LayoutElement rowHeight = row.GetComponent<LayoutElement>();
                Assert.AreEqual(48f, rowHeight.minHeight);
                Assert.AreEqual(48f, rowHeight.preferredHeight);
                Image rowBackground = row.GetComponent<Image>();
                Assert.AreEqual(StyleFactory.Panel().Fill, rowBackground.color);
                Assert.IsFalse(rowBackground.raycastTarget);

                HorizontalLayoutGroup rowLayout = row.GetComponent<HorizontalLayoutGroup>();
                Assert.AreEqual(12, rowLayout.padding.left);
                Assert.AreEqual(12, rowLayout.padding.right);
                Assert.AreEqual(MenuSurfaceLayout.SmallGap, rowLayout.spacing);
                Assert.AreEqual(TextAnchor.MiddleCenter, rowLayout.childAlignment);

                Assert.AreEqual($"#{position}", positionText.text);
                Assert.AreEqual("0", scoreText.text);
                Assert.AreEqual("THIS RUN", finishedMarkerText.text);
                Assert.AreSame(palette.NunitoBold, positionText.font);
                Assert.AreSame(palette.NunitoRegular, scoreText.font);
                Assert.AreSame(palette.NunitoBold, finishedMarkerText.font);
                Assert.IsTrue((positionText.fontStyle & FontStyles.Bold) != 0);
                Assert.IsTrue((finishedMarkerText.fontStyle & FontStyles.Bold) != 0);
                Assert.AreEqual(palette.NeonCyan, finishedMarkerText.color);
                Assert.IsFalse(finishedMarkerText.gameObject.activeSelf);
                Assert.AreEqual(TextAlignmentOptions.MidlineLeft, positionText.alignment);
                Assert.AreEqual(TextAlignmentOptions.MidlineLeft, scoreText.alignment);
                Assert.AreEqual(TextAlignmentOptions.MidlineRight, finishedMarkerText.alignment);
                Assert.AreEqual(TextWrappingModes.NoWrap, positionText.textWrappingMode);
                Assert.AreEqual(TextWrappingModes.NoWrap, scoreText.textWrappingMode);
                Assert.AreEqual(TextWrappingModes.NoWrap, finishedMarkerText.textWrappingMode);

                AssertResultsScoreColumn(positionText, 64f, 64f, 0f);
                AssertResultsScoreColumn(scoreText, 0f, 0f, 1f);
                AssertResultsScoreColumn(finishedMarkerText, 120f, 120f, 0f);
            }

            Assert.AreEqual(
                0,
                topScoresRoot.GetComponentsInChildren<Selectable>(true).Length,
                "the top-scores block must remain display-only.");
            Assert.IsTrue(
                topScoresRoot.GetComponentsInChildren<Graphic>(true)
                    .All(graphic => !graphic.raycastTarget),
                "every Image and TMP label in the score block must ignore raycasts.");
        }

        [Test]
        public void GameScene_ResultsActions_HaveExplicitFocusStylesTouchFloorAndContrast()
        {
            ResultsOverlay results = FindInScene<ResultsOverlay>();
            var resultsObject = new SerializedObject(results);
            Button[] order =
            {
                (Button)resultsObject.FindProperty("_playAgainButton").objectReferenceValue,
                (Button)resultsObject.FindProperty("_changeArenaButton").objectReferenceValue,
                (Button)resultsObject.FindProperty("_homeButton").objectReferenceValue,
                (Button)resultsObject.FindProperty("_shopButton").objectReferenceValue,
            };
            CappedScrollPanel capped = results.GetComponentInChildren<CappedScrollPanel>(true);
            ThemePalette palette = ThemePalette.Load();
            GlowStyle secondaryRest = StyleFactory.Panel().WithAccent(
                palette.NeonCyan,
                palette.NeonCyanMuted);
            GlowStyle secondaryFocused = secondaryRest.WithAccent(
                palette.NeonCyan,
                palette.NeonCyan);

            for (int i = 0; i < order.Length; i++)
            {
                Button button = order[i];
                Navigation navigation = button.navigation;
                Assert.AreEqual(Navigation.Mode.Explicit, navigation.mode, button.name);
                Assert.AreSame(i > 0 ? order[i - 1] : null, navigation.selectOnUp, button.name);
                Assert.AreSame(i + 1 < order.Length ? order[i + 1] : null, navigation.selectOnDown, button.name);
                Assert.IsNull(navigation.selectOnLeft, button.name);
                Assert.IsNull(navigation.selectOnRight, button.name);

                LayoutElement layoutElement = button.GetComponent<LayoutElement>();
                Assert.GreaterOrEqual(layoutElement.minHeight, MenuSurfaceLayout.ControlHeight, button.name);
                Assert.GreaterOrEqual(layoutElement.preferredHeight, MenuSurfaceLayout.ControlHeight, button.name);

                ScrollFocusTarget focusTarget = button.GetComponent<ScrollFocusTarget>();
                Assert.IsNotNull(focusTarget, $"{button.name} must carry ScrollFocusTarget.");
                var focusObject = new SerializedObject(focusTarget);
                Assert.AreSame(capped, focusObject.FindProperty("_owner").objectReferenceValue);
                GameObject indicator = (GameObject)focusObject.FindProperty("_focusIndicator").objectReferenceValue;
                Assert.IsFalse(indicator.activeSelf);
                Image[] edges = indicator.GetComponentsInChildren<Image>(true);
                Assert.AreEqual(4, edges.Length);
                Assert.IsTrue(edges.All(edge => !edge.raycastTarget));
                Assert.IsTrue(edges.All(edge => edge.color == palette.NeonCyan));
                Assert.IsTrue(edges.All(edge =>
                    Mathf.Approximately(((RectTransform)edge.transform).rect.width, 3f) ||
                    Mathf.Approximately(((RectTransform)edge.transform).rect.height, 3f)));

                GlowPanel buttonPanel = button.GetComponent<GlowPanel>();
                AnimatedButton animated = button.GetComponent<AnimatedButton>();
                var animatedObject = new SerializedObject(animated);
                Assert.AreSame(buttonPanel, animatedObject.FindProperty("_glowPanel").objectReferenceValue);
                bool secondary = i > 0;
                Assert.AreEqual(secondary, animatedObject.FindProperty("_ownerStyled").boolValue);
                Assert.AreEqual(secondary, focusObject.FindProperty("_applyGlowStyles").boolValue);
                if (secondary)
                {
                    Assert.IsTrue(buttonPanel.CurrentStyle.Equals(secondaryRest));
                    Assert.AreEqual(
                        palette.NeonCyan,
                        buttonPanel.ContentRect.Find("Label").GetComponent<TextMeshProUGUI>().color);
                    Assert.IsTrue(GetPrivateField<GlowStyle>(focusTarget, "_restStyle").Equals(secondaryRest));
                    Assert.IsTrue(GetPrivateField<GlowStyle>(focusTarget, "_focusedStyle").Equals(secondaryFocused));
                }
                else
                {
                    Assert.IsTrue(buttonPanel.CurrentStyle.Equals(StyleFactory.BtnNormal()));
                    Assert.AreEqual(
                        palette.ButtonFontColor,
                        buttonPanel.ContentRect.Find("Label").GetComponent<TextMeshProUGUI>().color);
                }
            }

            Assert.GreaterOrEqual(ContrastRatio(secondaryRest.BorderColor, secondaryRest.Fill), 3f,
                "the resting cyan secondary boundary must meet 3:1 against its dark fill.");
            Assert.GreaterOrEqual(ContrastRatio(secondaryFocused.BorderColor, secondaryFocused.Fill), 3f,
                "the selected cyan secondary boundary must meet 3:1 against its dark fill.");
        }

        /// <summary>
        /// JoystickLayer must be the first HUD child so every interactive control raycasts above the
        /// joystick, and must carry the TouchJoystick facade.
        /// </summary>
        [Test]
        public void GameScene_JoystickLayer_IsFirstHudSibling()
        {
            var joystick = FindInScene<TouchJoystick>();
            Assert.IsNotNull(joystick, "scene must contain a TouchJoystick.");
            Assert.AreEqual("JoystickLayer", joystick.gameObject.name, "TouchJoystick must sit on the JoystickLayer root.");
            Assert.AreEqual(0, joystick.transform.GetSiblingIndex(),
                "JoystickLayer must be the first HUD child so every interactive control raycasts above the joystick.");
        }

        /// <summary>
        /// The top HUD (TopBar stats + GoalChips) lives under a full-stretch HudSafeContent container
        /// carrying a SafeAreaFitter, so on notched/rounded devices the timer, stats, and Pause button
        /// render inside Screen.safeArea instead of behind the notch or clipped by a rounded corner.
        /// Pins the container's presence, its fitter, and its full-stretch base rect (anchors exactly
        /// (0,0)/(1,1), zero offsets) — the fitter needs the whole HUD rect as its un-inset base.
        /// </summary>
        [Test]
        public void GameScene_HudSafeContent_HasSafeAreaFitterAndFullStretchRect()
        {
            var safeContent = FindGameObjectInScene("HudSafeContent");
            Assert.IsNotNull(safeContent, "HUD must carry a HudSafeContent child (the safe-area container for the top HUD).");

            Assert.IsNotNull(safeContent.GetComponent<SafeAreaFitter>(),
                "HudSafeContent must carry a SafeAreaFitter so the top HUD insets to Screen.safeArea.");

            var rt = (RectTransform)safeContent.transform;
            Assert.AreEqual(Vector2.zero, rt.anchorMin, "HudSafeContent must be full-stretch (anchorMin (0,0)).");
            Assert.AreEqual(Vector2.one, rt.anchorMax, "HudSafeContent must be full-stretch (anchorMax (1,1)).");
            Assert.AreEqual(Vector2.zero, rt.offsetMin, "HudSafeContent must have zero base offsets before the fitter insets it.");
            Assert.AreEqual(Vector2.zero, rt.offsetMax, "HudSafeContent must have zero base offsets before the fitter insets it.");
        }

        /// <summary>
        /// TopBar and GoalChips must be reparented under HudSafeContent (not direct HUD children) so
        /// they inset with the safe area. Their top-anchored layouts are unchanged — now relative to
        /// the safe rect instead of the full HUD rect.
        /// </summary>
        [Test]
        public void GameScene_TopBarAndGoalChips_AreChildrenOfHudSafeContent()
        {
            var safeContent = FindGameObjectInScene("HudSafeContent");
            Assert.IsNotNull(safeContent, "HUD must carry a HudSafeContent child.");

            var topBar = FindGameObjectInScene("TopBar");
            Assert.IsNotNull(topBar, "scene must contain a TopBar.");
            Assert.AreSame(safeContent.transform, topBar.transform.parent,
                "TopBar must be parented under HudSafeContent, not directly under HUD.");

            var goalChips = FindGameObjectInScene("GoalChips");
            Assert.IsNotNull(goalChips, "scene must contain a GoalChips row.");
            Assert.AreSame(safeContent.transform, goalChips.transform.parent,
                "GoalChips must be parented under HudSafeContent, not directly under HUD.");
        }

        /// <summary>
        /// HudSafeContent must sit below the full-screen overlays in HUD's child order so the
        /// Results/AbilityChoice/onboarding scrims still draw over the top HUD. JoystickLayer staying
        /// HUD's first child is covered by <see cref="GameScene_JoystickLayer_IsFirstHudSibling"/> and
        /// is not re-asserted here.
        /// </summary>
        [Test]
        public void GameScene_HudSafeContent_RendersBelowOverlays()
        {
            var hud = FindGameObjectInScene("HUD");
            Assert.IsNotNull(hud, "scene must contain a HUD root under the Canvas.");

            var siblingNames = hud.transform.Cast<Transform>().Select(t => t.name).ToList();
            int safeContentIndex = siblingNames.IndexOf("HudSafeContent");
            int resultsIndex = siblingNames.IndexOf("Results");
            int abilityIndex = siblingNames.IndexOf("AbilityChoiceOverlay");
            int onboardingIndex = siblingNames.IndexOf("InGameOnboarding");

            Assert.GreaterOrEqual(safeContentIndex, 0, "HUD must directly parent HudSafeContent.");
            Assert.Greater(resultsIndex, safeContentIndex, "Results overlay must render above HudSafeContent.");
            Assert.Greater(abilityIndex, safeContentIndex, "AbilityChoiceOverlay must render above HudSafeContent.");
            Assert.Greater(onboardingIndex, safeContentIndex, "InGameOnboarding overlay must render above HudSafeContent.");
        }

        /// <summary>
        /// GameSceneBuilder authors both modes' base and knob at 128/64 px using the shared
        /// joystick skin. Pins that the committed Game.unity carries the rebuilt
        /// hierarchy and real sprite references, not just that the builder source says so.
        /// </summary>
        [Test]
        public void GameScene_Joystick_FixedAndDynamicArt_UseAuthoredLayout()
        {
            var joystick = FindInScene<TouchJoystick>();
            Assert.IsNotNull(joystick, "scene must contain a TouchJoystick.");

            var so = new SerializedObject(joystick);
            AssertJoystickVisual(so, "_fixedBase", 128f, JoystickBaseSpritePath, "Base_Split", "FixedBase");
            AssertJoystickVisual(so, "_fixedKnob", 64f, JoystickKnobSpritePath, "ButtonBase_Split", "FixedKnob");
            AssertJoystickVisual(so, "_dynamicBase", 128f, JoystickBaseSpritePath, "Base_Split", "DynamicBase");
            AssertJoystickVisual(so, "_dynamicKnob", 64f, JoystickKnobSpritePath, "ButtonBase_Split", "DynamicKnob");

            AssertJoystickImportSettings(JoystickBaseSpritePath);
            AssertJoystickImportSettings(JoystickKnobSpritePath);
        }

        private static void AssertJoystickVisual(SerializedObject touchJoystickSo, string fieldName,
            float expectedSize, string expectedAssetPath, string expectedSpriteName, string label)
        {
            var rect = touchJoystickSo.FindProperty(fieldName).objectReferenceValue as RectTransform;
            Assert.IsNotNull(rect, $"TouchJoystick.{fieldName} not wired.");
            Assert.AreEqual(new Vector2(expectedSize, expectedSize), rect.sizeDelta,
                $"{label} must be {expectedSize}x{expectedSize}.");

            var image = rect.GetComponent<Image>();
            Assert.IsNotNull(image != null ? image.sprite : null, $"{label} Image must have a sprite assigned.");
            Assert.AreEqual(expectedSpriteName, image.sprite.name,
                $"{label} must use the vendor {expectedSpriteName} sprite, not a placeholder.");
            Assert.AreEqual(expectedAssetPath, AssetDatabase.GetAssetPath(image.sprite),
                $"{label} must use the exact governed joystick texture asset.");
        }

        private static void AssertJoystickImportSettings(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            Assert.IsNotNull(importer, $"No TextureImporter for {assetPath}.");

            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType,
                $"{assetPath}: textureType must be Sprite.");
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode,
                $"{assetPath}: spriteImportMode must be Single.");
            Assert.AreEqual(ViewScale.PixelsPerUnit, importer.spritePixelsPerUnit,
                $"{assetPath}: PPU must match ViewScale.PixelsPerUnit.");
            Assert.IsFalse(importer.mipmapEnabled, $"{assetPath}: mipmaps must be off.");
            Assert.AreEqual(FilterMode.Bilinear, importer.filterMode,
                $"{assetPath}: filter must be Bilinear.");
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode,
                $"{assetPath}: wrap mode must be Clamp.");

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            Assert.AreEqual((int)SpriteAlignment.Center, settings.spriteAlignment,
                $"{assetPath}: pivot must be centered.");
            Assert.AreEqual(SpriteMeshType.FullRect, settings.spriteMeshType,
                $"{assetPath}: sprite mesh must be FullRect.");

            foreach (string platform in new[] { "iPhone", "Android" })
            {
                TextureImporterPlatformSettings platformSettings =
                    importer.GetPlatformTextureSettings(platform);
                Assert.IsTrue(platformSettings.overridden,
                    $"{assetPath}: {platform} settings must be overridden.");
                Assert.AreEqual(TextureImporterCompression.Compressed, platformSettings.textureCompression,
                    $"{assetPath}: {platform} texture compression must be Compressed.");
                Assert.AreEqual(TextureImporterFormat.ASTC_6x6, platformSettings.format,
                    $"{assetPath}: {platform} format must be ASTC 6x6.");
            }
        }

        /// <summary>
        /// TouchJoystick's own OnScreenStick / activation-surface / CanvasGroup wiring must all be
        /// present -- a missing reference degrades silently at runtime the same way the other wiring
        /// guards in this file exist to catch.
        /// </summary>
        [Test]
        public void GameScene_TouchJoystick_AllReferences_AreWired()
        {
            var joystick = FindInScene<TouchJoystick>();
            Assert.IsNotNull(joystick, "scene must contain a TouchJoystick.");

            var so = new SerializedObject(joystick);
            string[] required =
            {
                "_safeRegion", "_fixedSurface", "_fixedCanvasGroup", "_fixedBase", "_fixedKnob", "_fixedStick",
                "_dynamicSurface", "_dynamicVisualRoot", "_dynamicCanvasGroup", "_dynamicBase", "_dynamicKnob", "_dynamicStick",
            };
            foreach (var field in required)
                Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, $"TouchJoystick.{field} not wired.");
        }

        [Test]
        public void GameScene_PauseMenuSettingsButton_AndSettingsModalPrefab_AreWired()
        {
            var pauseMenu = FindInScene<PauseMenu>();
            Assert.IsNotNull(pauseMenu, "scene must contain a PauseMenu.");

            var so = new SerializedObject(pauseMenu);
            Assert.IsNotNull(so.FindProperty("_settingsButton").objectReferenceValue,
                "PauseMenu._settingsButton not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsModalPrefab").objectReferenceValue,
                "PauseMenu._settingsModalPrefab not wired.");
        }

        [Test]
        public void GameScene_HasAbilityChoiceOverlay_WiredOntoGameController()
        {
            var overlay = FindInScene<AbilityChoiceOverlayController>();
            Assert.IsNotNull(overlay, "scene must contain an AbilityChoiceOverlayController.");

            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");
            var wired = new SerializedObject(controller).FindProperty("_abilityOverlay").objectReferenceValue;
            Assert.AreSame(overlay, wired, "GameController._abilityOverlay must reference the scene's AbilityChoiceOverlayController.");
        }

        [Test]
        public void GameScene_EveryAuthoredButton_HasAnimatedButton()
        {
            foreach (var button in _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
            {
                Assert.IsNotNull(button.GetComponent<AnimatedButton>(),
                    $"Button '{button.name}' must carry an AnimatedButton for shared press/release feedback.");
            }
        }

        [Test]
        public void GameScene_AnimatedButtonWiring_PreservesPlainAndResultsOwnershipBoundaries()
        {
            // Non-Results contexts still flow through the shared plain CreateButton helper. Results
            // deliberately has its own glow-backed primary/secondary family and is asserted separately.
            var hud = FindInScene<HUDController>();
            Assert.IsNotNull(hud, "scene must contain a HUDController.");
            AssertPlainAnimatedButtonWiring(
                new SerializedObject(hud).FindProperty("_pauseButton").objectReferenceValue as Button,
                "HUDController._pauseButton (top bar)");

            var pauseMenu = FindInScene<PauseMenu>();
            Assert.IsNotNull(pauseMenu, "scene must contain a PauseMenu.");
            AssertPlainAnimatedButtonWiring(
                new SerializedObject(pauseMenu).FindProperty("_resumeButton").objectReferenceValue as Button,
                "PauseMenu._resumeButton (pause)");

            var results = FindInScene<ResultsOverlay>();
            Assert.IsNotNull(results, "scene must contain a ResultsOverlay.");
            AssertGlowAnimatedButtonWiring(
                new SerializedObject(results).FindProperty("_playAgainButton").objectReferenceValue as Button,
                "ResultsOverlay._playAgainButton (results)",
                ownerStyled: false);

            var abilityOverlay = FindInScene<AbilityChoiceOverlayController>();
            Assert.IsNotNull(abilityOverlay, "scene must contain an AbilityChoiceOverlayController.");
            var abilitySo = new SerializedObject(abilityOverlay);
            AssertPlainAnimatedButtonWiring(
                abilitySo.FindProperty("_rerollButton").objectReferenceValue as Button,
                "AbilityChoiceOverlayController._rerollButton (ability choice)");
            AssertPlainAnimatedButtonWiring(
                abilitySo.FindProperty("_cards").GetArrayElementAtIndex(0).FindPropertyRelative("Button").objectReferenceValue as Button,
                "AbilityChoiceOverlayController._cards[0].Button (ability choice)");

            var onboarding = FindInScene<InGameOnboardingOverlay>();
            Assert.IsNotNull(onboarding, "scene must contain an InGameOnboardingOverlay.");
            AssertPlainAnimatedButtonWiring(
                new SerializedObject(onboarding).FindProperty("_gotItButton").objectReferenceValue as Button,
                "InGameOnboardingOverlay._gotItButton (onboarding)");

            var demoLab = FindInScene<DemoLabPanelController>();
            Assert.IsNotNull(demoLab, "scene must contain a DemoLabPanelController.");
            AssertPlainAnimatedButtonWiring(
                new SerializedObject(demoLab).FindProperty("_offerButton").objectReferenceValue as Button,
                "DemoLabPanelController._offerButton (DemoLab)");
        }

        [Test]
        public void GameScene_NoGameObjectHasAMissingScript()
        {
            AssertNoMissingScripts(_scene);
        }

        /// <summary>
        /// The full-screen panel decoration remains non-interactive. Automatic onboarding is safe
        /// through the gameplay gate, while presentation-only callers may still show the same panel
        /// over a live round; in both cases only the Got It button should capture input.
        /// </summary>
        [Test]
        public void GameScene_InGameOnboardingPanel_DoesNotBlockRaycasts()
        {
            var overlay = FindInScene<InGameOnboardingOverlay>();
            Assert.IsNotNull(overlay, "scene must contain an InGameOnboardingOverlay.");

            var panelRoot = new SerializedObject(overlay).FindProperty("_panelRoot").objectReferenceValue as GameObject;
            Assert.IsNotNull(panelRoot, "InGameOnboardingOverlay._panelRoot must be wired.");

            var panelImage = panelRoot.GetComponent<Image>();
            Assert.IsNotNull(panelImage, "the onboarding panel root must carry an Image (the full-screen scrim).");
            Assert.IsFalse(panelImage.raycastTarget,
                "the onboarding panel decoration must not block raycasts; gameplay ownership is enforced by the gate, " +
                "and manual presentation must preserve routing to controls beneath the decoration.");
        }

        /// <summary>
        /// Regression guard: <c>PickupPool</c>/<c>HerdView</c> art-asset references
        /// (loaded via AssetDatabase BEFORE the builder's EditorSceneManager.NewScene switch) silently
        /// serialized as null in an earlier scene build — nothing asserted their non-nullness
        /// because ValidateWiring only covers GameController's own fields. Fixed by loading those refs
        /// AFTER the scene switch; this test is the guard.
        /// </summary>
        [Test]
        public void GameScene_PickupPoolAndHerdView_HaveArtAssetReferencesWired()
        {
            var pool = FindInScene<PickupPool>();
            Assert.IsNotNull(pool);
            var poolSo = new SerializedObject(pool);
            Assert.IsNotNull(poolSo.FindProperty("_foodPrefab").objectReferenceValue, "PickupPool._foodPrefab not wired.");
            Assert.IsNotNull(poolSo.FindProperty("_coinPrefab").objectReferenceValue, "PickupPool._coinPrefab not wired.");
            Assert.IsNotNull(poolSo.FindProperty("_shieldPrefab").objectReferenceValue, "PickupPool._shieldPrefab not wired.");
            Assert.IsNotNull(poolSo.FindProperty("_energyPrefab").objectReferenceValue, "PickupPool._energyPrefab not wired.");

            var herd = FindInScene<HerdView>();
            Assert.IsNotNull(herd);
            var herdSo = new SerializedObject(herd);
            Assert.IsNotNull(herdSo.FindProperty("_heroAnimationSet").objectReferenceValue, "HerdView._heroAnimationSet not wired.");
            Assert.IsNotNull(herdSo.FindProperty("_followerAnimationSet").objectReferenceValue, "HerdView._followerAnimationSet not wired.");
        }

        /// <summary>
        /// Regression guard, same pattern as
        /// <see cref="GameScene_PickupPoolAndHerdView_HaveArtAssetReferencesWired"/> above:
        /// GameController's _solidWhiteSprite/_mallFloorTileSprite/_backroomsCarpetSprite fields are
        /// loaded via AssetDatabase in GameSceneBuilder.WireGameController and must actually be present
        /// in the SHIPPED scene, not just in the builder's code path. If _solidWhiteSprite is unwired,
        /// EnsureArenaFillBackground's own early-return guard (GameController.cs) makes the ENTIRE
        /// background-fill feature a silent no-op at runtime -- invisible to every headless test that
        /// doesn't specifically assert this wiring, including the gameplay-suite determinism harness
        /// (a no-op is trivially deterministic). _mallFloorTileSprite/_backroomsCarpetSprite are
        /// documented as falling back to a flat Configure(ownColor) if unwired (degraded, not a
        /// full no-op), but should still be wired for the tiled-floor visual to actually render.
        /// </summary>
        [Test]
        public void GameScene_ArenaFillBackground_HasSpriteReferencesWired()
        {
            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");
            var so = new SerializedObject(controller);
            Assert.IsNotNull(so.FindProperty("_solidWhiteSprite").objectReferenceValue,
                "GameController._solidWhiteSprite not wired -- EnsureArenaFillBackground silently no-ops " +
                "the ENTIRE background-fill feature without it (Game.unity needs regenerating via " +
                "GameSceneBuilder in the interactive editor).");
            Assert.IsNotNull(so.FindProperty("_mallFloorTileSprite").objectReferenceValue,
                "GameController._mallFloorTileSprite not wired -- Mall's tiled-floor override would " +
                "silently fall back to a flat color.");
            Assert.IsNotNull(so.FindProperty("_backroomsCarpetSprite").objectReferenceValue,
                "GameController._backroomsCarpetSprite not wired -- Backrooms' tiled-carpet override " +
                "would silently fall back to a flat color.");
        }

        /// <summary>
        /// Regression guard, same pattern as
        /// <see cref="GameScene_ArenaFillBackground_HasSpriteReferencesWired"/> above: GameController's
        /// _defeatBurstPrefab field is loaded via AssetDatabase in GameSceneBuilder.WireGameController
        /// and must actually be present in the SHIPPED scene, not just in the builder's code path. If
        /// unwired, GameController.SpawnDefeatBurst's own early-return guard makes the ENTIRE effect a
        /// silent no-op at runtime -- no bot defeat ever shows a burst, invisible to every headless test
        /// that doesn't specifically assert this wiring (a no-op is trivially green everywhere else).
        /// </summary>
        [Test]
        public void GameScene_DefeatBurstPrefab_IsWired()
        {
            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");
            var so = new SerializedObject(controller);
            Assert.IsNotNull(so.FindProperty("_defeatBurstPrefab").objectReferenceValue,
                "GameController._defeatBurstPrefab not wired -- SpawnDefeatBurst silently no-ops the " +
                "ENTIRE effect without it (Game.unity needs regenerating via GameSceneBuilder in the " +
                "interactive editor).");
        }

        // ============================== coordinate-space identity guards ===================

        /// <summary>
        /// The Game scene's "World" mount (the arena's parent) must sit at WORLD-IDENTITY (position
        /// zero, rotation identity, scale one). <see cref="ArenaLoader.ReadInstance"/> converts obstacle
        /// and spawn positions in arena-root-LOCAL space (<c>Transform.InverseTransformPoint</c> at
        /// ArenaLoader.cs:96), while <c>GameContext.UnitsToPx</c>/<c>HerdView.UnitsToPx</c> convert WORLD
        /// space with the same affine formula — the two agree ONLY while the World mount AND the loaded
        /// arena root are both at world-identity. If this guard ever fails, an arena author has
        /// moved the World mount (or a future arena prefab's root) off origin, and obstacle/spawn
        /// gameplay-pixel coordinates will silently diverge from the herd's world-space conversions.
        /// </summary>
        [Test]
        public void WorldMount_IsAtWorldIdentity()
        {
            var worldMount = ResolveWorldMount();
            AssertWorldIdentity(worldMount, "Game scene 'World' mount");
        }

        /// <summary>
        /// After <see cref="ArenaLoader.Load"/> + parenting under the World mount (exactly what
        /// <c>GameController.StartRound</c> does at ArenaLoader.cs-Load → SetParent(_worldMount, false)),
        /// the Mall arena instance root's WORLD transform must be identity. This is the second half of
        /// the coordinate-space invariant guarded above: the mount is identity (previous test) AND the
        /// prefab root is at local-identity, so <c>SetParent(mount, false)</c> preserves it and the
        /// root's world transform is identity — keeping ArenaLoader's LOCAL-space conversions
        /// lock-step with GameContext/HerdView's WORLD-space ones.
        /// </summary>
        [Test]
        public void ArenaRoot_AfterLoadAndParenting_IsAtWorldIdentity()
        {
            var worldMount = ResolveWorldMount();

            var registry = AssetDatabase.LoadAssetAtPath<ArenaRegistry>(RegistryPath);
            Assert.IsNotNull(registry, $"ArenaRegistry not found at {RegistryPath}.");

            var loaded = ArenaLoader.Load(registry, ArenaId.Mall);
            Assert.IsNotNull(loaded?.Instance, "ArenaLoader.Load(Mall) must return an instance.");
            try
            {
                loaded.Instance.transform.SetParent(worldMount, false);
                AssertWorldIdentity(loaded.Instance.transform,
                    "Mall arena root after Load+parenting under 'World' mount");
            }
            finally
            {
                if (loaded?.Instance != null)
                    Object.DestroyImmediate(loaded.Instance);
            }
        }

        private Transform ResolveWorldMount()
        {
            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");
            var worldMount = new SerializedObject(controller).FindProperty("_worldMount").objectReferenceValue as Transform;
            Assert.IsNotNull(worldMount, "GameController._worldMount must be wired (the arena parent / coordinate-space anchor).");
            return worldMount;
        }

        private static void AssertWorldIdentity(Transform t, string label)
        {
            Assert.AreEqual(0f, t.position.x, 1e-4f,
                $"{label}: world position.x must be 0 — ArenaLoader (root-LOCAL, ArenaLoader.cs InverseTransformPoint) " +
                "and GameContext/HerdView (WORLD-space UnitsToPx) agree only at world-identity.");
            Assert.AreEqual(0f, t.position.y, 1e-4f,
                $"{label}: world position.y must be 0 — coordinate-space invariant (see ArenaLoader.ReadInstance).");
            Assert.AreEqual(0f, t.position.z, 1e-4f,
                $"{label}: world position.z must be 0 — coordinate-space invariant.");
            Assert.IsTrue(t.rotation == Quaternion.identity,
                $"{label}: rotation must be identity — a rotated mount/root breaks the LOCAL-vs-WORLD affine agreement.");
            Assert.AreEqual(1f, t.lossyScale.x, 1e-3f,
                $"{label}: world scale.x must be 1 — a scaled mount/root breaks the LOCAL-vs-WORLD affine agreement.");
            Assert.AreEqual(1f, t.lossyScale.y, 1e-3f,
                $"{label}: world scale.y must be 1 — coordinate-space invariant.");
            Assert.AreEqual(1f, t.lossyScale.z, 1e-3f,
                $"{label}: world scale.z must be 1 — coordinate-space invariant.");
        }

        internal static void AssertNoMissingScripts(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                {
                    var components = transform.gameObject.GetComponents<Component>();
                    foreach (var component in components)
                    {
                        Assert.IsNotNull(component,
                            $"GameObject '{GetPath(transform)}' has a missing script reference.");
                    }
                }
            }
        }

        private static string GetPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static Transform FindPath(Transform root, string path)
        {
            Transform found = root.Find(path);
            Assert.IsNotNull(found, $"expected Results hierarchy path '{path}' under '{root.name}'.");
            return found;
        }

        private static string[] ChildNames(Transform parent)
        {
            return parent.Cast<Transform>().Select(child => child.name).ToArray();
        }

        private static TMP_FontAsset FindFont(Transform root, string path)
        {
            TextMeshProUGUI label = FindPath(root, path).GetComponent<TextMeshProUGUI>();
            Assert.IsNotNull(label, $"{path} must carry TextMeshProUGUI.");
            return label.font;
        }

        private static void AssertResultsScoreColumn(
            TextMeshProUGUI label,
            float expectedMinimumWidth,
            float expectedPreferredWidth,
            float expectedFlexibleWidth)
        {
            LayoutElement layoutElement = label.GetComponent<LayoutElement>();
            Assert.IsNotNull(layoutElement, $"{label.name} must carry a LayoutElement.");
            Assert.AreEqual(expectedMinimumWidth, layoutElement.minWidth, label.name);
            Assert.AreEqual(expectedPreferredWidth, layoutElement.preferredWidth, label.name);
            Assert.AreEqual(expectedFlexibleWidth, layoutElement.flexibleWidth, label.name);
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} must exist.");
            return (T)field.GetValue(target);
        }

        private static float ContrastRatio(Color first, Color second)
        {
            float firstLuminance = RelativeLuminance(first);
            float secondLuminance = RelativeLuminance(second);
            float lighter = Mathf.Max(firstLuminance, secondLuminance);
            float darker = Mathf.Min(firstLuminance, secondLuminance);
            return (lighter + 0.05f) / (darker + 0.05f);
        }

        private static float RelativeLuminance(Color color)
        {
            return 0.2126f * SrgbToLinear(color.r)
                + 0.7152f * SrgbToLinear(color.g)
                + 0.0722f * SrgbToLinear(color.b);
        }

        private static float SrgbToLinear(float channel)
        {
            return channel <= 0.04045f
                ? channel / 12.92f
                : Mathf.Pow((channel + 0.055f) / 1.055f, 2.4f);
        }

        private static void AssertPlainAnimatedButtonWiring(Button button, string label)
        {
            Assert.IsNotNull(button, $"{label} button must be wired before its AnimatedButton wiring can be checked.");

            var animated = button.GetComponent<AnimatedButton>();
            Assert.IsNotNull(animated, $"{label} button must carry an AnimatedButton.");

            var so = new SerializedObject(animated);
            Assert.IsNull(so.FindProperty("_glowPanel").objectReferenceValue,
                $"{label} button's AnimatedButton._glowPanel must stay null — Game builder buttons have no GlowPanel.");
            Assert.IsFalse(so.FindProperty("_ownerStyled").boolValue,
                $"{label} button's AnimatedButton._ownerStyled must stay false — Game builder buttons style themselves.");
        }

        private static void AssertGlowAnimatedButtonWiring(
            Button button,
            string label,
            bool ownerStyled)
        {
            Assert.IsNotNull(button, $"{label} button must be wired.");
            GlowPanel panel = button.GetComponent<GlowPanel>();
            Assert.IsNotNull(panel, $"{label} button must carry GlowPanel.");
            AnimatedButton animated = button.GetComponent<AnimatedButton>();
            Assert.IsNotNull(animated, $"{label} button must carry AnimatedButton.");

            var serialized = new SerializedObject(animated);
            Assert.AreSame(panel, serialized.FindProperty("_glowPanel").objectReferenceValue);
            Assert.AreEqual(ownerStyled, serialized.FindProperty("_ownerStyled").boolValue);
        }

        private T FindInScene<T>() where T : Component
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }
            return null;
        }

        /// <summary>Finds a GameObject by exact name anywhere in the scene. The HUD structural nodes
        /// this is used for (HUD, HudSafeContent, TopBar, GoalChips) each have a unique name, so the
        /// first match is unambiguous.</summary>
        private GameObject FindGameObjectInScene(string name)
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var match = root.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.gameObject.name == name);
                if (match != null)
                    return match.gameObject;
            }
            return null;
        }
    }
}
