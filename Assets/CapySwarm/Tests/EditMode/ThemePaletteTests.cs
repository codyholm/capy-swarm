namespace CapySwarm.Tests
{
    using CapySwarm.Testing;
    using CapySwarm.Types;
    using CapySwarm.UI;
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class ThemePaletteTests
    {
        private const float Tol = 0.01f;

        private static ThemePalette NewPalette() => ScriptableObject.CreateInstance<ThemePalette>();

        private static void AssertColorApprox(Color actual, float r, float g, float b, float a)
        {
            AssertFloat(actual.r).IsBetween(r - Tol, r + Tol);
            AssertFloat(actual.g).IsBetween(g - Tol, g + Tol);
            AssertFloat(actual.b).IsBetween(b - Tol, b + Tol);
            AssertFloat(actual.a).IsBetween(a - Tol, a + Tol);
        }

        [TestCase]
        public void ArcadeDarkTokens_MatchMappingDocHex()
        {
            var palette = NewPalette();
            AssertColorApprox(palette.DarkBg, 0.117647f, 0.137255f, 0.164706f, 1f);
            AssertColorApprox(palette.NeonCyan, 0f, 0.831373f, 0.831373f, 1f);
        }

        [TestCase]
        public void SizeScale_MatchesMobileTunedScale()
        {
            var palette = NewPalette();
            AssertFloat(palette.SizeScale.XS).IsEqual(16f);
            AssertFloat(palette.SizeScale.SM).IsEqual(20f);
            AssertFloat(palette.SizeScale.MD).IsEqual(24f);
            AssertFloat(palette.SizeScale.LG).IsEqual(30f);
            AssertFloat(palette.SizeScale.XL).IsEqual(36f);
            AssertFloat(palette.SizeScale.XXL).IsEqual(42f);
        }

        [TestCase]
        public void TouchTargetConstants_MeetAccessibilityMinimum()
        {
            var palette = NewPalette();
            AssertFloat(palette.ButtonContentMarginPx).IsEqual(22f);
            AssertFloat(palette.MinTouchTargetPx).IsEqual(44f);
        }

        [TestCase]
        public void AllGlowStyles_ContainsAllTwentyOneNamedPresets()
        {
            var palette = NewPalette();
            var all = palette.AllGlowStyles();
            // settings_toggle_off is the settings toggle chip's "off" state
            // (SettingsController.cs CreateToggleStyleBox(enabled: false)). The "on" state is its own
            // 21st preset, settings_toggle_on, added when the modal bleed-through fix decoupled the
            // toggle chip from the modal card (the chip used to alias the "modal" preset directly; the
            // modal card is now opaque, so the chip got its own field to stay translucent — see
            // StyleFactory.SettingsToggleOn's and ThemePalette.SettingsToggleOn's docs).
            // skin_button_equipped/skin_button_unaffordable are the skin card's ACTION BUTTON's own
            // background, a separate style layer from skin_equipped/skin_unlocked/skin_purchasable/
            // skin_locked, which style the card's frame (see StyleFactory.SkinButtonStyle's doc).
            AssertInt(all.Count).IsEqual(21);
            AssertBool(all.ContainsKey("modal")).IsTrue();
            AssertBool(all.ContainsKey("btn_normal")).IsTrue();
            AssertBool(all.ContainsKey("arena_card")).IsTrue();
            AssertBool(all.ContainsKey("skin_unlocked")).IsTrue();
            AssertBool(all.ContainsKey("settings_toggle_off")).IsTrue();
            AssertBool(all.ContainsKey("settings_toggle_on")).IsTrue();
            AssertBool(all.ContainsKey("skin_button_equipped")).IsTrue();
            AssertBool(all.ContainsKey("skin_button_unaffordable")).IsTrue();
        }

        [TestCase]
        public void ArenaCardStyle_HasTheLargestGlowInTheTheme()
        {
            var palette = NewPalette();
            foreach (var kvp in palette.AllGlowStyles())
            {
                if (kvp.Key == "arena_card")
                    continue;
                AssertFloat(palette.ArenaCard.GlowSize).IsGreaterEqual(kvp.Value.GlowSize);
            }
        }

        [TestCase]
        public void GetArenaAccent_ReturnsMallCyanPink()
        {
            var palette = NewPalette();
            var accent = palette.GetArenaAccent(ArenaId.Mall);
            AssertColorApprox(accent.Primary, 0f, 0.8f, 0.8f, 1f);
            AssertColorApprox(accent.Secondary, 1f, 0.41f, 0.71f, 1f);
        }

        [TestCase]
        public void GetArenaAccent_UnmappedArenaFallsBackToNeonCyan_NeverThrows()
        {
            var palette = NewPalette();
            var accent = palette.GetArenaAccent(ArenaId.SpriteShowcase);
            AssertColorApprox(accent.Primary, palette.NeonCyan.r, palette.NeonCyan.g, palette.NeonCyan.b, palette.NeonCyan.a);
        }

        [TestCase]
        public void NeonTextRecipe_GoldFillCyanHalo()
        {
            var palette = NewPalette();
            AssertColorApprox(palette.NeonText.FontColor, 1f, 0.84f, 0f, 1f);
            AssertFloat(palette.NeonText.ShadowSize).IsEqual(10f);
            AssertFloat(palette.NeonText.OutlineSize).IsEqual(3f);
        }
    }
}
