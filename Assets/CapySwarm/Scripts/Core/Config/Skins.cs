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
                ColorHex = "8B7355",
                Emoji = "🦫",
                SpriteFramesPath = "character.spriteframes.player.capy_default"
            },
            new CapySkin
            {
                Id = "frog",
                Name = "Frog Hat",
                Price = 100,
                Unlocked = false,
                ColorHex = "4CAF50",
                Emoji = "🐸",
                SpriteFramesPath = "character.spriteframes.player.capy_frog"
            },
            new CapySkin
            {
                Id = "banana",
                Name = "Banana Suit",
                Price = 200,
                Unlocked = false,
                ColorHex = "FFE135",
                Emoji = "🍌",
                SpriteFramesPath = "character.spriteframes.player.capy_banana"
            },
            new CapySkin
            {
                Id = "party",
                Name = "Party Hat",
                Price = 400,
                Unlocked = false,
                ColorHex = "FF69B4",
                Emoji = "🎉",
                SpriteFramesPath = "character.spriteframes.player.capy_party"
            },
            new CapySkin
            {
                Id = "sunglasses",
                Name = "Cool Shades",
                Price = 500,
                Unlocked = false,
                ColorHex = "2196F3",
                Emoji = "😎",
                SpriteFramesPath = "character.spriteframes.player.capy_sunglasses"
            },
            new CapySkin
            {
                Id = "fighter_hair",
                Name = "Fighter Hair",
                Price = 600,
                Unlocked = false,
                ColorHex = "FFD54F",
                Emoji = "⚡",
                SpriteFramesPath = "character.spriteframes.player.capy_fighter_hair"
            },
            new CapySkin
            {
                Id = "bee",
                Name = "Bee Suit",
                Price = 700,
                Unlocked = false,
                ColorHex = "FFC107",
                Emoji = "🐝",
                SpriteFramesPath = "character.spriteframes.player.capy_bee"
            },
            new CapySkin
            {
                Id = "crown",
                Name = "Royal Crown",
                Price = 800,
                Unlocked = false,
                ColorHex = "FFD700",
                Emoji = "👑",
                SpriteFramesPath = "character.spriteframes.player.capy_crown"
            },
            new CapySkin
            {
                Id = "frog_suit",
                Name = "Frog Suit",
                Price = 1000,
                Unlocked = false,
                ColorHex = "66BB6A",
                Emoji = "🐸",
                SpriteFramesPath = "character.spriteframes.player.capy_frog_suit"
            },
            new CapySkin
            {
                Id = "astronaut",
                Name = "Astronaut",
                Price = 1200,
                Unlocked = false,
                ColorHex = "ECEFF1",
                Emoji = "🚀",
                SpriteFramesPath = "character.spriteframes.player.capy_astronaut"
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
