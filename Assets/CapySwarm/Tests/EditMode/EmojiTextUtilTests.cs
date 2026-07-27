namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using CapySwarm.Testing;
    using CapySwarm.UI;
    using TMPro;
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    // The emoji glyph problem. LiberationSans SDF (and KenneyFuture/Nunito, none of which ship emoji
    // outlines either) has no emoji glyphs; TMP renders tofu and logs missing-glyph warnings for any
    // raw emoji character. The fix is icon Images (sprite assets), never a TMP emoji fallback font:
    // EmojiIconAtlas (data) + EmojiTextUtil (runtime substitution) + EmojiSpriteAssetGenerator (the
    // TMP_SpriteAsset build). These tests are the bar for that — render one emoji-bearing string
    // without missing-glyph warnings.
    [TestSuite]
    public class EmojiTextUtilTests
    {
        [TestCase]
        public void Sanitize_ReplacesKnownEmoji_WithSpriteTag()
        {
            string result = EmojiTextUtil.Sanitize("👑 Royal Crown");
            AssertString(result).IsEqual("<sprite name=\"emoji_crown\"> Royal Crown");
        }

        [TestCase]
        public void Sanitize_HandlesMultiCodepointEmojiWithVariationSelector()
        {
            // "🛡️" is U+1F6E1 + U+FE0F (Variation Selector-16) — a two-codepoint sequence, not a
            // single Unicode scalar. Exact-string lookup (not char-by-char) must still match it whole.
            string result = EmojiTextUtil.Sanitize("🛡️ Full Recovery");
            AssertString(result).IsEqual("<sprite name=\"emoji_shield\"> Full Recovery");
        }

        [TestCase]
        public void Sanitize_HandlesTutorialParityGlyphs_IncludingBmpDingbatVariationSelectorSequences()
        {
            // Parity-restoration additions (2026-07-10): 🕹️/⚠️ are also two-codepoint sequences (base
            // + U+FE0F), same class of risk as 🛡️ above — and ⚠️'s base (U+26A0) sits in the same BMP
            // dingbat range EmojiTextUtil's defensive strip deliberately leaves alone (see
            // Sanitize_DifficultyStars_SurviveUntouched), so this also proves the catalogued
            // substitution still fires correctly for a BMP-range glyph before that strip ever runs.
            AssertString(EmojiTextUtil.Sanitize("🕹️ Movement")).IsEqual("<sprite name=\"emoji_joystick\"> Movement");
            AssertString(EmojiTextUtil.Sanitize("Watch out for obstacles ⚠️")).IsEqual("Watch out for obstacles <sprite name=\"emoji_warning\">");
        }

        [TestCase]
        public void Sanitize_ReplacesEveryCatalogueEntry_LeavesNoRawEmojiBehind()
        {
            foreach (var entry in EmojiIconAtlas.Entries)
            {
                string result = EmojiTextUtil.Sanitize($"{entry.Emoji} sample");
                AssertBool(result.Contains(entry.Emoji)).IsFalse();
                AssertString(result).Contains($"<sprite name=\"{entry.SpriteName}\">");
            }
        }

        [TestCase]
        public void Sanitize_StripsUnknownEmoji_RatherThanLeavingItForTheBaseFont()
        {
            // 🏆 (trophy) is deliberately NOT in EmojiIconAtlas — proves the defensive fallback strips
            // an un-catalogued emoji instead of handing it to TMP (which would tofu/warn on it).
            string result = EmojiTextUtil.Sanitize("🏆 Winner");
            AssertBool(result.Contains("🏆")).IsFalse();
            AssertString(result.Trim()).IsEqual("Winner");
        }

        [TestCase]
        public void Sanitize_PlainTextWithNoEmoji_IsUnchanged()
        {
            string result = EmojiTextUtil.Sanitize("Legendary");
            AssertString(result).IsEqual("Legendary");
        }

        [TestCase]
        public void Sanitize_DifficultyStars_SurviveUntouched()
        {
            // ★ (U+2605) / ☆ (U+2606) are ordinary BMP symbol glyphs this codebase
            // uses for difficulty ratings, not emoji — they must NOT be caught by the defensive
            // unknown-emoji strip (see EmojiTextUtil.IsUnknownEmojiElement's doc for why the BMP
            // dingbat ranges were deliberately narrowed out of that check).
            string result = EmojiTextUtil.Sanitize("★★☆ Medium");
            AssertString(result).IsEqual("★★☆ Medium");
        }

        [TestCase]
        public void Sanitize_NullOrEmpty_ReturnsInputUnchanged()
        {
            AssertThat(EmojiTextUtil.Sanitize(null)).IsNull();
            AssertString(EmojiTextUtil.Sanitize(string.Empty)).IsEqual(string.Empty);
        }

        // ==================== the actual "no missing-glyph warning" proof ====================
        // NOTE: requires Assets/CapySwarm/Content/Resources/Theme/ThemePalette.asset (with EmojiSpriteAsset + KenneyFuture
        // wired) to already exist — ThemePaletteGenerator.GenerateFoundationAssets run first, same
        // generated-asset convention as StyleFactoryAndGlowTests/ArtCatalogBuilder.
        [TestCase]
        public void Apply_RendersEmojiBearingString_WithNoMissingGlyphWarnings()
        {
            // AssertBool(x != null) rather than AssertThat(unityObject).IsNotNull(): UnityEngine.Object
            // subclasses' implicit bool conversion steals overload resolution away from
            // AssertThat(object) here — see SceneTransitionFoundationTests' identical note.
            var palette = ThemePalette.Load();
            AssertBool(palette != null).IsTrue();
            AssertBool(palette.EmojiSpriteAsset != null).IsTrue();
            AssertBool(palette.KenneyFuture != null).IsTrue();

            // Parent under a real Canvas and assert on textInfo (spriteCount +
            // elementType), not just that the raw string CONTAINS the sprite tag literally — the
            // original version of this test would have stayed green even if the sprite name were
            // misspelled or the asset unassigned (TMP would just render "<sprite name=...>" as plain
            // text or drop it silently), since it only string-matched the tag text, never confirmed TMP
            // actually resolved and submitted a real sprite glyph. A canvas-less TextMeshProUGUI can
            // also skip parts of the normal submission path, so the Canvas parent isn't just cosmetic.
            var canvasGo = new GameObject("EmojiTextUtilTests_Canvas", typeof(Canvas));
            try
            {
                var go = new GameObject("EmojiTextUtilTests_TMP", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                go.transform.SetParent(canvasGo.transform, false);

                var text = go.GetComponent<TextMeshProUGUI>();
                text.font = palette.KenneyFuture;
                text.fontSize = 24f;

                var warnings = new List<string>();
                void Handler(string condition, string stackTrace, LogType type)
                {
                    if (type == LogType.Warning || type == LogType.Error)
                        warnings.Add(condition);
                }

                Application.logMessageReceived += Handler;
                try
                {
                    EmojiTextUtil.Apply(text, "👑 Legendary");
                    text.ForceMeshUpdate();
                }
                finally
                {
                    Application.logMessageReceived -= Handler;
                }

                foreach (var warning in warnings)
                {
                    bool isGlyphWarning = warning.Contains("was not found")
                        || warning.Contains("missing")
                        || warning.Contains("Missing");
                    AssertBool(isGlyphWarning).IsFalse();
                }

                AssertBool(text.text.Contains("emoji_crown")).IsTrue();
                AssertBool(text.spriteAsset == palette.EmojiSpriteAsset).IsTrue();

                // The non-vacuous proof: TMP actually resolved and submitted a real sprite GLYPH
                // element for the crown tag (not zero — tag ignored/misspelled and left as tofu/plain
                // text — which the original version of this test could not have told apart from
                // success, since it only string-matched the raw tag text). Checked via
                // characterInfo[i].elementType, confirmed empirically (real batchmode run) to be the
                // reliable per-character signal here — textInfo.spriteCount does NOT reliably reflect
                // this in an EditMode ForceMeshUpdate context (observed staying 0 even when a
                // characterInfo entry correctly reports elementType == Sprite / isVisible == true), so
                // it is deliberately not asserted on.
                TMP_TextInfo textInfo = text.textInfo;
                AssertBool(textInfo != null).IsTrue();

                bool foundSpriteElement = false;
                for (int i = 0; i < textInfo.characterCount; i++)
                {
                    if (textInfo.characterInfo[i].elementType == TMP_TextElementType.Sprite && textInfo.characterInfo[i].isVisible)
                    {
                        foundSpriteElement = true;
                        break;
                    }
                }
                AssertBool(foundSpriteElement).IsTrue();
            }
            finally
            {
                Object.DestroyImmediate(canvasGo); // destroys the child TMP GameObject too.
            }
        }
    }
}
