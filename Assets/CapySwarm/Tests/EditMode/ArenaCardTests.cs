namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using CapySwarm.Testing;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using CapySwarm.UI;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using SetUp = NUnit.Framework.SetUpAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    /// <summary>
    /// <see cref="ArenaCard"/>: <see cref="ArenaCard.SetData"/>'s full display
    /// refresh (name/difficulty text, accent-tinted glow frame via <see cref="StyleFactory.ArenaCardForArena"/>,
    /// lock overlay + requirement text, Play interactability) across the unlocked/locked states.
    /// Mirrors BottomNavBarTests/MainMenuControllerTests' AddComponent+SerializedObject-wiring
    /// convention and invokes Awake via reflection because EditMode component creation does not
    /// guarantee deterministic Awake timing. ArenaCard's Awake only wires a click listener, but the
    /// fixture must initialize it explicitly before making assertions.
    /// </summary>
    [TestSuite]
    public class ArenaCardTests
    {
        private const string MallThumbnailPath = "Assets/CapySwarm/Content/Art/UI/ArenaThumbs/arena_mall.png";
        private const string OhioThumbnailPath = "Assets/CapySwarm/Content/Art/UI/ArenaThumbs/arena_ohio.png";
        private const string PosterShaderPath = "Assets/CapySwarm/Content/Art/UI/Shaders/CapyArenaPoster.shader";

        private GameObject _go;

        [SetUp]
        public void SetUp()
        {
            ArenaPosterMaterialCache.ClearForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
            ArenaPosterMaterialCache.ClearForTests();
        }

        private (ArenaCard card, GlowPanel framePanel, Image cardBackground, TextMeshProUGUI nameText,
            TextMeshProUGUI difficultyText, TextMeshProUGUI bestScoreText, GameObject lockOverlay, TextMeshProUGUI lockText,
            Button playButton, Image thumbnailImage) Build(ArenaCard.ArenaThumbEntry[] thumbEntries = null, Shader posterShader = null)
        {
            _go = new GameObject("ArenaCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel));
            var framePanel = _go.GetComponent<GlowPanel>();
            framePanel.ApplyStyle(GlowStyle.None);

            var bgGo = new GameObject("CardBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgGo.transform.SetParent(_go.transform, false);
            var cardBackground = bgGo.GetComponent<Image>();

            var thumbGo = new GameObject("ThumbnailImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            thumbGo.transform.SetParent(_go.transform, false);
            var thumbnailImage = thumbGo.GetComponent<Image>();

            var nameGo = new GameObject("NameText", typeof(RectTransform));
            nameGo.transform.SetParent(_go.transform, false);
            var nameText = nameGo.AddComponent<TextMeshProUGUI>();

            var diffGo = new GameObject("DifficultyText", typeof(RectTransform));
            diffGo.transform.SetParent(_go.transform, false);
            var difficultyText = diffGo.AddComponent<TextMeshProUGUI>();

            var bestGo = new GameObject("BestScoreText", typeof(RectTransform));
            bestGo.transform.SetParent(_go.transform, false);
            var bestScoreText = bestGo.AddComponent<TextMeshProUGUI>();

            var lockGo = new GameObject("LockOverlay", typeof(RectTransform));
            lockGo.transform.SetParent(_go.transform, false);
            var lockTextGo = new GameObject("LockText", typeof(RectTransform));
            lockTextGo.transform.SetParent(lockGo.transform, false);
            var lockText = lockTextGo.AddComponent<TextMeshProUGUI>();

            var buttonGo = new GameObject("PlayButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(_go.transform, false);
            var playButton = buttonGo.GetComponent<Button>();
            playButton.targetGraphic = buttonGo.GetComponent<Image>();

            var card = _go.AddComponent<ArenaCard>();
            var so = new SerializedObject(card);
            so.FindProperty("_framePanel").objectReferenceValue = framePanel;
            so.FindProperty("_cardBackground").objectReferenceValue = cardBackground;
            so.FindProperty("_posterShader").objectReferenceValue = posterShader;
            so.FindProperty("_thumbnailImage").objectReferenceValue = thumbnailImage;
            if (thumbEntries != null)
            {
                var entriesProp = so.FindProperty("_thumbEntries");
                entriesProp.arraySize = thumbEntries.Length;
                for (int i = 0; i < thumbEntries.Length; i++)
                {
                    var element = entriesProp.GetArrayElementAtIndex(i);
                    element.FindPropertyRelative("Id").enumValueIndex = (int)thumbEntries[i].Id;
                    element.FindPropertyRelative("Sprite").objectReferenceValue = thumbEntries[i].Sprite;
                }
            }
            so.FindProperty("_nameText").objectReferenceValue = nameText;
            so.FindProperty("_difficultyText").objectReferenceValue = difficultyText;
            so.FindProperty("_bestScoreText").objectReferenceValue = bestScoreText;
            so.FindProperty("_lockOverlay").objectReferenceValue = lockGo;
            so.FindProperty("_lockText").objectReferenceValue = lockText;
            so.FindProperty("_playButton").objectReferenceValue = playButton;
            so.ApplyModifiedPropertiesWithoutUndo();

            InvokePrivate(card, "Awake");

            return (card, framePanel, cardBackground, nameText, difficultyText, bestScoreText, lockGo, lockText, playButton, thumbnailImage);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            AssertThat(method).IsNotNull();
            method.Invoke(target, null);
        }

        [TestCase]
        public void SetData_Unlocked_ShowsUppercasedNameAndDifficultyAndBestScore_HidesLockOverlay_EnablesPlay()
        {
            var (card, framePanel, _, nameText, difficultyText, bestScoreText, lockOverlay, _, playButton, _) = Build();
            var config = Arenas.BaseArenas[ArenaId.Mall];

            card.SetData(config, isUnlocked: true, lockRequirementText: string.Empty, bestScore: 450, ThemePalette.Load());

            // Configure uppercases the display name (DisplayName.ToUpperInvariant()).
            AssertString(nameText.text).IsEqual(config.DisplayName.ToUpperInvariant());
            AssertString(difficultyText.text).IsEqual(ArenaSelectFlow.GetDifficultyText(config.Difficulty));
            AssertString(bestScoreText.text).IsEqual("BEST: 450");
            AssertBool(lockOverlay.activeSelf).IsFalse();
            AssertBool(playButton.interactable).IsTrue();
            AssertBool(framePanel.CurrentStyle.Equals(StyleFactory.ArenaCardForArena(ArenaId.Mall, locked: false))).IsTrue();
            AssertThat(card.CurrentArenaId).IsEqual(ArenaId.Mall);
        }

        [TestCase]
        public void SetData_Locked_ShowsLockOverlayWithRequirementText_DisablesPlay_UsesLockedStyle_StillShowsBestScore()
        {
            var (card, framePanel, _, _, _, bestScoreText, lockOverlay, lockText, playButton, _) = Build();
            var config = Arenas.BaseArenas[ArenaId.Ohio];

            card.SetData(config, isUnlocked: false, lockRequirementText: "Score 200 in Mall (Battle)", bestScore: 0, ThemePalette.Load());

            AssertBool(lockOverlay.activeSelf).IsTrue();
            AssertString(lockText.text).Contains("Score 200 in Mall");
            AssertBool(playButton.interactable).IsFalse();
            AssertBool(framePanel.CurrentStyle.Equals(StyleFactory.ArenaCardForArena(ArenaId.Ohio, locked: true))).IsTrue();
            AssertString(bestScoreText.text).IsEqual("BEST: 0");
        }

        [TestCase]
        public void SetData_CalledRepeatedly_RefreshesToTheNewArenaEachTime()
        {
            var (card, _, _, nameText, _, bestScoreText, lockOverlay, _, playButton, _) = Build();
            var palette = ThemePalette.Load();

            card.SetData(Arenas.BaseArenas[ArenaId.Mall], isUnlocked: true, lockRequirementText: string.Empty, bestScore: 120, palette);
            AssertString(nameText.text).IsEqual(Arenas.BaseArenas[ArenaId.Mall].DisplayName.ToUpperInvariant());
            AssertString(bestScoreText.text).IsEqual("BEST: 120");
            AssertBool(lockOverlay.activeSelf).IsFalse();
            AssertBool(playButton.interactable).IsTrue();

            card.SetData(Arenas.BaseArenas[ArenaId.VolcanoValley], isUnlocked: false, lockRequirementText: "locked", bestScore: 0, palette);
            AssertString(nameText.text).IsEqual(Arenas.BaseArenas[ArenaId.VolcanoValley].DisplayName.ToUpperInvariant());
            AssertString(bestScoreText.text).IsEqual("BEST: 0");
            AssertBool(lockOverlay.activeSelf).IsTrue();
            AssertBool(playButton.interactable).IsFalse();
        }

        [TestCase]
        public void PlayRequested_FiresWithCurrentArenaId_WhenOnPlayClickedInvokedDirectly()
        {
            // Button.onClick.Invoke() bypasses Selectable.interactable (that gate is enforced by the
            // EventSystem's pointer-click handler, not by the UnityEvent itself) — this test exercises
            // ArenaCard's own click handler directly via reflection to prove the event payload, the
            // same way MainMenuControllerTests isolates handler logic from EventSystem plumbing.
            var (card, _, _, _, _, _, _, _, _, _) = Build();
            var config = Arenas.BaseArenas[ArenaId.PoolParty];
            card.SetData(config, isUnlocked: true, lockRequirementText: string.Empty, bestScore: 0, ThemePalette.Load());

            var fired = new List<ArenaId>();
            card.PlayRequested += id => fired.Add(id);

            InvokePrivate(card, "OnPlayClicked");

            AssertInt(fired.Count).IsEqual(1);
            AssertThat(fired[0]).IsEqual(ArenaId.PoolParty);
        }

        [TestCase]
        public void SetData_NullConfig_IsANoOp_DoesNotThrow()
        {
            var (card, _, _, nameText, _, _, _, _, _, _) = Build();
            nameText.text = "untouched";

            card.SetData(null, isUnlocked: true, lockRequirementText: string.Empty, bestScore: 0, ThemePalette.Load());

            AssertString(nameText.text).IsEqual("untouched");
        }

        [TestCase]
        public void SetData_Unlocked_ThumbnailEntryResolved_ShowsSpriteInWhite()
        {
            var mallSprite = AssetDatabase.LoadAssetAtPath<Sprite>(MallThumbnailPath);
            AssertBool(mallSprite == null).IsFalse();
            var entries = new[] { new ArenaCard.ArenaThumbEntry { Id = ArenaId.Mall, Sprite = mallSprite } };
            var (card, _, _, _, _, _, _, _, _, thumbnailImage) = Build(entries);

            card.SetData(Arenas.BaseArenas[ArenaId.Mall], isUnlocked: true, lockRequirementText: string.Empty, bestScore: 0, ThemePalette.Load());

            AssertBool(thumbnailImage.enabled).IsTrue();
            AssertBool(ReferenceEquals(thumbnailImage.sprite, mallSprite)).IsTrue();
            AssertBool(thumbnailImage.color == Color.white).IsTrue();
        }

        [TestCase]
        public void SetData_Locked_ThumbnailEntryResolved_AppliesDimmingGreyTint()
        {
            var mallSprite = AssetDatabase.LoadAssetAtPath<Sprite>(MallThumbnailPath);
            AssertBool(mallSprite == null).IsFalse();
            var entries = new[] { new ArenaCard.ArenaThumbEntry { Id = ArenaId.Mall, Sprite = mallSprite } };
            var (card, _, _, _, _, _, _, _, _, thumbnailImage) = Build(entries);

            card.SetData(Arenas.BaseArenas[ArenaId.Mall], isUnlocked: false, lockRequirementText: "locked", bestScore: 0, ThemePalette.Load());

            // The lock scrim already dims the card, so the thumbnail itself only needs a dimming
            // grey tint (a uniform RGB multiply — hue-preserving, not desaturation) — identity stays
            // readable, not blacked out.
            AssertBool(thumbnailImage.enabled).IsTrue();
            AssertBool(ReferenceEquals(thumbnailImage.sprite, mallSprite)).IsTrue();
            AssertBool(thumbnailImage.color == new Color(0.55f, 0.55f, 0.55f, 1f)).IsTrue();
        }

        [TestCase]
        public void SetData_NoEntryForArena_DisablesThumbnailImage()
        {
            var ohioSprite = AssetDatabase.LoadAssetAtPath<Sprite>(OhioThumbnailPath);
            AssertBool(ohioSprite == null).IsFalse();
            // Only Ohio is wired — SetData below asks for Mall, which has no entry.
            var entries = new[] { new ArenaCard.ArenaThumbEntry { Id = ArenaId.Ohio, Sprite = ohioSprite } };
            var (card, _, _, _, _, _, _, _, _, thumbnailImage) = Build(entries);
            thumbnailImage.enabled = true; // start enabled so the assertion proves SetData turned it off.

            card.SetData(Arenas.BaseArenas[ArenaId.Mall], isUnlocked: true, lockRequirementText: string.Empty, bestScore: 0, ThemePalette.Load());

            AssertBool(thumbnailImage.enabled).IsFalse();
        }

        [TestCase]
        public void SetData_EntryWithNullSprite_DisablesThumbnailImage()
        {
            var entries = new[] { new ArenaCard.ArenaThumbEntry { Id = ArenaId.Mall, Sprite = null } };
            var (card, _, _, _, _, _, _, _, _, thumbnailImage) = Build(entries);
            thumbnailImage.enabled = true; // start enabled so the assertion proves SetData turned it off.

            card.SetData(Arenas.BaseArenas[ArenaId.Mall], isUnlocked: true, lockRequirementText: string.Empty, bestScore: 0, ThemePalette.Load());

            AssertBool(thumbnailImage.enabled).IsFalse();
        }

        [TestCase]
        public void SetData_PosterShaderWired_AssignsPosterMaterialAndWhiteColor()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(PosterShaderPath);
            AssertBool(shader == null).IsFalse();
            var (card, _, cardBackground, _, _, _, _, _, _, _) = Build(posterShader: shader);

            card.SetData(Arenas.BaseArenas[ArenaId.Mall], isUnlocked: true, lockRequirementText: string.Empty, bestScore: 0, ThemePalette.Load());

            AssertBool(cardBackground.material == null).IsFalse();
            AssertString(cardBackground.material.shader.name).IsEqual("UI/CapyArenaPoster");
            AssertBool(cardBackground.color == Color.white).IsTrue();
        }

        [TestCase]
        public void SetData_NoPosterShaderWired_FallsBackToUnityDefaultMaterialAndDarkSurfaceColor()
        {
            var (card, _, cardBackground, _, _, _, _, _, _, _) = Build(); // posterShader stays unwired

            var palette = ThemePalette.Load();
            card.SetData(Arenas.BaseArenas[ArenaId.Mall], isUnlocked: true, lockRequirementText: string.Empty, bestScore: 0, palette);

            // Graphic.material never returns a literal null — with no custom material assigned it
            // substitutes Unity's built-in default UI material, which is the correct way to prove
            // ArenaCard cleared the poster material rather than leaving a stale one behind.
            AssertBool(ReferenceEquals(cardBackground.material, Graphic.defaultGraphicMaterial)).IsTrue();
            AssertBool(cardBackground.color == palette.DarkSurface).IsTrue();
        }
    }
}
