namespace CapySwarm.Tests
{
    using System.Linq;
    using CapySwarm.Editor.Import;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using CapySwarm.UI;
    using NUnit.Framework;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;

    [TestFixture]
    public sealed class RankBadgeTests
    {
        private GameObject _root;
        private RankBadge _badge;
        private Image _glow;
        private Image _outerHex;
        private Image _innerFace;
        private TextMeshProUGUI _tierNumeral;
        private TextMeshProUGUI _rankName;
        private Image _progressTrack;
        private Image _progressFill;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("RankBadge", typeof(RectTransform));
            _badge = _root.AddComponent<RankBadge>();
            _glow = CreateImage("Glow");
            _outerHex = CreateImage("OuterHex");
            _innerFace = CreateImage("InnerFace");
            _tierNumeral = CreateText("TierNumeral");
            _rankName = CreateText("RankName");
            _progressTrack = CreateImage("ProgressTrack");
            _progressFill = CreateImage("ProgressFill");

            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;
            _progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;

            var serialized = new SerializedObject(_badge);
            serialized.FindProperty("_glow").objectReferenceValue = _glow;
            serialized.FindProperty("_outerHex").objectReferenceValue = _outerHex;
            serialized.FindProperty("_innerFace").objectReferenceValue = _innerFace;
            serialized.FindProperty("_tierNumeral").objectReferenceValue = _tierNumeral;
            serialized.FindProperty("_rankName").objectReferenceValue = _rankName;
            serialized.FindProperty("_progressTrack").objectReferenceValue = _progressTrack;
            serialized.FindProperty("_progressFill").objectReferenceValue = _progressFill;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        [Test]
        public void SetRank_Bronze_ProjectsEmptyTierStartState()
        {
            RankProgress progress = RankHelper.GetProgress(0);

            _badge.SetRank(progress);

            Assert.IsTrue(_root.activeSelf);
            Assert.AreEqual("I", _tierNumeral.text);
            Assert.AreEqual("BRONZE CAPY", _rankName.text);
            Assert.AreEqual(0f, _progressFill.fillAmount);
            AssertTierTint(progress.Tier.GetColor());
        }

        [Test]
        public void SetRank_MythicMidpoint_ProjectsHalfProgressTowardCelestial()
        {
            RankProgress progress = RankHelper.GetProgress(2900);

            _badge.SetRank(progress);

            Assert.AreEqual("IX", _tierNumeral.text);
            Assert.AreEqual("MYTHIC CAPY", _rankName.text);
            Assert.AreEqual(0.5f, _progressFill.fillAmount, 0.0001f);
            AssertTierTint(progress.Tier.GetColor());
        }

        [Test]
        public void SetRank_Celestial_ProjectsFullTerminalState()
        {
            RankProgress progress = RankHelper.GetProgress(3200);

            _badge.SetRank(progress);

            Assert.AreEqual("X", _tierNumeral.text);
            Assert.AreEqual("CELESTIAL CAPY", _rankName.text);
            Assert.AreEqual(1f, _progressFill.fillAmount);
            AssertTierTint(progress.Tier.GetColor());
        }

        [Test]
        public void SetRank_MapsEveryTierToExplicitRomanNumeral()
        {
            string[] expectedNumerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

            for (int i = 0; i < expectedNumerals.Length; i++)
            {
                var rank = (PlayerRank)i;
                _badge.SetRank(RankHelper.GetProgress(RankHelper.RankTiers[rank].MinScore));
                Assert.AreEqual(expectedNumerals[i], _tierNumeral.text, rank.ToString());
            }
        }

        [Test]
        public void RankBadge_HasNoRemainingPointsSerializedFieldOrChild()
        {
            var serialized = new SerializedObject(_badge);

            Assert.IsNull(serialized.FindProperty("_remainingPoints"));
            Assert.IsNull(_root.transform.Find("RemainingPoints"));
        }

        [Test]
        public void SetRank_MissingTier_HidesWithoutThrowing_AndLaterValidRankRecovers()
        {
            Assert.DoesNotThrow(() => _badge.SetRank(default));
            Assert.IsFalse(_root.activeSelf);

            var missingTier = new RankProgress(null, 10, 20, 0.5f);
            Assert.DoesNotThrow(() => _badge.SetRank(missingTier));
            Assert.IsFalse(_root.activeSelf);

            _badge.SetRank(RankHelper.GetProgress(2900));
            Assert.IsTrue(_root.activeSelf);
            Assert.AreEqual("MYTHIC CAPY", _rankName.text);
        }

        [Test]
        public void SetRank_RepeatedCallsReplaceAllTierDependentState()
        {
            _badge.SetRank(RankHelper.GetProgress(0));
            _badge.SetRank(RankHelper.GetProgress(3200));

            Assert.AreEqual("X", _tierNumeral.text);
            Assert.AreEqual("CELESTIAL CAPY", _rankName.text);
            Assert.AreEqual(1f, _progressFill.fillAmount);

            RankProgress mythic = RankHelper.GetProgress(2900);
            _badge.SetRank(mythic);
            Assert.AreEqual("IX", _tierNumeral.text);
            Assert.AreEqual("MYTHIC CAPY", _rankName.text);
            Assert.AreEqual(0.5f, _progressFill.fillAmount, 0.0001f);
            AssertColor(mythic.Tier.GetColor(), _outerHex.color);
        }

