using System.Collections.Generic;

namespace CapySwarm.UI
{
    /// <summary>
    /// Canonical emoji-char → TMP sprite-name table — the data half of the theme foundation's emoji
    /// solution. Originally drawn straight from live data-model
    /// fields including <c>Achievement.Emoji</c>
    /// (<c>Assets/CapySwarm/Scripts/Runtime/Game/AchievementsHelper.cs</c>), and <c>CapySkin.Emoji</c>
    /// (<c>Assets/CapySwarm/Scripts/Runtime/Config/Skins.cs</c>).
    ///
    /// SCREEN COPY: extended to catalogue screen-copy emoji that fall outside the "data model
    /// only" scope above — <c>SkinsShopController</c>'s title-leading 👗, and every page header/inline
    /// glyph in <c>TutorialOverlay</c>'s copy (❓🕹️🍎🎮💚, plus ⚔️/🛡️ which were already here from
    /// the achievement set). Screen copy has to render the same glyphs the game always showed, so this
    /// table is the single catalogue for every emoji this codebase shows anywhere, data-model or
    /// screen copy alike.
    ///
    /// RULE: emoji glyphs in UI copy are replaced by icon Images (sprite assets), never TMP emoji
    /// fallback fonts. A TMP Sprite Asset (<see cref="ThemePalette.EmojiSpriteAsset"/>) IS such an
    /// icon image — it substitutes `<sprite name="...">` inline
    /// image tags for the raw emoji character rather than asking LiberationSans SDF (or any fallback
    /// font asset) to render the glyph, which is the actual root cause of the missing-glyph
    /// tofu/warnings. See <see cref="EmojiTextUtil"/> for the
    /// string-substitution side and <c>CapySwarm.Editor.Import.EmojiSpriteAssetGenerator</c> for the
    /// atlas/asset build.
    ///
    /// ART SCOPE NOTE: the 24 icons the generator now bakes are meaningful procedural pictograms
    /// (recognizable per-icon silhouettes drawn from primitives), not final illustrated art. Swapping
    /// in hand-illustrated art later is still a texture-only change: re-run
    /// <c>EmojiSpriteAssetGenerator</c> (or replace its output) against the same sprite names below
    /// and nothing else in the UI layer needs to change.
    /// </summary>
    public static class EmojiIconAtlas
    {
        public readonly struct Entry
        {
            public readonly string Emoji;
            public readonly string SpriteName;

            public Entry(string emoji, string spriteName)
            {
                Emoji = emoji;
                SpriteName = spriteName;
            }
        }

        /// <summary>
        /// Every emoji literal authored in the data model OR in screen copy this codebase shows, in
        /// the exact C# string form used at each call site (several are multi-codepoint sequences —
        /// base glyph + U+FE0F variation selector-16 — which is why lookups are exact-string, not
        /// single-Unicode-scalar). The historical medal, diamond, star, and crown keys remain stable
        /// atlas entries for asset-key compatibility even though rank metadata no longer consumes
        /// them. 👑 is intentionally listed once and is still used by the Royal Crown skin.
        /// </summary>
        public static readonly Entry[] Entries =
        {
            // Stable legacy rank icon keys (not live rank metadata).
            new Entry("🥉", "emoji_bronze_medal"),
            new Entry("🥈", "emoji_silver_medal"),
            new Entry("🥇", "emoji_gold_medal"),
            new Entry("💎", "emoji_diamond"),
            new Entry("🌟", "emoji_star"),
            new Entry("👑", "emoji_crown"), // also used by Skins.cs "crown"
            // Skins.cs (CapySkin.Emoji)
            new Entry("🦫", "emoji_capybara"),
            new Entry("🍌", "emoji_banana"),
            new Entry("🐸", "emoji_frog"),
            new Entry("😎", "emoji_sunglasses"),
            new Entry("🎉", "emoji_party"),
            // AchievementsHelper.cs (Achievement.Emoji)
            new Entry("🛡️", "emoji_shield"),
            new Entry("🚂", "emoji_train"),
            new Entry("⚔️", "emoji_swords"),
            new Entry("💰", "emoji_money_bag"),
            new Entry("⚡", "emoji_lightning"),
            new Entry("🏕️", "emoji_tent"),
            new Entry("👗", "emoji_dress"), // SkinsShopController title lead-in.
            new Entry("❓", "emoji_question"), // TutorialOverlay "How to Play" title.
            new Entry("🕹️", "emoji_joystick"), // TutorialOverlay page 1 "Movement" header.
            new Entry("🍎", "emoji_apple"), // TutorialOverlay page 2 "Food & Growth" header.
            new Entry("⚠️", "emoji_warning"), // TutorialOverlay page 3 body, "Watch out for obstacles".
            new Entry("🎮", "emoji_video_game"), // TutorialOverlay page 4 "Modes & Power-ups" header.
            new Entry("💚", "emoji_green_heart"), // TutorialOverlay page 4 body, Energy pickup line.
        };

        private static readonly Dictionary<string, string> LookupMap = BuildMap();

        /// <summary>Emoji string → TMP sprite-asset entry name.</summary>
        public static IReadOnlyDictionary<string, string> Map => LookupMap;

        private static Dictionary<string, string> BuildMap()
        {
            var map = new Dictionary<string, string>(Entries.Length);
            foreach (var entry in Entries)
                map[entry.Emoji] = entry.SpriteName;
            return map;
        }
    }
}
