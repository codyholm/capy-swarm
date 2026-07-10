namespace CapySwarm.Tests
{
    using System.IO;
    using System.Linq;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;
    using TMPro;
    using CapySwarm.Editor.Import;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// The <c>ArenaSelect.unity</c> scene authored by
    /// <see cref="Editor.Build.ArenaSelectSceneBuilder"/> loads headless without exceptions, carries
    /// the expected root hierarchy, has every <see cref="ArenaSelectController"/>/
    /// <see cref="BottomNavBar"/>/<see cref="ArenaCard"/> serialized reference wired, and has no
    /// missing-script GameObjects. Mirrors <c>MainMenuSceneTests</c>'/<c>GameSceneTests</c>'
    /// conventions exactly.
    /// </summary>
    [TestFixture]
    public sealed class ArenaSelectSceneTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/ArenaSelect.unity";
        private static readonly Vector2 ReferenceCanvasSize = new Vector2(1080f, 1920f);

        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(File.Exists(ScenePath), $"ArenaSelect scene missing at {ScenePath} (run ArenaSelectSceneBuilder.BuildAll).");
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);
        }

        [Test]
        public void ArenaSelectScene_HasExpectedRootHierarchy()
        {
            var roots = _scene.GetRootGameObjects().Select(g => g.name).ToArray();
            CollectionAssert.Contains(roots, "Camera");
            CollectionAssert.Contains(roots, "Canvas");
            CollectionAssert.Contains(roots, "EventSystem");
            CollectionAssert.Contains(roots, "ArenaSelectController");
        }

        [Test]
        public void ArenaSelectScene_HasCameraWithAudioListener()
        {
            var camera = FindInScene<Camera>();
            Assert.IsNotNull(camera, "scene must contain a Camera.");
            Assert.IsNotNull(camera.GetComponent<AudioListener>(),
                "the Camera must carry an AudioListener — a standalone Single-loaded scene with none " +
                "leaves AudioManager silent (same trap GameSceneBuilder/MainMenuSceneBuilder's Camera fixes).");
        }

        [Test]
        public void ArenaSelectScene_HasEventSystem()
        {
            Assert.IsNotNull(FindInScene<UnityEngine.EventSystems.EventSystem>(),
                "scene must contain an EventSystem for uGUI input to work at all.");
        }

        [Test]
        public void ArenaSelectScene_HasBackgroundGradient()
        {
            var gradient = FindInScene<BackgroundGradient>();
            Assert.IsNotNull(gradient, "scene must contain a BackgroundGradient.");
            Assert.IsNotNull(gradient.GetComponent<Image>(), "BackgroundGradient must carry an Image.");
        }

        [Test]
        public void ArenaSelectScene_HasSafeAreaFitter()
        {
            SafeAreaFitter[] fitters = FindAllInScene<SafeAreaFitter>();
            Assert.AreEqual(1, fitters.Length, "Arena Select must have exactly one SafeAreaFitter.");
            Assert.AreEqual("Content", fitters[0].gameObject.name,
                "the existing full Content root must remain the only safe-area owner.");
        }

        [Test]
        public void ArenaSelectScene_HasPatternOverlay_TiledOnBackgroundWithLabModulateAlpha()
        {
            var background = FindInScene<BackgroundGradient>();
            Assert.IsNotNull(background, "scene must contain a BackgroundGradient.");

            Transform patternOverlay = background.transform.Find("PatternOverlay");
            Assert.IsNotNull(patternOverlay, "Background must have a PatternOverlay child.");
            Assert.IsTrue(patternOverlay.gameObject.activeSelf, "PatternOverlay must be active — always on, never gated.");

            var image = patternOverlay.GetComponent<Image>();
            Assert.IsNotNull(image, "PatternOverlay must carry an Image.");
            Assert.AreEqual(Image.Type.Tiled, image.type, "PatternOverlay must tile, not stretch.");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Patterns/pattern_34.png"), image.sprite,
                "PatternOverlay must use the pattern_34 sprite.");
            Assert.AreEqual(new Color(1f, 1f, 1f, 0.005f), image.color,
                "PatternOverlay must use the approved linear-space opacity.");
            Assert.IsFalse(image.raycastTarget, "PatternOverlay must not intercept input.");
        }

        [Test]
        public void ArenaSelectScene_HasAmbientParticles_WithParticleSpriteWired()
        {
            var particles = FindInScene<AmbientParticlesUI>();
            Assert.IsNotNull(particles, "scene must contain an AmbientParticlesUI.");

            var so = new SerializedObject(particles);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png"),
                so.FindProperty("_particleSprite").objectReferenceValue,
                "AmbientParticlesUI._particleSprite must be wired to the circle_05 sprite.");
        }

        [Test]
        public void ArenaSelectScene_BackgroundPatternAndParticles_AreOrderedBelowContent()
        {
            GameObject canvas = FindGameObjectInScene("Canvas");
            Assert.IsNotNull(canvas, "scene must contain a Canvas.");

            var siblingNames = canvas.transform.Cast<Transform>().Select(t => t.name).ToList();
            int backgroundIndex = siblingNames.IndexOf("Background");
            int particlesIndex = siblingNames.IndexOf("AmbientParticles");
            int contentIndex = siblingNames.IndexOf("Content");

            Assert.IsTrue(backgroundIndex >= 0 && particlesIndex >= 0 && contentIndex >= 0,
                "Canvas must directly parent Background, AmbientParticles, and Content.");
            Assert.Less(backgroundIndex, particlesIndex, "AmbientParticles must render above Background.");
            Assert.Less(particlesIndex, contentIndex, "Content must render above AmbientParticles.");
        }

        [Test]
        public void ArenaSelectScene_ArenaCardIsPresent_AndModeToggleContainerIsHidden()
        {
            var card = FindInScene<ArenaCard>();
            Assert.IsNotNull(card, "scene must contain an ArenaCard.");

            var modeToggle = FindInScene<ModeToggle>();
            Assert.IsNotNull(modeToggle, "scene must contain a ModeToggle (present but hidden — mode switching is dev-menu-only).");
            Assert.IsFalse(modeToggle.gameObject.activeSelf,
                "ModeToggle's container must start inactive — Battle is force-set regardless of the container's visibility.");
        }

        [Test]
        public void ArenaSelectScene_ArenaSelectControllerReferences_AreAllWired()
        {
            var controller = FindInScene<ArenaSelectController>();
            Assert.IsNotNull(controller, "scene root 'ArenaSelectController' must carry an ArenaSelectController.");

            var so = new SerializedObject(controller);
            Assert.IsNotNull(so.FindProperty("_arenaCard").objectReferenceValue, "ArenaSelectController._arenaCard not wired.");
            Assert.IsNotNull(so.FindProperty("_prevButton").objectReferenceValue, "ArenaSelectController._prevButton not wired.");
            Assert.IsNotNull(so.FindProperty("_nextButton").objectReferenceValue, "ArenaSelectController._nextButton not wired.");
            Assert.IsNotNull(so.FindProperty("_indexText").objectReferenceValue, "ArenaSelectController._indexText not wired.");
            Assert.IsNotNull(so.FindProperty("_coinsLabel").objectReferenceValue, "ArenaSelectController._coinsLabel not wired.");
            Assert.IsNotNull(so.FindProperty("_rankBadge").objectReferenceValue, "ArenaSelectController._rankBadge not wired.");
            Assert.IsNotNull(so.FindProperty("_bottomNav").objectReferenceValue, "ArenaSelectController._bottomNav not wired.");
            Assert.IsNotNull(so.FindProperty("_modeToggle").objectReferenceValue, "ArenaSelectController._modeToggle not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsModalPrefab").objectReferenceValue, "ArenaSelectController._settingsModalPrefab not wired.");
            Assert.IsNotNull(so.FindProperty("_modalRoot").objectReferenceValue, "ArenaSelectController._modalRoot not wired.");
        }

        [Test]
        public void ArenaSelectScene_ContentSwipeSurface_IsTransparentRaycastableAndPreservesButtonClickHandoff()
        {
            GameObject content = FindGameObjectInScene("Content");
            Assert.IsNotNull(content, "scene must contain the full Content root.");

            Image swipeSurface = content.GetComponent<Image>();
            Assert.IsNotNull(swipeSurface, "Content must carry the transparent swipe-surface Image.");
            Assert.AreEqual(0f, swipeSurface.color.a, 0.0001f, "the swipe surface must remain visually transparent.");
            Assert.IsTrue(swipeSurface.raycastTarget, "Content's swipe surface must participate in uGUI raycasts.");

            ArenaSwipeHandler swipeHandler = content.GetComponent<ArenaSwipeHandler>();
            Assert.IsNotNull(swipeHandler, "Content must carry ArenaSwipeHandler.");

            ArenaSelectController controller = FindInScene<ArenaSelectController>();
            var handlerSo = new SerializedObject(swipeHandler);
            Assert.AreSame(controller, handlerSo.FindProperty("_controller").objectReferenceValue,
                "ArenaSwipeHandler._controller must reference the scene controller.");

            var controllerSo = new SerializedObject(controller);
            var nextButton = (Button)controllerSo.FindProperty("_nextButton").objectReferenceValue;
            Assert.IsNotNull(nextButton, "the representative child Button must be wired before handoff is checked.");
            Assert.AreSame(nextButton.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(nextButton.gameObject),
                "the child Button must remain the click handler even with a raycastable Content parent.");
            Assert.AreSame(content, ExecuteEvents.GetEventHandler<IDragHandler>(nextButton.gameObject),
                "a drag beginning over the child Button must resolve to Content's swipe handler.");
        }

        [Test]
        public void ArenaSelectScene_PlayerStatusHeader_HasSettledLayoutAndRankBadgeProjection()
        {
            GameObject content = FindGameObjectInScene("Content");
            GameObject header = FindGameObjectInScene("PlayerStatusHeader");
            Assert.IsNotNull(header, "Content must contain the fixed player-status header.");
            Assert.AreSame(content.transform, header.transform.parent,
                "the header must be a direct child of the existing safe-area Content root.");
            Assert.IsNotNull(content.GetComponent<SafeAreaFitter>(),
                "the header must inherit the existing Content safe-area inset.");
            Assert.IsNull(header.GetComponent<Image>(), "the status row must not add a generic backing panel.");

            RectTransform headerRect = (RectTransform)header.transform;
            Assert.AreEqual(new Vector2(0.5f, 1f), headerRect.anchorMin);
            Assert.AreEqual(new Vector2(0.5f, 1f), headerRect.anchorMax);
            Assert.AreEqual(new Vector2(0.5f, 1f), headerRect.pivot);
            Assert.AreEqual(new Vector2(920f, 80f), headerRect.sizeDelta);
            Assert.AreEqual(new Vector2(0f, -32f), headerRect.anchoredPosition,
                "the header top must sit 32px below the safe-area Content top.");

            ArenaSelectController controller = FindInScene<ArenaSelectController>();
            var controllerSo = new SerializedObject(controller);
            var coinsLabel = (TextMeshProUGUI)controllerSo.FindProperty("_coinsLabel").objectReferenceValue;
            var rankBadge = (RankBadge)controllerSo.FindProperty("_rankBadge").objectReferenceValue;
            Assert.IsNotNull(coinsLabel, "controller coins label must be serialized.");
            Assert.IsNotNull(rankBadge, "controller rank badge must be serialized.");
            Assert.AreSame(header.transform, coinsLabel.transform.parent);
            Assert.AreSame(header.transform, rankBadge.transform.parent);

            AssertHalfRect(coinsLabel.rectTransform, Vector2.zero, new Vector2(0.5f, 1f), "coins");
            AssertHalfRect(
                (RectTransform)rankBadge.transform, new Vector2(0.5f, 0f), Vector2.one, "rank badge");

            ThemePalette palette = ThemePalette.Load();
            Assert.AreEqual(34f, coinsLabel.fontSize, 0.001f);
            Assert.AreEqual(palette.CoinGold, coinsLabel.color);
            Assert.AreEqual(TextAlignmentOptions.MidlineLeft, coinsLabel.alignment);
            AssertNoWrapping(coinsLabel, "coins");
            Assert.AreEqual(EmojiTextUtil.Sanitize("💰 0"), coinsLabel.text);
            Assert.AreSame(palette.EmojiSpriteAsset, coinsLabel.spriteAsset);
            Assert.IsFalse(coinsLabel.text.Contains("💰"), "design-time coins text must not leave a raw emoji glyph.");

            var badgeSo = new SerializedObject(rankBadge);
            Image glow = GetBadgeReference<Image>(badgeSo, "_glow");
            Image outerHex = GetBadgeReference<Image>(badgeSo, "_outerHex");
            Image innerFace = GetBadgeReference<Image>(badgeSo, "_innerFace");
            TextMeshProUGUI tierNumeral = GetBadgeReference<TextMeshProUGUI>(badgeSo, "_tierNumeral");
            TextMeshProUGUI rankName = GetBadgeReference<TextMeshProUGUI>(badgeSo, "_rankName");
            Image progressTrack = GetBadgeReference<Image>(badgeSo, "_progressTrack");
            Image progressFill = GetBadgeReference<Image>(badgeSo, "_progressFill");
            Assert.IsNull(badgeSo.FindProperty("_remainingPoints"),
                "RankBadge must not retain the removed remaining-points serialized contract.");
            Assert.IsFalse(rankBadge.GetComponentsInChildren<Transform>(true)
                    .Any(child => child.name == "RemainingPoints"),
                "RankBadge must not author a RemainingPoints child.");

            Assert.AreEqual(RankBadgeSpriteGenerator.GlowSpriteName, glow.sprite.name);
            Assert.AreEqual(RankBadgeSpriteGenerator.SolidSpriteName, outerHex.sprite.name);
            Assert.AreEqual(RankBadgeSpriteGenerator.SolidSpriteName, innerFace.sprite.name);
            Assert.AreEqual(palette.DarkSurface, innerFace.color);
            Assert.AreSame(palette.KenneyFuture, tierNumeral.font);
            Assert.AreSame(palette.KenneyFuture, rankName.font);
            Assert.AreEqual(Image.Type.Simple, progressTrack.type);
            Assert.IsNotNull(progressTrack.sprite);
            Assert.IsFalse(progressTrack.preserveAspect);
            Assert.AreEqual(Image.Type.Filled, progressFill.type);
            Assert.AreEqual(Image.FillMethod.Horizontal, progressFill.fillMethod);
            Assert.AreEqual((int)Image.OriginHorizontal.Left, progressFill.fillOrigin);
            Assert.IsNotNull(progressFill.sprite);
            Assert.IsFalse(progressFill.preserveAspect);

            Assert.AreEqual("I", tierNumeral.text);
            Assert.AreEqual("BRONZE CAPY", rankName.text);
            Assert.AreEqual(0f, progressFill.fillAmount, 0.0001f);
            AssertNoWrapping(tierNumeral, "tier numeral");
            AssertNoWrapping(rankName, "rank name");
            Assert.IsNull(tierNumeral.spriteAsset, "rank badge numeral must not depend on a TMP emoji sprite asset.");
            Assert.IsNull(rankName.spriteAsset, "rank badge name must not depend on a TMP emoji sprite asset.");
            Assert.IsFalse(rankName.text.Contains("<sprite"), "rank badge name must remain plain text.");

            Canvas.ForceUpdateCanvases();
            Rect badgeBounds = ((RectTransform)rankBadge.transform).rect;
            foreach (RectTransform child in rankBadge.GetComponentsInChildren<RectTransform>(true))
            {
                if (child == rankBadge.transform)
                    continue;

                Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                    rankBadge.transform, child);
                Assert.GreaterOrEqual(bounds.min.x, badgeBounds.xMin - 0.001f,
                    $"rank badge child '{child.name}' extends left of its right-half container.");
                Assert.LessOrEqual(bounds.max.x, badgeBounds.xMax + 0.001f,
                    $"rank badge child '{child.name}' extends right of its right-half container.");
                Assert.GreaterOrEqual(bounds.min.y, badgeBounds.yMin - 0.001f,
                    $"rank badge child '{child.name}' extends below its header row.");
                Assert.LessOrEqual(bounds.max.y, badgeBounds.yMax + 0.001f,
                    $"rank badge child '{child.name}' extends above its header row.");
            }
        }

        [Test]
        public void ArenaSelectScene_HeaderCardArrowsIndexAndBottomNav_DoNotOverlapAtReferenceResolution()
        {
            var scaler = FindInScene<CanvasScaler>();
            Assert.IsNotNull(scaler, "scene must contain its reference-resolution CanvasScaler.");
            Assert.AreEqual(ReferenceCanvasSize, scaler.referenceResolution);

            var elements = new[]
            {
                (name: "header", rect: GetReferenceRect("PlayerStatusHeader")),
                (name: "card", rect: GetReferenceRect("ArenaCard")),
                (name: "previous arrow", rect: GetReferenceRect("PrevButton")),
                (name: "next arrow", rect: GetReferenceRect("NextButton")),
                (name: "index", rect: GetReferenceRect("IndexText")),
                (name: "bottom navigation", rect: GetReferenceRect("BottomNavBar")),
            };

            for (int i = 0; i < elements.Length; i++)
            {
                for (int j = i + 1; j < elements.Length; j++)
                {
                    Assert.IsFalse(elements[i].rect.Overlaps(elements[j].rect),
                        $"{elements[i].name} {elements[i].rect} overlaps {elements[j].name} {elements[j].rect} " +
                        "at the authored 1080x1920 reference canvas.");
                }
            }
        }

        [Test]
        public void ArenaSelectScene_ArenaCardReferences_AreAllWired()
        {
            var card = FindInScene<ArenaCard>();
            Assert.IsNotNull(card, "scene must contain an ArenaCard.");

            var so = new SerializedObject(card);
            Assert.IsNotNull(so.FindProperty("_framePanel").objectReferenceValue, "ArenaCard._framePanel not wired.");
            Assert.IsNotNull(so.FindProperty("_cardBackground").objectReferenceValue, "ArenaCard._cardBackground not wired.");
            Assert.IsNotNull(so.FindProperty("_posterShader").objectReferenceValue, "ArenaCard._posterShader not wired.");
            Assert.IsNotNull(so.FindProperty("_thumbnailImage").objectReferenceValue, "ArenaCard._thumbnailImage not wired.");
            Assert.IsNotNull(so.FindProperty("_nameText").objectReferenceValue, "ArenaCard._nameText not wired.");
            Assert.IsNotNull(so.FindProperty("_difficultyText").objectReferenceValue, "ArenaCard._difficultyText not wired.");
            Assert.IsNotNull(so.FindProperty("_bestScoreText").objectReferenceValue, "ArenaCard._bestScoreText not wired.");
            Assert.IsNotNull(so.FindProperty("_lockOverlay").objectReferenceValue, "ArenaCard._lockOverlay not wired.");
            Assert.IsNotNull(so.FindProperty("_lockText").objectReferenceValue, "ArenaCard._lockText not wired.");
            Assert.IsNotNull(so.FindProperty("_playButton").objectReferenceValue, "ArenaCard._playButton not wired.");
        }

        [Test]
        public void ArenaSelectScene_CardBackground_HasNonNullSpriteAndNoBackgroundGradientComponent()
        {
            GameObject cardBackground = FindGameObjectInScene("CardBackground");
            Assert.IsNotNull(cardBackground, "ArenaCard must contain CardBackground.");

            var image = cardBackground.GetComponent<Image>();
            Assert.IsNotNull(image, "CardBackground must carry an Image.");
            // A null sprite makes uGUI emit an all-zero UV quad, which would collapse the poster
            // shader's procedural UV-space math to one flat color — this guards that specific failure
            // mode, not which sprite is actually used (the shader never samples it).
            Assert.IsNotNull(image.sprite, "CardBackground.Image.sprite must not be null (poster shader zero-UV collapse guard).");
            // Sliced would 9-slice the bordered builtin sprite's UVs instead of spanning one
            // continuous 0..1 quad, distorting the poster shader's procedural UV-space math.
            Assert.AreEqual(Image.Type.Simple, image.type, "CardBackground.Image.type must stay Simple (a Sliced/Tiled type would fragment the UV span the poster shader depends on).");

            Assert.IsNull(cardBackground.GetComponent<BackgroundGradient>(),
                "CardBackground must no longer carry a BackgroundGradient — the poster material replaces it.");
        }

        [Test]
        public void ArenaSelectScene_ArenaCardThumbnailEntries_CoverEveryShippingArenaWithANonNullSprite()
        {
            var card = FindInScene<ArenaCard>();
            Assert.IsNotNull(card, "scene must contain an ArenaCard.");

            var so = new SerializedObject(card);
            var entriesProp = so.FindProperty("_thumbEntries");
            Assert.IsNotNull(entriesProp, "ArenaCard._thumbEntries not found.");

            var shippingArenas = new[]
            {
                ArenaId.Mall, ArenaId.Ohio, ArenaId.PoolParty, ArenaId.Backrooms, ArenaId.NightMarket, ArenaId.VolcanoValley,
            };

            foreach (var arenaId in shippingArenas)
            {
                Sprite resolved = null;
                for (int i = 0; i < entriesProp.arraySize; i++)
                {
                    var element = entriesProp.GetArrayElementAtIndex(i);
                    if (element.FindPropertyRelative("Id").enumValueIndex == (int)arenaId)
                    {
                        resolved = (Sprite)element.FindPropertyRelative("Sprite").objectReferenceValue;
                        break;
                    }
                }
                Assert.IsNotNull(resolved, $"ArenaCard._thumbEntries has no non-null sprite wired for {arenaId}.");
            }
        }

        [Test]
        public void ArenaSelectScene_ThumbnailImage_HasSettledGeometryAndSitsBetweenCardBackgroundAndText()
        {
            GameObject cardBackground = FindGameObjectInScene("CardBackground");
            GameObject thumbnail = FindGameObjectInScene("ThumbnailImage");
            GameObject nameText = FindGameObjectInScene("NameText");
            Assert.IsNotNull(cardBackground, "ArenaCard must contain CardBackground.");
            Assert.IsNotNull(thumbnail, "ArenaCard must contain ThumbnailImage.");
            Assert.IsNotNull(nameText, "ArenaCard must contain NameText.");

            Assert.AreSame(cardBackground.transform.parent, thumbnail.transform.parent,
                "ThumbnailImage must be a sibling of CardBackground under the card's content root.");
            Assert.AreEqual(cardBackground.transform.GetSiblingIndex() + 1, thumbnail.transform.GetSiblingIndex(),
                "ThumbnailImage must sit immediately after CardBackground in sibling order (renders above the poster background).");
            Assert.Less(thumbnail.transform.GetSiblingIndex(), nameText.transform.GetSiblingIndex(),
                "ThumbnailImage must render below (i.e. sit before in sibling order) the text/lock/button siblings built after it.");

            var rt = (RectTransform)thumbnail.transform;
            Assert.AreEqual(new Vector2(0.5f, 1f), rt.anchorMin);
            Assert.AreEqual(new Vector2(0.5f, 1f), rt.anchorMax);
            Assert.AreEqual(new Vector2(0.5f, 1f), rt.pivot);
            Assert.AreEqual(new Vector2(620f, 620f), rt.sizeDelta);
            Assert.AreEqual(new Vector2(0f, -200f), rt.anchoredPosition);

            var image = thumbnail.GetComponent<Image>();
            Assert.IsNotNull(image, "ThumbnailImage must carry an Image component.");
            Assert.IsTrue(image.preserveAspect, "ThumbnailImage must preserve aspect so per-arena art isn't stretched to the fixed 620x620 region.");
            Assert.IsFalse(image.raycastTarget, "ThumbnailImage must not intercept raycasts — it sits over the card content, not a real button.");
            // Authored disabled with no sprite wired yet: ArenaCard.SetData enables it once a real
            // sprite resolves. Asserting this closes the window where a blank white quad could
            // render for one frame before the first SetData call.
            Assert.IsFalse(image.enabled, "ThumbnailImage must be authored disabled until SetData wires a real sprite.");
        }

        [Test]
        public void ArenaSelectScene_BottomNavBarReferences_AreAllWired()
        {
            var navBar = FindInScene<BottomNavBar>();
            Assert.IsNotNull(navBar, "scene must contain a BottomNavBar.");

            var so = new SerializedObject(navBar);
            Assert.IsNotNull(so.FindProperty("_homeButton").objectReferenceValue, "BottomNavBar._homeButton not wired.");
            Assert.IsNotNull(so.FindProperty("_skinsButton").objectReferenceValue, "BottomNavBar._skinsButton not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsButton").objectReferenceValue, "BottomNavBar._settingsButton not wired.");
            Assert.IsNotNull(so.FindProperty("_homePanel").objectReferenceValue, "BottomNavBar._homePanel not wired.");
            Assert.IsNotNull(so.FindProperty("_skinsPanel").objectReferenceValue, "BottomNavBar._skinsPanel not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsPanel").objectReferenceValue, "BottomNavBar._settingsPanel not wired.");
            Assert.IsNotNull(so.FindProperty("_homeLabel").objectReferenceValue, "BottomNavBar._homeLabel not wired.");
            Assert.IsNotNull(so.FindProperty("_skinsLabel").objectReferenceValue, "BottomNavBar._skinsLabel not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsLabel").objectReferenceValue, "BottomNavBar._settingsLabel not wired.");
        }

        [Test]
        public void ArenaSelectScene_ModeToggleReferences_AreAllWired()
        {
            var modeToggle = FindInScene<ModeToggle>();
            Assert.IsNotNull(modeToggle, "scene must contain a ModeToggle.");

            var so = new SerializedObject(modeToggle);
            Assert.IsNotNull(so.FindProperty("_arcadeButton").objectReferenceValue, "ModeToggle._arcadeButton not wired.");
            Assert.IsNotNull(so.FindProperty("_endlessButton").objectReferenceValue, "ModeToggle._endlessButton not wired.");
            Assert.IsNotNull(so.FindProperty("_arcadePanel").objectReferenceValue, "ModeToggle._arcadePanel not wired.");
            Assert.IsNotNull(so.FindProperty("_endlessPanel").objectReferenceValue, "ModeToggle._endlessPanel not wired.");
        }

        [Test]
        public void ArenaSelectScene_EveryAuthoredButton_HasAnimatedButton()
        {
            foreach (var button in _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
            {
                Assert.IsNotNull(button.GetComponent<AnimatedButton>(),
                    $"Button '{button.name}' must carry an AnimatedButton for shared press/release feedback.");
            }
        }

        [Test]
        public void ArenaSelectScene_AnimatedButtonWiring_HasCorrectOwnerBoundariesPerButton()
        {
            // Play — ArenaCard restyles the card frame, not this Play panel, so AnimatedButton owns
            // its own GlowPanel styling (not owner-styled) and needs it serialized to apply it.
            AssertAnimatedButtonWiring("PlayButton", expectGlowPanel: true, expectOwnerStyled: false);

            // Arrows — plain Image, no GlowPanel to serialize; scale + haptics only.
            AssertAnimatedButtonWiring("PrevButton", expectGlowPanel: false, expectOwnerStyled: false);
            AssertAnimatedButtonWiring("NextButton", expectGlowPanel: false, expectOwnerStyled: false);

            // ModeToggle pills — ModeToggle rewrites each pill's own GlowPanel style, so owner-styled.
            AssertAnimatedButtonWiring("ArcadePill", expectGlowPanel: true, expectOwnerStyled: true);
            AssertAnimatedButtonWiring("EndlessPill", expectGlowPanel: true, expectOwnerStyled: true);

            // BottomNavBar tabs — BottomNavBar rewrites each tab's own GlowPanel style, so owner-styled.
            AssertAnimatedButtonWiring("HomeTab", expectGlowPanel: true, expectOwnerStyled: true);
            AssertAnimatedButtonWiring("SkinsTab", expectGlowPanel: true, expectOwnerStyled: true);
            AssertAnimatedButtonWiring("SettingsTab", expectGlowPanel: true, expectOwnerStyled: true);
        }

        [Test]
        public void ArenaSelectScene_PlayButtonAndArrowsAndNavTabs_MeetMinimumTouchTargetSize()
        {
            // 44px minimum (ThemePalette.MinTouchTargetPx) — same permanent audit
            // convention as MainMenuSceneTests' equivalent test.
            float minSize = ThemePalette.Load().MinTouchTargetPx;

            Canvas.ForceUpdateCanvases();

            foreach (var button in _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
            {
                // The carousel arrow buttons are intentionally smaller decorative nav (80x80, well
                // above minSize already) — no exclusion needed; every Button this scene ships must
                // clear the touch-target floor.
                var rect = ((RectTransform)button.transform).rect;
                Assert.GreaterOrEqual(rect.height, minSize, $"Button '{button.name}' height {rect.height}px is below the {minSize}px touch-target minimum.");
            }
        }

        [Test]
        public void ArenaSelectScene_NoGameObjectHasAMissingScript()
        {
            GameSceneTests.AssertNoMissingScripts(_scene);
        }

        [Test]
        public void ArenaSelectScene_IsRegisteredInBuildSettings()
        {
            bool registered = EditorBuildSettings.scenes.Any(s => s.path == ScenePath && s.enabled);
            Assert.IsTrue(registered, "ArenaSelect.unity must be registered (and enabled) in EditorBuildSettings.");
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

        private T[] FindAllInScene<T>() where T : Component
        {
            return _scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true))
                .ToArray();
        }

        private GameObject FindGameObjectInScene(string name)
        {
            return _scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(transform => transform.name == name)
                ?.gameObject;
        }

        private static void AssertHalfRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, string label)
        {
            Assert.AreEqual(anchorMin, rect.anchorMin, $"{label} anchorMin is wrong.");
            Assert.AreEqual(anchorMax, rect.anchorMax, $"{label} anchorMax is wrong.");
            Assert.AreEqual(Vector2.zero, rect.offsetMin, $"{label} must start at its half-row edge.");
            Assert.AreEqual(Vector2.zero, rect.offsetMax, $"{label} must end at its half-row edge.");
        }

        private static T GetBadgeReference<T>(SerializedObject badge, string propertyName)
            where T : UnityEngine.Object
        {
            T reference = badge.FindProperty(propertyName).objectReferenceValue as T;
            Assert.IsNotNull(reference, $"RankBadge.{propertyName} not wired.");
            return reference;
        }

        private static void AssertNoWrapping(TextMeshProUGUI label, string name)
        {
            Assert.AreEqual(TextWrappingModes.NoWrap, label.textWrappingMode, $"{name} label must not wrap.");
        }

        private void AssertAnimatedButtonWiring(string buttonName, bool expectGlowPanel, bool expectOwnerStyled)
        {
            GameObject go = FindGameObjectInScene(buttonName);
            Assert.IsNotNull(go, $"scene object '{buttonName}' is missing.");

            var animated = go.GetComponent<AnimatedButton>();
            Assert.IsNotNull(animated, $"'{buttonName}' must carry an AnimatedButton.");

            var so = new SerializedObject(animated);
            var glowPanel = so.FindProperty("_glowPanel").objectReferenceValue;
            if (expectGlowPanel)
            {
                Assert.AreSame(go.GetComponent<GlowPanel>(), glowPanel,
                    $"'{buttonName}' AnimatedButton._glowPanel must reference its own GlowPanel.");
            }
            else
            {
                Assert.IsNull(glowPanel,
                    $"'{buttonName}' AnimatedButton._glowPanel must stay null — no GlowPanel on this button.");
            }

            Assert.AreEqual(expectOwnerStyled, so.FindProperty("_ownerStyled").boolValue,
                $"'{buttonName}' AnimatedButton._ownerStyled must be {expectOwnerStyled}.");
        }

        private Rect GetReferenceRect(string objectName)
        {
            GameObject gameObject = FindGameObjectInScene(objectName);
            Assert.IsNotNull(gameObject, $"scene object '{objectName}' is missing.");
            var rectTransform = (RectTransform)gameObject.transform;

            Vector2 anchorMin = Vector2.Scale(ReferenceCanvasSize, rectTransform.anchorMin);
            Vector2 anchorMax = Vector2.Scale(ReferenceCanvasSize, rectTransform.anchorMax);
            Vector2 size = anchorMax - anchorMin + rectTransform.sizeDelta;
            Vector2 pivotPosition = anchorMin + Vector2.Scale(anchorMax - anchorMin, rectTransform.pivot) + rectTransform.anchoredPosition;
            Vector2 min = pivotPosition - Vector2.Scale(size, rectTransform.pivot);
            return new Rect(min, size);
        }
    }
}
