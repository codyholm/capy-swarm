namespace CapySwarm.Tests
{
    using CapySwarm.Testing;
    using CapySwarm.Types;
    using CapySwarm.UI;
    using UnityEditor;
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using SetUp = NUnit.Framework.SetUpAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    /// <summary>
    /// <see cref="ArenaPosterMaterialCache"/>: reuse behavior (same instance
    /// for a repeated (arena, locked) key, distinct instances across arenas and lock states) and the
    /// exact per-arena parameterization (hardcoded gradient table, locked darkening, ThemePalette
    /// accent source, scalar overrides). Mirrors StyleFactoryAndGlowTests' GlowMaterialCache coverage
    /// conventions, including the same ClearForTests SetUp/TearDown discipline (the cache is static
    /// and shared across the whole EditMode domain).
    /// </summary>
    [TestSuite]
    public class ArenaPosterMaterialCacheTests
    {
        private const string PosterShaderPath = "Assets/CapySwarm/Content/Art/UI/Shaders/CapyArenaPoster.shader";
        private const string OtherShaderPath = "Assets/CapySwarm/Content/Art/UI/Shaders/CapyGlowRect.shader";

        private Shader _shader;

        [SetUp]
        public void SetUp()
        {
            ArenaPosterMaterialCache.ClearForTests();
            _shader = AssetDatabase.LoadAssetAtPath<Shader>(PosterShaderPath);
            AssertBool(_shader == null).IsFalse();
        }

        [TearDown]
        public void TearDown()
        {
            ArenaPosterMaterialCache.ClearForTests();
        }

        private static ThemePalette DefaultPalette() => ScriptableObject.CreateInstance<ThemePalette>();

        [TestCase]
        public void Get_RepeatedSameKey_ReturnsTheSameInstance()
        {
            var palette = DefaultPalette();

            var first = ArenaPosterMaterialCache.Get(_shader, ArenaId.Mall, locked: false, palette);
            var second = ArenaPosterMaterialCache.Get(_shader, ArenaId.Mall, locked: false, palette);

            AssertBool(ReferenceEquals(first, second)).IsTrue();
        }

        [TestCase]
        public void Get_DifferentArenas_ReturnsDistinctInstances()
        {
            var palette = DefaultPalette();

            var mall = ArenaPosterMaterialCache.Get(_shader, ArenaId.Mall, locked: false, palette);
            var ohio = ArenaPosterMaterialCache.Get(_shader, ArenaId.Ohio, locked: false, palette);

            AssertBool(ReferenceEquals(mall, ohio)).IsFalse();
        }

        [TestCase]
        public void Get_LockedVsUnlocked_ReturnsDistinctInstancesForTheSameArena()
        {
            var palette = DefaultPalette();

            var unlocked = ArenaPosterMaterialCache.Get(_shader, ArenaId.Mall, locked: false, palette);
            var locked = ArenaPosterMaterialCache.Get(_shader, ArenaId.Mall, locked: true, palette);

            AssertBool(ReferenceEquals(unlocked, locked)).IsFalse();
        }

        [TestCase]
        public void Get_NullShaderOrNullPalette_ReturnsNull()
        {
            var palette = DefaultPalette();

            AssertBool(ArenaPosterMaterialCache.Get(null, ArenaId.Mall, locked: false, palette) == null).IsTrue();
            AssertBool(ArenaPosterMaterialCache.Get(_shader, ArenaId.Mall, locked: false, null) == null).IsTrue();
        }

        [TestCase]
        public void Get_DifferentShaderOrPalette_RebuildsTheCacheInsteadOfServingStaleMaterials()
        {
            var paletteA = DefaultPalette();
            var materialA = ArenaPosterMaterialCache.Get(_shader, ArenaId.Mall, locked: false, paletteA);
            AssertBool(materialA == null).IsFalse();

            // Same key, a DIFFERENT palette instance with a deliberately distinct Mall accent — if the
            // cache wrongly kept serving materialA, this color would still read paletteA's default
            // accent instead of magenta, and the assertion below would catch it.
            var paletteB = DefaultPalette();
            paletteB.ArenaAccents = new[]
            {
                new ThemePalette.ArenaAccent { Arena = ArenaId.Mall, Primary = Color.magenta, Secondary = Color.magenta },
            };
            var materialAfterPaletteSwap = ArenaPosterMaterialCache.Get(_shader, ArenaId.Mall, locked: false, paletteB);

            AssertBool(ReferenceEquals(materialA, materialAfterPaletteSwap)).IsFalse();
            AssertBool(materialAfterPaletteSwap.GetColor("_ColorAccent") == paletteB.GetArenaAccent(ArenaId.Mall).Primary).IsTrue();

            // Swap the shader too, keeping the same key and palette — the returned material must
            // carry the NEW shader, not the poster shader from the earlier calls.
            var otherShader = AssetDatabase.LoadAssetAtPath<Shader>(OtherShaderPath);
            AssertBool(otherShader == null).IsFalse();
            var materialAfterShaderSwap = ArenaPosterMaterialCache.Get(otherShader, ArenaId.Mall, locked: false, paletteB);

            AssertBool(ReferenceEquals(materialAfterShaderSwap.shader, otherShader)).IsTrue();
        }

        // One independently-authored expected value per shipping arena — deliberately duplicated
        // rather than read from ArenaPosterMaterialCache itself, so a swapped or typoed row in either
        // table fails this test instead of both tables silently agreeing with each other.
        private static (Color Top, Color Bottom) ExpectedGradient(ArenaId arenaId)
        {
            switch (arenaId)
            {
                case ArenaId.Mall: return (new Color(0.07f, 0.55f, 0.60f, 1f), new Color(0.07f, 0.12f, 0.14f, 1f));
                case ArenaId.Ohio: return (new Color(0.92f, 0.46f, 0.14f, 1f), new Color(0.14f, 0.10f, 0.09f, 1f));
                case ArenaId.PoolParty: return (new Color(0.10f, 0.48f, 0.92f, 1f), new Color(0.07f, 0.10f, 0.16f, 1f));
                case ArenaId.Backrooms: return (new Color(0.70f, 0.72f, 0.22f, 1f), new Color(0.10f, 0.10f, 0.07f, 1f));
                case ArenaId.NightMarket: return (new Color(0.55f, 0.18f, 0.85f, 1f), new Color(0.10f, 0.06f, 0.16f, 1f));
                case ArenaId.VolcanoValley: return (new Color(0.96f, 0.26f, 0.12f, 1f), new Color(0.12f, 0.06f, 0.05f, 1f));
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(arenaId), arenaId, "no expected gradient mapped for this test's shipping-arena set.");
            }
        }

        [TestCase(ArenaId.Mall)]
        [TestCase(ArenaId.Ohio)]
        [TestCase(ArenaId.PoolParty)]
        [TestCase(ArenaId.Backrooms)]
        [TestCase(ArenaId.NightMarket)]
        [TestCase(ArenaId.VolcanoValley)]
        public void Get_Unlocked_CarriesTheMappedGradientAndAccentAndUnlockedScalars(ArenaId arenaId)
        {
            var palette = DefaultPalette();
            (Color top, Color bottom) = ExpectedGradient(arenaId);

            var material = ArenaPosterMaterialCache.Get(_shader, arenaId, locked: false, palette);

            AssertBool(material.GetColor("_ColorTop") == top).IsTrue();
            AssertBool(material.GetColor("_ColorBottom") == bottom).IsTrue();
            AssertBool(material.GetColor("_ColorAccent") == palette.GetArenaAccent(arenaId).Primary).IsTrue();
            AssertFloat(material.GetFloat("_DotStrength")).IsEqual(0.12f);
            AssertFloat(material.GetFloat("_VignetteStrength")).IsEqual(0.22f);
            AssertFloat(material.GetFloat("_NoiseStrength")).IsEqual(0.035f);
        }

        [TestCase(ArenaId.Mall)]
        [TestCase(ArenaId.Ohio)]
        [TestCase(ArenaId.PoolParty)]
        [TestCase(ArenaId.Backrooms)]
        [TestCase(ArenaId.NightMarket)]
        [TestCase(ArenaId.VolcanoValley)]
        public void Get_Locked_DarkensTheGradient_KeepsAccentUnchanged_UsesLockedScalars(ArenaId arenaId)
        {
            var palette = DefaultPalette();
            (Color top, Color bottom) = ExpectedGradient(arenaId);
            Color expectedTop = Color.Lerp(top, new Color(0.13f, 0.14f, 0.16f, 1f), 0.70f);
            Color expectedBottom = Color.Lerp(bottom, new Color(0.08f, 0.09f, 0.10f, 1f), 0.70f);

            var material = ArenaPosterMaterialCache.Get(_shader, arenaId, locked: true, palette);

            AssertBool(material.GetColor("_ColorTop") == expectedTop).IsTrue();
            AssertBool(material.GetColor("_ColorBottom") == expectedBottom).IsTrue();
            // Darkening only touches the gradient — the accent color carries through unchanged.
            AssertBool(material.GetColor("_ColorAccent") == palette.GetArenaAccent(arenaId).Primary).IsTrue();
            AssertFloat(material.GetFloat("_DotStrength")).IsEqual(0.06f);
            AssertFloat(material.GetFloat("_VignetteStrength")).IsEqual(0.30f);
            AssertFloat(material.GetFloat("_NoiseStrength")).IsEqual(0.02f);
        }

        [TestCase]
        public void Get_UnmappedArena_FallsBackToTheDefaultGradient_NeverThrows()
        {
            var palette = DefaultPalette();

            var material = ArenaPosterMaterialCache.Get(_shader, ArenaId.SpriteShowcase, locked: false, palette);

            AssertBool(material == null).IsFalse();
            AssertBool(material.GetColor("_ColorTop") == new Color(0.20f, 0.25f, 0.30f, 1f)).IsTrue();
            AssertBool(material.GetColor("_ColorBottom") == new Color(0.05f, 0.06f, 0.07f, 1f)).IsTrue();
        }
    }
}
