using System.Collections.Generic;
using CapySwarm.Types;

namespace CapySwarm.Config
{
    public static class Skins
    {
        /// <summary>
        /// All available skins
        /// </summary>
        public static readonly List<CapySkin> DefaultSkins = new()
        {
            new CapySkin
            {
                Id = "default",
                Name = "Classic Capy",
                Price = 0,
                Unlocked = true,
                Color = ColorHex.Parse("8B7355"),
                Emoji = "🦫",
                SpriteFramesPath = "character.spriteframes.player.capy_default"
            },
            new CapySkin
            {
                Id = "banana",
                Name = "Banana Suit",
                Price = 200,
                Unlocked = false,
                Color = ColorHex.Parse("FFE135"),
                Emoji = "🍌",
                SpriteFramesPath = "character.spriteframes.player.capy_banana"
            },
            new CapySkin
            {
                Id = "frog",
                Name = "Frog Hat",
                Price = 300,
                Unlocked = false,
                Color = ColorHex.Parse("4CAF50"),
                Emoji = "🐸",
                SpriteFramesPath = "character.spriteframes.player.capy_frog"
            },
            new CapySkin
            {
                Id = "sunglasses",
                Name = "Cool Shades",
                Price = 500,
                Unlocked = false,
                Color = ColorHex.Parse("2196F3"),
                Emoji = "😎",
                SpriteFramesPath = "character.spriteframes.player.capy_sunglasses"
            },
            new CapySkin
            {
                Id = "party",
                Name = "Party Hat",
                Price = 400,
                Unlocked = false,
                Color = ColorHex.Parse("FF69B4"),
                Emoji = "🎉",
                SpriteFramesPath = "character.spriteframes.player.capy_party"
            },
            new CapySkin
            {
                Id = "crown",
                Name = "Royal Crown",
                Price = 800,
                Unlocked = false,
                Color = ColorHex.Parse("FFD700"),
                Emoji = "👑",
                SpriteFramesPath = "character.spriteframes.player.capy_crown"
            }
        };

        /// <summary>
        /// Get skin by ID
        /// </summary>
        public static CapySkin GetSkin(string skinId)
        {
            return DefaultSkins.Find(s => s.Id == skinId) ?? DefaultSkins[0];
        }
    }
}
