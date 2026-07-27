using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CapySwarm.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace CapySwarm.Editor.Import
{
    /// <summary>
    /// Builds the emoji icon atlas texture + <see cref="TMP_SpriteAsset"/> that
    /// <see cref="EmojiTextUtil"/>/<see cref="ThemePalette.EmojiSpriteAsset"/> consume — the "icon
    /// Images (sprite assets)" half of the emoji rule (see
    /// <see cref="EmojiIconAtlas"/>'s doc for the full rationale).
    ///
    /// ART SCOPE: draws a recognizable procedural pictogram per <see cref="EmojiIconAtlas.Entries"/>
    /// row — primitive-built silhouettes via <see cref="IconRasterizer"/> (anti-aliased fills plus a
    /// dark contrast outline, tinted with each icon's thematic <see cref="SwatchColors"/> fill), not
    /// a flat placeholder swatch and not final illustrated art. Swapping in hand-illustrated art later
    /// is still a texture-only change: replace this generator's output against the same sprite names
    /// and nothing else in the UI layer needs to change.
    ///
    /// Headless entry point:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Import.EmojiSpriteAssetGenerator.GenerateAll
    /// </summary>
    public static class EmojiSpriteAssetGenerator
    {
        private const string AtlasDir = "Assets/CapySwarm/Content/Art/UI/Icons";
        internal const string AtlasPath = AtlasDir + "/EmojiIconAtlas.png";
        private const string SpriteAssetPath = "Assets/CapySwarm/Content/Fonts/Generated/EmojiSpriteAsset.asset";

        private const int CellSize = 128;
        private const int Columns = 5;

        // Per-icon pictogram fill color — thematically chosen (medal metals, diamond cyan, gold
        // star/crown, etc.) and consumed by DrawIcon's recipes below; still procedural, not final
        // illustrated art (see class doc).
        private static readonly Dictionary<string, Color32> SwatchColors = new Dictionary<string, Color32>
        {
            ["emoji_bronze_medal"] = new Color32(0xB8, 0x73, 0x33, 0xFF),
            ["emoji_silver_medal"] = new Color32(0xBF, 0xBF, 0xBF, 0xFF),
            ["emoji_gold_medal"] = new Color32(0xFF, 0xD7, 0x00, 0xFF),
            ["emoji_diamond"] = new Color32(0x00, 0xD4, 0xD4, 0xFF),
            ["emoji_star"] = new Color32(0xFF, 0xE8, 0x00, 0xFF),
            ["emoji_crown"] = new Color32(0xFF, 0xD7, 0x00, 0xFF),
            ["emoji_capybara"] = new Color32(0x8B, 0x45, 0x13, 0xFF),
            ["emoji_banana"] = new Color32(0xFF, 0xE1, 0x35, 0xFF),
            ["emoji_frog"] = new Color32(0x44, 0xAA, 0x44, 0xFF),
            // Readability override: the swatch's near-black reads as a void on a transparent
            // background — the sunglasses recipe needs a face color to sit the black lenses on.
            ["emoji_sunglasses"] = new Color32(0xFF, 0xD2, 0x3F, 0xFF),
            ["emoji_party"] = new Color32(0xFF, 0x69, 0xB4, 0xFF),
            ["emoji_shield"] = new Color32(0x00, 0xDD, 0xDD, 0xFF),
            ["emoji_train"] = new Color32(0x66, 0x66, 0x66, 0xFF),
            ["emoji_swords"] = new Color32(0xCC, 0x44, 0x44, 0xFF),
            ["emoji_money_bag"] = new Color32(0x44, 0xAA, 0x44, 0xFF),
            ["emoji_lightning"] = new Color32(0xFF, 0xE8, 0x00, 0xFF),
            ["emoji_tent"] = new Color32(0xEB, 0x75, 0x24, 0xFF),
            // Screen-copy coverage (SkinsShop title + Tutorial pages).
            ["emoji_dress"] = new Color32(0xFF, 0x8A, 0xC4, 0xFF),
            // Readability override: plain white is unreadable on the app's light chrome; the recipe
            // calls for a legible blue instead.
            ["emoji_question"] = new Color32(0x3C, 0x6F, 0xD0, 0xFF),
            ["emoji_joystick"] = new Color32(0x55, 0x55, 0xDD, 0xFF),
            ["emoji_apple"] = new Color32(0xDD, 0x33, 0x33, 0xFF),
            ["emoji_warning"] = new Color32(0xFF, 0xB3, 0x00, 0xFF),
            ["emoji_video_game"] = new Color32(0x8A, 0x2B, 0xE2, 0xFF),
            ["emoji_green_heart"] = new Color32(0x33, 0xCC, 0x66, 0xFF),
        };

        [MenuItem("CapySwarm/Theme/Generate Emoji Sprite Asset")]
        public static void GenerateMenu()
        {
            GenerateAllInternal();
            Debug.Log("EmojiSpriteAssetGenerator: regenerated EmojiSpriteAsset.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void GenerateAll()
        {
            int exit = 1;
            try
            {
                GenerateAllInternal();
                Console.WriteLine("emoji_sprite_asset_generator: OK");
                exit = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"EmojiSpriteAssetGenerator.GenerateAll failed: {ex}");
                Console.WriteLine($"emoji_sprite_asset_generator: FAIL — {ex.Message}");
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        internal static void GenerateAllInternal()
        {
            string[] spriteNames = EmojiIconAtlas.Entries.Select(e => e.SpriteName).Distinct().ToArray();
            int rows = Mathf.CeilToInt(spriteNames.Length / (float)Columns);

            Texture2D atlas = BuildAtlasTexture();
            SaveAtlasPng(atlas);
            SliceAtlasSprites(spriteNames, rows);
            BuildSpriteAsset();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        internal static Texture2D BuildAtlasTexture()
        {
            string[] spriteNames = EmojiIconAtlas.Entries.Select(e => e.SpriteName).Distinct().ToArray();
            int rows = Mathf.CeilToInt(spriteNames.Length / (float)Columns);
            int width = Columns * CellSize;
            int height = rows * CellSize;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = clear;
            tex.SetPixels32(pixels);

            for (int i = 0; i < spriteNames.Length; i++)
            {
                int col = i % Columns;
                int row = i / Columns;
                // Cell origin in texture space; texture Y grows upward, rows are laid out top-down,
                // so the topmost logical row is the LAST texture row.
                int originX = col * CellSize;
                int originY = (rows - 1 - row) * CellSize;
                Color32 fill = SwatchColors.TryGetValue(spriteNames[i], out var c) ? c : new Color32(255, 0, 255, 255);
                DrawIcon(tex, spriteNames[i], originX, originY, CellSize, fill);
            }

            tex.Apply(false, false);
            return tex;
        }

        // Shared detail colors for recipe elements the per-icon table calls out as "dark"/"black" or
        // "white"/"light" rather than the icon's own SwatchColors fill.
        private static readonly Color32 DarkDetail = new Color32(0x1A, 0x1A, 0x1A, 0xFF);
        private static readonly Color32 LightDetail = new Color32(0xF2, 0xF2, 0xF2, 0xFF);

        private static Color32 Darken(Color32 c, float factor = 0.65f)
            => new Color32((byte)(c.r * factor), (byte)(c.g * factor), (byte)(c.b * factor), c.a);

        /// <summary>Dispatches to the per-icon recipe (the icon recipe table) for one sprite name.</summary>
        private static void DrawIcon(Texture2D tex, string spriteName, int originX, int originY, int size, Color32 fill)
        {
            switch (spriteName)
            {
                case "emoji_bronze_medal":
                case "emoji_silver_medal":
                case "emoji_gold_medal":
                    DrawMedal(tex, originX, originY, size, fill);
                    break;
                case "emoji_diamond":
                    DrawDiamond(tex, originX, originY, size, fill);
                    break;
                case "emoji_star":
                    IconRasterizer.FillStar(tex, originX, originY, size, 0f, 0f, 5, 0.9f, 0.4f, fill);
                    break;
                case "emoji_crown":
                    DrawCrown(tex, originX, originY, size, fill);
                    break;
                case "emoji_capybara":
                    DrawCapybara(tex, originX, originY, size, fill);
                    break;
                case "emoji_banana":
                    DrawBanana(tex, originX, originY, size, fill);
                    break;
                case "emoji_frog":
                    DrawFrog(tex, originX, originY, size, fill);
                    break;
                case "emoji_sunglasses":
                    DrawSunglasses(tex, originX, originY, size, fill);
                    break;
                case "emoji_party":
                    DrawParty(tex, originX, originY, size, fill);
                    break;
                case "emoji_shield":
                    DrawShield(tex, originX, originY, size, fill);
                    break;
                case "emoji_train":
                    DrawTrain(tex, originX, originY, size, fill);
                    break;
                case "emoji_swords":
                    DrawSwords(tex, originX, originY, size, fill);
                    break;
                case "emoji_money_bag":
                    DrawMoneyBag(tex, originX, originY, size, fill);
                    break;
                case "emoji_lightning":
                    DrawLightningBolt(tex, originX, originY, size, fill);
                    break;
                case "emoji_tent":
                    DrawTent(tex, originX, originY, size, fill);
                    break;
                case "emoji_dress":
                    DrawDress(tex, originX, originY, size, fill);
                    break;
                case "emoji_question":
                    DrawQuestion(tex, originX, originY, size, fill);
                    break;
                case "emoji_joystick":
                    DrawJoystick(tex, originX, originY, size, fill);
                    break;
                case "emoji_apple":
                    DrawApple(tex, originX, originY, size, fill);
                    break;
                case "emoji_warning":
                    DrawWarning(tex, originX, originY, size, fill);
                    break;
                case "emoji_video_game":
                    DrawVideoGame(tex, originX, originY, size, fill);
                    break;
                case "emoji_green_heart":
                    DrawGreenHeart(tex, originX, originY, size, fill);
                    break;
                default:
                    // Loud, obviously-wrong fallback for an uncatalogued key — mirrors the previous
                    // magenta-tint fallback so a missing recipe is visually unmissable, not silently blank.
                    IconRasterizer.FillDisc(tex, originX, originY, size, 0f, 0f, 0.5f, new Color32(255, 0, 255, 255));
                    break;
            }
        }

        private static void DrawMedal(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.32f, 1f, -0.06f, 0.1f, 0.16f, fill);
            IconRasterizer.StrokeLine(tex, originX, originY, size, 0.32f, 1f, 0.06f, 0.1f, 0.16f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, -0.15f, 0.5f, fill);
            IconRasterizer.Ring(tex, originX, originY, size, 0f, -0.15f, 0.28f, 0.07f, 0f, 360f, fill);
        }

        private static void DrawDiamond(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillPolygon(tex, originX, originY, size, new[]
            {
                new Vector2(-0.35f, 0.6f), new Vector2(0.35f, 0.6f), new Vector2(0.8f, 0.05f), new Vector2(-0.8f, 0.05f),
            }, fill);
            IconRasterizer.FillTriangle(tex, originX, originY, size, new Vector2(-0.8f, 0.05f), new Vector2(0.8f, 0.05f), new Vector2(0f, -0.8f), fill);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.3f, 0.55f, 0f, -0.55f, 0.04f, LightDetail, outline: false);
            IconRasterizer.StrokeLine(tex, originX, originY, size, 0.3f, 0.55f, 0f, -0.55f, 0.04f, LightDetail, outline: false);
        }

        private static void DrawCrown(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillPolygon(tex, originX, originY, size, new[]
            {
                new Vector2(-0.7f, -0.5f), new Vector2(-0.7f, 0.05f), new Vector2(-0.45f, 0.55f), new Vector2(-0.2f, 0.1f),
                new Vector2(0f, 0.65f), new Vector2(0.2f, 0.1f), new Vector2(0.45f, 0.55f), new Vector2(0.7f, 0.05f), new Vector2(0.7f, -0.5f),
            }, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.45f, 0.55f, 0.09f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, 0.65f, 0.09f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.45f, 0.55f, 0.09f, fill);
        }

        private static void DrawCapybara(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, 0f, 0.75f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.5f, 0.55f, 0.22f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.5f, 0.55f, 0.22f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, -0.35f, 0.35f, Darken(fill));
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.2f, 0.15f, 0.07f, DarkDetail, outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.2f, 0.15f, 0.07f, DarkDetail, outline: false);
        }

        private static void DrawBanana(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillPolygon(tex, originX, originY, size, new[]
            {
                new Vector2(-0.75f, -0.35f), new Vector2(-0.55f, 0.1f), new Vector2(-0.1f, 0.5f), new Vector2(0.35f, 0.6f), new Vector2(0.75f, 0.45f),
                new Vector2(0.55f, 0.25f), new Vector2(0.15f, 0.25f), new Vector2(-0.25f, 0.05f), new Vector2(-0.55f, -0.15f),
            }, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.75f, -0.35f, 0.08f, DarkDetail, outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.75f, 0.45f, 0.08f, DarkDetail, outline: false);
        }

        private static void DrawFrog(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, -0.1f, 0.65f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.3f, 0.45f, 0.22f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.3f, 0.45f, 0.22f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.3f, 0.45f, 0.09f, DarkDetail, outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.3f, 0.45f, 0.09f, DarkDetail, outline: false);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.35f, -0.35f, 0f, -0.25f, 0.05f, DarkDetail, outline: false);
            IconRasterizer.StrokeLine(tex, originX, originY, size, 0f, -0.25f, 0.35f, -0.35f, 0.05f, DarkDetail, outline: false);
        }

        private static void DrawSunglasses(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, 0f, 0.8f, fill);
            IconRasterizer.FillRoundedRect(tex, originX, originY, size, -0.32f, 0.05f, 0.28f, 0.18f, 0.08f, DarkDetail);
            IconRasterizer.FillRoundedRect(tex, originX, originY, size, 0.32f, 0.05f, 0.28f, 0.18f, 0.08f, DarkDetail);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.06f, 0.05f, 0.06f, 0.05f, 0.06f, DarkDetail, outline: false);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.25f, -0.4f, 0f, -0.5f, 0.05f, DarkDetail, outline: false);
            IconRasterizer.StrokeLine(tex, originX, originY, size, 0f, -0.5f, 0.25f, -0.4f, 0.05f, DarkDetail, outline: false);
        }

        private static void DrawParty(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillTriangle(tex, originX, originY, size, new Vector2(-0.65f, -0.65f), new Vector2(-0.15f, 0.6f), new Vector2(0.55f, -0.15f), fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.15f, 0.55f, 0.07f, new Color32(0xFF, 0xE8, 0x00, 0xFF), outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.45f, 0.65f, 0.06f, new Color32(0x00, 0xD4, 0xD4, 0xFF), outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.65f, 0.35f, 0.07f, new Color32(0x44, 0xAA, 0x44, 0xFF), outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.35f, 0.1f, 0.05f, new Color32(0xDD, 0x33, 0x33, 0xFF), outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.68f, 0.62f, 0.05f, new Color32(0x8A, 0x2B, 0xE2, 0xFF), outline: false);
        }

        private static void DrawShield(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillPolygon(tex, originX, originY, size, new[]
            {
                new Vector2(-0.6f, 0.6f), new Vector2(0.6f, 0.6f), new Vector2(0.6f, 0.1f), new Vector2(0f, -0.7f), new Vector2(-0.6f, 0.1f),
            }, fill);
            IconRasterizer.StrokeLine(tex, originX, originY, size, 0f, -0.4f, 0f, 0.45f, 0.08f, fill);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.35f, 0.05f, 0.35f, 0.05f, 0.08f, fill);
        }

        private static void DrawTrain(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillRoundedRect(tex, originX, originY, size, 0f, -0.05f, 0.75f, 0.35f, 0.12f, fill);
            IconRasterizer.FillRect(tex, originX, originY, size, -0.45f, 0.35f, 0.22f, 0.28f, fill);
            IconRasterizer.FillRect(tex, originX, originY, size, -0.55f, 0.55f, 0.07f, 0.18f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.35f, -0.5f, 0.16f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.35f, -0.5f, 0.16f, fill);
        }

        private static void DrawSwords(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            var silver = new Color32(0xCF, 0xCF, 0xCF, 0xFF);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.7f, -0.7f, 0.7f, 0.7f, 0.1f, silver);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.7f, 0.7f, 0.7f, -0.7f, 0.1f, silver);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.82f, -0.58f, -0.58f, -0.82f, 0.06f, silver, outline: false);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.82f, 0.58f, -0.58f, 0.82f, 0.06f, silver, outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.75f, -0.75f, 0.09f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.75f, 0.75f, 0.09f, fill);
        }

        private static void DrawMoneyBag(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, -0.2f, 0.65f, fill);
            IconRasterizer.FillPolygon(tex, originX, originY, size, new[]
            {
                new Vector2(-0.18f, 0.35f), new Vector2(0.18f, 0.35f), new Vector2(0.12f, 0.55f), new Vector2(-0.12f, 0.55f),
            }, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, -0.15f, 0.22f, LightDetail, outline: false);
        }

        private static void DrawLightningBolt(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillPolygon(tex, originX, originY, size, new[]
            {
                new Vector2(0.15f, 0.9f), new Vector2(-0.35f, 0.15f), new Vector2(-0.05f, 0.15f), new Vector2(-0.25f, -0.9f),
                new Vector2(0.35f, -0.05f), new Vector2(0.05f, -0.05f), new Vector2(0.35f, 0.55f),
            }, fill);
        }

        private static void DrawTent(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillTriangle(tex, originX, originY, size, new Vector2(-0.75f, -0.6f), new Vector2(0f, 0.75f), new Vector2(0.75f, -0.6f), fill);
            IconRasterizer.FillTriangle(tex, originX, originY, size, new Vector2(-0.12f, -0.6f), new Vector2(0f, 0.05f), new Vector2(0.12f, -0.6f), DarkDetail, outline: false);
            IconRasterizer.StrokeLine(tex, originX, originY, size, -0.85f, -0.62f, 0.85f, -0.62f, 0.05f, DarkDetail, outline: false);
        }

        private static void DrawDress(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillPolygon(tex, originX, originY, size, new[]
            {
                new Vector2(-0.28f, 0.75f), new Vector2(0.28f, 0.75f), new Vector2(0.18f, 0.05f), new Vector2(-0.18f, 0.05f),
            }, fill);
            IconRasterizer.FillPolygon(tex, originX, originY, size, new[]
            {
                new Vector2(-0.18f, 0.05f), new Vector2(0.18f, 0.05f), new Vector2(0.65f, -0.75f), new Vector2(-0.65f, -0.75f),
            }, fill);
        }

        private static void DrawQuestion(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.Ring(tex, originX, originY, size, 0f, 0.25f, 0.45f, 0.16f, -45f, 270f, fill);
            IconRasterizer.StrokeLine(tex, originX, originY, size, 0f, -0.15f, 0f, -0.45f, 0.14f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, -0.75f, 0.13f, fill);
        }

        private static void DrawJoystick(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillRoundedRect(tex, originX, originY, size, 0f, -0.55f, 0.55f, 0.22f, 0.18f, DarkDetail);
            IconRasterizer.StrokeLine(tex, originX, originY, size, 0f, -0.4f, 0f, 0.35f, 0.12f, DarkDetail);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, 0.55f, 0.32f, new Color32(0xE2, 0x3B, 0x3B, 0xFF));
        }

        private static void DrawApple(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, -0.15f, 0.65f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, 0.45f, 0.14f, Darken(fill), outline: false);
            IconRasterizer.StrokeLine(tex, originX, originY, size, 0.05f, 0.55f, 0.15f, 0.85f, 0.08f, new Color32(0x6B, 0x44, 0x23, 0xFF));
            IconRasterizer.FillPolygon(tex, originX, originY, size, new[]
            {
                new Vector2(0.15f, 0.65f), new Vector2(0.4f, 0.8f), new Vector2(0.5f, 0.65f), new Vector2(0.3f, 0.55f),
            }, new Color32(0x4C, 0xAF, 0x50, 0xFF));
        }

        private static void DrawWarning(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillTriangle(tex, originX, originY, size, new Vector2(0f, 0.8f), new Vector2(-0.75f, -0.6f), new Vector2(0.75f, -0.6f), fill);
            IconRasterizer.FillRoundedRect(tex, originX, originY, size, 0f, 0.15f, 0.07f, 0.28f, 0.06f, DarkDetail);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0f, -0.35f, 0.09f, DarkDetail);
        }

        private static void DrawVideoGame(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillRoundedRect(tex, originX, originY, size, 0f, 0f, 0.85f, 0.4f, 0.35f, fill);
            IconRasterizer.FillRect(tex, originX, originY, size, -0.45f, 0f, 0.18f, 0.06f, DarkDetail, outline: false);
            IconRasterizer.FillRect(tex, originX, originY, size, -0.45f, 0f, 0.06f, 0.18f, DarkDetail, outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.35f, 0.12f, 0.08f, new Color32(0xE2, 0x3B, 0x3B, 0xFF), outline: false);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.5f, -0.05f, 0.08f, new Color32(0xFF, 0xE8, 0x00, 0xFF), outline: false);
        }

        private static void DrawGreenHeart(Texture2D tex, int originX, int originY, int size, Color32 fill)
        {
            IconRasterizer.FillDisc(tex, originX, originY, size, -0.28f, 0.25f, 0.35f, fill);
            IconRasterizer.FillDisc(tex, originX, originY, size, 0.28f, 0.25f, 0.35f, fill);
            IconRasterizer.FillTriangle(tex, originX, originY, size, new Vector2(-0.55f, 0.1f), new Vector2(0.55f, 0.1f), new Vector2(0f, -0.75f), fill);
        }

        private static void SaveAtlasPng(Texture2D atlas)
        {
            if (!Directory.Exists(AtlasDir))
                Directory.CreateDirectory(AtlasDir);

            // DeleteAsset before rewriting, not just an overwrite+ForceUpdate reimport (confirmed via a
            // real batchmode run 2026-07-10: growing the atlas from 17 to 24
            // icons changed its row count/pixel height, and an in-place reimport silently kept
            // reconciling the NEW 24-entry spritesheet metadata back down to the OLD 17-entry list —
            // TextureImporter.spritesheet read 24 right after assignment, but re-fetching the importer
            // immediately after SaveAndReimport() showed 17 again, and every downstream sprite/character
            // count inherited that stale 17. Deleting the asset first forces a genuinely fresh import
            // with no previous-import sprite-identity data left to reconcile against.
            AssetDatabase.DeleteAsset(AtlasPath);
            File.WriteAllBytes(AtlasPath, atlas.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
        }

        private static void SliceAtlasSprites(string[] spriteNames, int rows)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = 100;

#pragma warning disable CS0618 // SpriteMetaData/spritesheet: legacy but still the direct scripted-slicing API in this Editor version.
            var metaData = new List<SpriteMetaData>(spriteNames.Length);
            for (int i = 0; i < spriteNames.Length; i++)
            {
                int col = i % Columns;
                int row = i / Columns;
                int originX = col * CellSize;
                int originY = (rows - 1 - row) * CellSize;

                metaData.Add(new SpriteMetaData
                {
                    name = spriteNames[i],
                    rect = new Rect(originX, originY, CellSize, CellSize),
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                });
            }
            importer.spritesheet = metaData.ToArray();
#pragma warning restore CS0618

            importer.SaveAndReimport();
        }

        private static void BuildSpriteAsset()
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(AtlasPath)
                .OfType<Sprite>()
                .ToArray();

            if (sprites.Length == 0)
                throw new InvalidOperationException("EmojiSpriteAssetGenerator: atlas texture has no sliced sprites — slicing step failed.");

            // Load-or-create: DeleteAsset + CreateAsset assigns a brand new GUID,
            // silently dangling ThemePalette.EmojiSpriteAsset (and any future scene/prefab reference)
            // until someone re-wires it by hand. Reuse the existing asset's identity/GUID when present
            // and just overwrite its contents in place.
            var spriteAsset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(SpriteAssetPath);
            bool isNewAsset = spriteAsset == null;
            if (isNewAsset)
            {
                spriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                spriteAsset.name = "EmojiSpriteAsset";
                AssetDatabase.CreateAsset(spriteAsset, SpriteAssetPath);
            }

            // TMP_Asset.version's setter is `internal` (TMPro assembly only) — go through
            // SerializedObject instead of a public setter. This ISN'T cosmetic: an empty/null version
            // makes TMP_SpriteAsset.UpdateLookupTables() take its legacy-upgrade path
            // (UpgradeSpriteAsset(), which assumes an old-format spriteInfoList this generator never
            // populates) and throw a NullReferenceException the first time anything touches the
            // sprite/character tables — confirmed via a real batchmode run before this fix.
            var versionSerialized = new SerializedObject(spriteAsset);
            versionSerialized.FindProperty("m_Version").stringValue = "1.1.0";
            versionSerialized.ApplyModifiedPropertiesWithoutUndo();

            spriteAsset.hashCode = TMP_TextUtilities.GetSimpleHashCode(spriteAsset.name);
            spriteAsset.spriteSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);

            var glyphTable = new List<TMP_SpriteGlyph>();
            var characterTable = new List<TMP_SpriteCharacter>();

            for (int i = 0; i < sprites.Length; i++)
            {
                Sprite sprite = sprites[i];
                var glyph = new TMP_SpriteGlyph
                {
                    index = (uint)i,
                    metrics = new UnityEngine.TextCore.GlyphMetrics(sprite.rect.width, sprite.rect.height, -sprite.pivot.x, sprite.rect.height - sprite.pivot.y, sprite.rect.width),
                    glyphRect = new GlyphRect(sprite.rect),
                    scale = 1.0f,
                    sprite = sprite,
                };
                glyphTable.Add(glyph);

                var character = new TMP_SpriteCharacter(0xFFFE, glyph)
                {
                    name = sprite.name,
                    scale = 1.0f,
                };
                characterTable.Add(character);
            }

            // spriteGlyphTable/spriteCharacterTable setters are `internal` (TMPro assembly only) — the
            // getters already return the live backing List<T>, so mutate those in place instead of
            // assigning a new list (this is the reason TMP_SpriteAssetMenu's own CreateAsset flow can
            // assign directly: it lives inside the TMPro assembly itself).
            spriteAsset.spriteGlyphTable.Clear();
            spriteAsset.spriteGlyphTable.AddRange(glyphTable);
            spriteAsset.spriteCharacterTable.Clear();
            spriteAsset.spriteCharacterTable.AddRange(characterTable);

            // Reuse the existing material sub-asset in place (rather than adding a new one each
            // regeneration, which would leave the previous run's material orphaned inside the .asset
            // file) — same "load-or-create" spirit as the outer TMP_SpriteAsset itself.
            Material material = spriteAsset.material;
            if (material == null)
            {
                Shader spriteShader = Shader.Find("TextMeshPro/Sprite");
                material = new Material(spriteShader) { name = spriteAsset.name + " Material" };
                spriteAsset.material = material;
                AssetDatabase.AddObjectToAsset(material, spriteAsset);
            }
            material.SetTexture(ShaderUtilities.ID_MainTex, spriteAsset.spriteSheet);

            spriteAsset.UpdateLookupTables();
            EditorUtility.SetDirty(spriteAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(SpriteAssetPath);
        }
    }
}
