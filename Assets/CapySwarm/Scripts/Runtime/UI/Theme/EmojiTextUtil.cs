using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;

namespace CapySwarm.UI
{
    /// <summary>
    /// Runtime half of the emoji-glyph fix (see <see cref="EmojiIconAtlas"/> for the data table and
    /// full rationale). <see cref="Sanitize"/> rewrites every KNOWN emoji substring in a raw string
    /// (e.g. a catalogued skin emoji followed by its label) into a TMP inline sprite tag
    /// (<c>&lt;sprite name="..."&gt;</c>), and defensively strips anything ELSE that looks like an
    /// emoji/astral-plane character so an un-catalogued glyph never reaches the base font's SDF atlas
    /// and never produces TMP's "missing glyph" console warning — the actual failure mode this fixes
    /// (LiberationSans SDF has no emoji glyphs; Results/onboarding text shipped emoji-free as a
    /// stopgap specifically because of this).
    /// </summary>
    public static class EmojiTextUtil
    {
        /// <summary>Replaces every catalogued emoji substring with its TMP sprite tag, then strips any
        /// remaining un-catalogued emoji/astral character defensively (logs once per distinct
        /// offender so a future data-model addition that forgets to register an icon is loud, not
        /// silently tofu).</summary>
        public static string Sanitize(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return raw;

            string result = raw;
            foreach (var entry in EmojiIconAtlas.Entries)
            {
                if (result.IndexOf(entry.Emoji, System.StringComparison.Ordinal) >= 0)
                    result = result.Replace(entry.Emoji, $"<sprite name=\"{entry.SpriteName}\">");
            }

            return StripUnknownEmoji(result);
        }

        /// <summary>Assigns the theme's shared <see cref="ThemePalette.EmojiSpriteAsset"/> (if present)
        /// and the sanitized text in one call — the call site most UI code should actually use instead
        /// of calling <see cref="Sanitize"/> directly.</summary>
        public static void Apply(TMP_Text text, string raw)
        {
            if (text == null)
                return;

            var palette = ThemePalette.Load();
            if (palette != null && palette.EmojiSpriteAsset != null)
                text.spriteAsset = palette.EmojiSpriteAsset;

            text.text = Sanitize(raw);
        }

        /// <summary>Removes any text element that is a supplementary-plane (astral) code point, a
        /// Variation Selector-16 (U+FE0F, the "render as emoji" modifier) or a supplementary-plane
        /// (astral, U+10000+) code point, which is where every actual emoji block lives.
        ///
        /// DELIBERATELY DOES NOT strip the BMP "dingbats/misc symbols" ranges (U+2600-U+27BF,
        /// U+2B00-U+2BFF) — those ranges also contain ordinary single-codepoint UI
        /// glyphs this codebase uses for non-emoji purposes (e.g. difficulty-rating stars ★ U+2605 /
        /// ☆ U+2606), which must survive Sanitize untouched rather than being silently eaten as
        /// "probably an emoji". The two achievement emoji that happen to live in this same BMP range
        /// (⚔️ U+2694, ⚡ U+26A1) are already handled by the catalogue substitution pass above, which
        /// runs BEFORE this defensive strip — so narrowing the strip range costs nothing there.
        /// Iterates by Unicode text element (not UTF-16 char) so surrogate pairs are handled correctly.</summary>
        private static string StripUnknownEmoji(string s)
        {
            if (string.IsNullOrEmpty(s))
                return s;

            var sb = new StringBuilder(s.Length);
            var enumerator = StringInfo.GetTextElementEnumerator(s);
            bool loggedThisCall = false;

            while (enumerator.MoveNext())
            {
                string element = (string)enumerator.Current;
                if (IsUnknownEmojiElement(element))
                {
                    if (!loggedThisCall)
                    {
                        Debug.LogWarning($"EmojiTextUtil: stripped un-catalogued emoji-like character(s) from UI text " +
                                          $"(original: \"{s}\"). Register it in EmojiIconAtlas.Entries instead of letting " +
                                          "it fall through to the base TMP font.");
                        loggedThisCall = true;
                    }
                    continue;
                }
                sb.Append(element);
            }

            return sb.ToString();
        }

        private static bool IsUnknownEmojiElement(string element)
        {
            if (element.Length == 0)
                return false;

            int codepoint = char.ConvertToUtf32(element, 0);

            if (codepoint == 0xFE0F) // Variation Selector-16
                return true;
            if (codepoint >= 0x10000) // every supplementary-plane (astral) block, i.e. real emoji
                return true;

            return false;
        }
    }
}
