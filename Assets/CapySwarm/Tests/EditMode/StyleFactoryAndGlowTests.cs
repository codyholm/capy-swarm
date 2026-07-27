namespace CapySwarm.Tests
{
    using CapySwarm.Testing;
    using CapySwarm.Types;
    using CapySwarm.UI;
    using UnityEngine;
    using UnityEngine.UI;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using SetUp = NUnit.Framework.SetUpAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    // StyleFactory/GlowStyle/GlowMaterialCache — the runtime-tinted state-style layer (per-arena
    // accent, button interaction state, skin card state). All pure-data/logic, EditMode-testable
    // without any scene.
    //
    // NOTE: StyleFactory reads its base recipes off ThemePalette.Load() (Resources.Load), so these
    // tests assume Assets/CapySwarm/Content/Resources/Theme/ThemePalette.asset already exists with its GlowStyle fields
    // at their untouched C# field-initializer defaults (ThemePaletteGenerator only wires font/sprite
    // asset REFERENCES, never the color/glow token values — see its class doc) — same "generated
    // asset must exist before the test that reads it" convention ArtCatalogBuilder/
    // SkinImportAndCatalogTests already use.
    [TestSuite]
    public class StyleFactoryAndGlowTests
    {
        [SetUp]
        public void SetUp()
        {
            GlowMaterialCache.ClearForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GlowMaterialCache.ClearForTests();
        }

        private static ThemePalette DefaultPalette() => ScriptableObject.CreateInstance<ThemePalette>();

        [TestCase]
        public void ButtonStyle_DispatchesToCorrectInteractionState()
        {
            var defaults = DefaultPalette();

            AssertBool(StyleFactory.ButtonStyle(ButtonVisualState.Normal).Equals(defaults.BtnNormal)).IsTrue();
            AssertBool(StyleFactory.ButtonStyle(ButtonVisualState.Hover).Equals(defaults.BtnHover)).IsTrue();
            AssertBool(StyleFactory.ButtonStyle(ButtonVisualState.Pressed).Equals(defaults.BtnPressed)).IsTrue();
            AssertBool(StyleFactory.ButtonStyle(ButtonVisualState.Disabled).Equals(defaults.BtnDisabled)).IsTrue();
        }

        // Four-state model, matching SkinsShopController.CreateSkinCardStyleBox's live
        // `isEquipped > skin.Unlocked > canAfford > else` branch order exactly (a 3-state model
        // wrongly collapses Unlocked into Purchasable).
        [TestCase]
        public void GetSkinVisualState_EquippedBeatsEverything()
        {
            AssertBool(StyleFactory.GetSkinVisualState(isEquipped: true, isUnlocked: true, canAfford: true) == StyleFactory.SkinVisualState.Equipped).IsTrue();
            AssertBool(StyleFactory.GetSkinVisualState(isEquipped: true, isUnlocked: false, canAfford: false) == StyleFactory.SkinVisualState.Equipped).IsTrue();
        }

        [TestCase]
        public void GetSkinVisualState_OwnedNotEquippedIsUnlocked()
        {
            AssertBool(StyleFactory.GetSkinVisualState(isEquipped: false, isUnlocked: true, canAfford: false) == StyleFactory.SkinVisualState.Unlocked).IsTrue();
            // Unlocked (already owned) beats canAfford — owning it already makes "can afford" moot.
            AssertBool(StyleFactory.GetSkinVisualState(isEquipped: false, isUnlocked: true, canAfford: true) == StyleFactory.SkinVisualState.Unlocked).IsTrue();
        }

        [TestCase]
        public void GetSkinVisualState_NotOwnedButAffordableIsPurchasable()
        {
            AssertBool(StyleFactory.GetSkinVisualState(isEquipped: false, isUnlocked: false, canAfford: true) == StyleFactory.SkinVisualState.Purchasable).IsTrue();
        }

        [TestCase]
        public void GetSkinVisualState_NeitherUnlockedNorAffordableIsLocked()
        {
            AssertBool(StyleFactory.GetSkinVisualState(false, false, false) == StyleFactory.SkinVisualState.Locked).IsTrue();
        }

        [TestCase]
        public void SkinStyle_DispatchesAllFourStatesToDistinctPalettePresets()
        {
            var defaults = DefaultPalette();
            AssertBool(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Equipped).Equals(defaults.SkinEquipped)).IsTrue();
            AssertBool(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Unlocked).Equals(defaults.SkinUnlocked)).IsTrue();
            AssertBool(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Purchasable).Equals(defaults.SkinPurchasable)).IsTrue();
            AssertBool(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Locked).Equals(defaults.SkinLocked)).IsTrue();
        }

        [TestCase]
        public void GlowStyle_WithAccent_OnlyChangesBorderAndGlowColor()
        {
            var original = new GlowStyle
            {
                Fill = Color.blue,
                BorderColor = Color.red,
                BorderWidth = 4f,
                CornerRadius = 10f,
                GlowColor = Color.green,
                GlowSize = 5f,
                GlowOffset = new Vector2(1f, 2f),
            };

            var retinted = original.WithAccent(Color.yellow, Color.cyan);

            AssertBool(retinted.Fill == original.Fill).IsTrue();
            AssertBool(retinted.BorderWidth == original.BorderWidth).IsTrue();
            AssertBool(retinted.CornerRadius == original.CornerRadius).IsTrue();
            AssertBool(retinted.BorderColor == Color.yellow).IsTrue();
            AssertBool(retinted.GlowColor == Color.cyan).IsTrue();
        }

        [TestCase]
        public void GlowStyle_EqualityIsValueBased()
        {
            var a = new GlowStyle { Fill = Color.white, BorderColor = Color.black, BorderWidth = 1f, CornerRadius = 2f, GlowColor = Color.gray, GlowSize = 3f, GlowOffset = Vector2.one };
            var b = a;
            AssertBool(a.Equals(b)).IsTrue();
            AssertInt(a.GetHashCode()).IsEqual(b.GetHashCode());

            b.GlowSize = 99f;
            AssertBool(a.Equals(b)).IsFalse();
        }

        [TestCase]
        public void ArenaCardForArena_Locked_UsesLockedRecipeRegardlessOfArena()
        {
            var defaults = DefaultPalette();
            var style = StyleFactory.ArenaCardForArena(ArenaId.Ohio, locked: true);
            AssertBool(style.Equals(defaults.ArenaCardLocked)).IsTrue();
        }

        [TestCase]
        public void ArenaCardForArena_Unlocked_TintsBorderAndGlowWithArenaAccent()
        {
            var defaults = DefaultPalette();
            var mallAccent = defaults.GetArenaAccent(ArenaId.Mall);

            var style = StyleFactory.ArenaCardForArena(ArenaId.Mall, locked: false);

            // RGB matches the arena's accent; alpha is ArenaCard.cs's own live 0.60/0.22 constants,
            // not the accent table's own alpha (which is opaque, 1.0).
            AssertFloat(style.BorderColor.r).IsEqual(mallAccent.Primary.r);
            AssertFloat(style.BorderColor.g).IsEqual(mallAccent.Primary.g);
            AssertFloat(style.BorderColor.b).IsEqual(mallAccent.Primary.b);
            AssertFloat(style.BorderColor.a).IsEqual(0.60f);
            AssertFloat(style.GlowColor.a).IsEqual(0.22f);
            // Fill/corner radius/border width are unchanged from the shared arena_card recipe — only
            // the accent (border/glow color) is retinted per-arena, read straight from the accent
            // table.
            AssertBool(style.Fill == defaults.ArenaCard.Fill).IsTrue();
            AssertFloat(style.CornerRadius).IsEqual(defaults.ArenaCard.CornerRadius);
        }

        [TestCase]
        public void GlowMaterialCache_SharesOneMaterialPerDistinctStyle()
        {
            var styleA = new GlowStyle { Fill = Color.white, BorderColor = Color.black, BorderWidth = 1f, CornerRadius = 2f, GlowColor = Color.gray, GlowSize = 3f, GlowOffset = Vector2.one };
            var styleB = styleA; // identical value
            var styleC = styleA;
            styleC.GlowSize = 10f; // distinct value

            var matA = GlowMaterialCache.GetMaterial(styleA);
            var matB = GlowMaterialCache.GetMaterial(styleB);
            var matC = GlowMaterialCache.GetMaterial(styleC);

            AssertBool(ReferenceEquals(matA, matB)).IsTrue();
            AssertBool(ReferenceEquals(matA, matC)).IsFalse();
            AssertInt(GlowMaterialCache.CachedMaterialCount).IsEqual(2);
        }

        // GlowMaterialCache has no eviction policy (by design for the ~17 static
        // palette presets), so a per-frame-changing style fed through ApplyStyle (the static path)
        // would leak one Material per unique value forever. GlowPanel.ApplyStyleAnimated is the fix —
        // this test is the "repeated animated applies don't grow the cache" regression net.
        [TestCase]
        public void ApplyStyleAnimated_RepeatedDifferentValues_NeverTouchesTheSharedCache()
        {
            int baselineCount = GlowMaterialCache.CachedMaterialCount;

            var go = new GameObject("AnimatedGlowPanelTest", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel));
            try
            {
                var panel = go.GetComponent<GlowPanel>();
                var baseStyle = new GlowStyle { Fill = Color.white, BorderColor = Color.black, BorderWidth = 1f, CornerRadius = 2f, GlowColor = Color.gray, GlowSize = 3f, GlowOffset = Vector2.one };

                // Simulate ~50 frames of a Lerp'd/HSV'd in-flight animation — every call passes a
                // DIFFERENT GlowStyle value (mirroring a pulse/border-glow/rainbow-border animation),
                // which is exactly the shape that would blow up GlowMaterialCache if routed through
                // ApplyStyle instead.
                for (int i = 0; i < 50; i++)
                {
                    var frame = baseStyle;
                    frame.GlowColor = Color.Lerp(Color.gray, Color.cyan, i / 49f);
                    panel.ApplyStyleAnimated(frame);
                }

                AssertInt(GlowMaterialCache.CachedMaterialCount).IsEqual(baselineCount);

                // In-place mutation, not a fresh Material per call: the Image's material reference
                // should be the SAME object across every animated frame.
                var image = go.GetComponent<Image>();
                var materialAfterLoop = image.material;
                panel.ApplyStyleAnimated(baseStyle);
                AssertBool(ReferenceEquals(image.material, materialAfterLoop)).IsTrue();

                // Settling back onto a static style via ApplyStyle uses the shared cache as normal —
                // this is the ONE call in the whole test expected to (maybe) grow the cache by exactly
                // the one distinct value it wasn't already holding.
                panel.ApplyStyle(baseStyle);
                AssertBool(GlowMaterialCache.CachedMaterialCount >= baselineCount).IsTrue();
            }
            finally
            {
                Object.DestroyImmediate(go); // exercises GlowPanel.OnDestroy's animated-material cleanup.
            }
        }
    }
}
