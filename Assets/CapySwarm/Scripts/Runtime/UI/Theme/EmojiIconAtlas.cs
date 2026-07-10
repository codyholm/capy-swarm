using System.Collections.Generic;

namespace CapySwarm.UI
{
    /// <summary>
    /// solution (ADDED SCOPE, ruled 2026-07-09). Every glyph is drawn straight from the live data
    /// (<c>Assets/CapySwarm/Scripts/Runtime/Game/RankHelper.cs</c>), <c>Achievement.Emoji</c>
    /// (<c>Assets/CapySwarm/Scripts/Runtime/Game/AchievementsHelper.cs</c>), and <c>CapySkin.Emoji</c>
    /// (<c>Assets/CapySwarm/Scripts/Runtime/Config/Skins.cs</c>).
    ///
    /// it): "Emoji glyphs in UI copy are replaced by icon Images (sprite assets), never TMP emoji
    /// fallback fonts." A TMP Sprite Asset (<see cref="ThemePalette.EmojiSpriteAsset"/>) IS the "icon
    /// Images (sprite assets)" the decision calls for — it substitutes `<sprite name="...">` inline
    /// image tags for the raw emoji character rather than asking LiberationSans SDF (or any fallback
    /// font asset) to render the glyph, which is the actual root cause of the missing-glyph
    /// string-substitution side and <c>CapySwarm.Editor.Import.EmojiSpriteAssetGenerator</c> for the
    /// atlas/asset build.
    ///
    /// ART SCOPE NOTE: the 17 icons the generator currently bakes are flat-color placeholder swatches
    /// PIPELINE (no tofu, no missing-glyph warnings, one shared theme-driven sprite asset), not
    /// illustrating 16 final icons. Swapping in real pictogram art later is a texture-only change:
    /// re-run <c>EmojiSpriteAssetGenerator</c> against a hand-illustrated atlas using the same sprite
    /// names below and nothing else in the UI layer needs to change.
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
        /// Every emoji literal currently authored in the data model, in the exact C# string form used
        /// there (several are multi-codepoint sequences — base glyph + U+FE0F variation selector-16 —
        /// which is why lookups are exact-string, not single-Unicode-scalar). 👑 is intentionally
        /// listed once even though both <c>RankHelper</c> (Mythic) and <c>Skins</c> (Royal Crown) use
        /// it — same character, same icon, one shared sprite.
        /// </summary>
        public static readonly Entry[] Entries =
        {
            // RankHelper.cs (RankInfo.Emoji)
            new Entry("🥉", "emoji_bronze_medal"),
            new Entry("🥈", "emoji_silver_medal"),
            new Entry("🥇", "emoji_gold_medal"),
            new Entry("💎", "emoji_diamond"),
            new Entry("🌟", "emoji_star"),
            new Entry("👑", "emoji_crown"), // shared with Skins.cs "crown"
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
        };

        private static readonly Dictionary<string, string> LookupMap = BuildMap();

        /// <summary>Emoji string → TMP sprite-asset entry name.</summary>
        public static IReadOnlyDictionary<string, string> Map => LookupMap;

        private static Dictionary<string, string> BuildMap()
        {
            var map = new Dictionary<string, string>(Entries.Length);
            foreach (var entry in Entries)
                map[entry.Emoji] = entry.SpriteName; // last-write-wins is fine — 👑 maps to itself twice.
            return map;
        }
    }
}
