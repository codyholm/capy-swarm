using System.Collections.Generic;

namespace CapySwarm.UI
{
    /// <summary>
    /// Canonical emoji-character to TMP sprite-name table. UI copy is sanitized into inline sprite
    /// tags so presentation does not depend on platform emoji fonts. See <see cref="EmojiTextUtil"/>
    /// for substitution and <c>CapySwarm.Editor.Import.EmojiSpriteAssetGenerator</c> for atlas creation.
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
        /// Every emoji literal authored in the data model or screen copy, in
        /// the exact C# string form used at each call site (several are multi-codepoint sequences —
        /// base glyph + U+FE0F variation selector-16 — which is why lookups are exact-string, not
        /// single-Unicode-scalar). Stable sprite names keep generated atlases interchangeable.
        /// The crown entry is shared with the Royal Crown skin.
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