        [Test]
        public void TickGlow_EnabledAnimation_TraversesThreeSecondCycleWithoutChangingInformation()
        {
            _badge.SetRank(RankHelper.GetProgress(2900));
            Color outerBefore = _outerHex.color;
            string numeralBefore = _tierNumeral.text;
            string nameBefore = _rankName.text;
            float fillBefore = _progressFill.fillAmount;

            _badge.TickGlow(0.75f, animate: true);

            Assert.AreEqual(RankBadge.MaximumGlowAlpha, _glow.color.a, 0.0001f);

            _badge.TickGlow(1.5f, animate: true);
            Assert.AreEqual(RankBadge.MinimumGlowAlpha, _glow.color.a, 0.0001f);

            _badge.TickGlow(0.75f, animate: true);
            Assert.AreEqual(RankBadge.RestingGlowAlpha, _glow.color.a, 0.0001f);
            AssertColor(outerBefore, _outerHex.color);
            Assert.AreEqual(numeralBefore, _tierNumeral.text);
            Assert.AreEqual(nameBefore, _rankName.text);
            Assert.AreEqual(fillBefore, _progressFill.fillAmount);
        }

        [Test]
        public void TickGlow_ReducedMotion_HoldsRestingAlphaWithoutAdvancingPhaseOrInformation()
        {
            _badge.SetRank(RankHelper.GetProgress(2900));
            _badge.TickGlow(0.75f, animate: true);
            string numeralBefore = _tierNumeral.text;
            string nameBefore = _rankName.text;
            float fillBefore = _progressFill.fillAmount;

            _badge.TickGlow(100f, animate: false);

            Assert.AreEqual(RankBadge.RestingGlowAlpha, _glow.color.a, 0.0001f);
            Assert.AreEqual(numeralBefore, _tierNumeral.text);
            Assert.AreEqual(nameBefore, _rankName.text);
            Assert.AreEqual(fillBefore, _progressFill.fillAmount);

            _badge.TickGlow(0f, animate: true);
            Assert.AreEqual(RankBadge.MaximumGlowAlpha, _glow.color.a, 0.0001f,
                "Reduced Motion must not advance the saved glow phase.");
        }

        [Test]
        public void GeneratedAtlas_HasExactDimensionsSlicesAndImporterSettings()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(RankBadgeSpriteGenerator.AtlasPath);
            Assert.IsNotNull(atlas, $"Generate {RankBadgeSpriteGenerator.AtlasPath} before running EditMode tests.");
            Assert.AreEqual(512, atlas.width);
            Assert.AreEqual(256, atlas.height);

            string[] spriteNames = AssetDatabase.LoadAllAssetsAtPath(RankBadgeSpriteGenerator.AtlasPath)
                .OfType<Sprite>()
                .Select(sprite => sprite.name)
                .OrderBy(name => name)
                .ToArray();
            CollectionAssert.AreEqual(
                new[] { RankBadgeSpriteGenerator.GlowSpriteName, RankBadgeSpriteGenerator.SolidSpriteName },
                spriteNames);

            var importer = AssetImporter.GetAtPath(RankBadgeSpriteGenerator.AtlasPath) as TextureImporter;
            Assert.IsNotNull(importer);
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
            Assert.AreEqual(SpriteImportMode.Multiple, importer.spriteImportMode);
            Assert.AreEqual(FilterMode.Bilinear, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.IsTrue(importer.alphaIsTransparency);
            Assert.AreEqual(100f, importer.spritePixelsPerUnit);
        }

        private Image CreateImage(string name)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.transform.SetParent(_root.transform, false);
            return child.GetComponent<Image>();
        }

        private TextMeshProUGUI CreateText(string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(_root.transform, false);
            return child.AddComponent<TextMeshProUGUI>();
        }

        private void AssertTierTint(Color expected)
        {
            AssertColor(expected, _outerHex.color);
            AssertColor(expected, _progressFill.color);
            AssertColor(expected, _rankName.color);
            AssertColor(new Color(expected.r, expected.g, expected.b, RankBadge.RestingGlowAlpha), _glow.color);
            AssertColor(new Color(expected.r, expected.g, expected.b, 0.25f), _progressTrack.color);
            AssertColor(Color.white, _tierNumeral.color);
        }

        private static void AssertColor(Color expected, Color actual)
        {
            Assert.AreEqual(expected.r, actual.r, 0.0001f, "red");
            Assert.AreEqual(expected.g, actual.g, 0.0001f, "green");
            Assert.AreEqual(expected.b, actual.b, 0.0001f, "blue");
            Assert.AreEqual(expected.a, actual.a, 0.0001f, "alpha");
        }
    }
}
