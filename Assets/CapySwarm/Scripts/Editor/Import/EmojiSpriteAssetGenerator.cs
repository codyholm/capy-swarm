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
    /// Images (sprite assets)" half of the plan's Decision Log emoji rule (see
    /// <see cref="EmojiIconAtlas"/>'s doc for the full rationale).
    ///
    /// ART SCOPE: draws one flat-tinted circle swatch per <see cref="EmojiIconAtlas.Entries"/> row —
    /// deliberately placeholder-quality (a distinct solid color per icon, not a pictogram). This
    /// missing-glyph warnings when substituted into text); illustrating final pictogram art is later
    /// art-pass work and is a texture-only swap against the same sprite names (see
    /// <see cref="EmojiIconAtlas"/>'s class doc).
    ///
    /// Headless entry point:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Import.EmojiSpriteAssetGenerator.GenerateAll
    /// </summary>
    public static class EmojiSpriteAssetGenerator
    {
        private const string AtlasDir = "Assets/CapySwarm/Content/Art/UI/Icons";
        private const string AtlasPath = AtlasDir + "/EmojiIconAtlas.png";
        private const string SpriteAssetPath = "Assets/CapySwarm/Content/Fonts/Generated/EmojiSpriteAsset.asset";

        private const int CellSize = 128;
        private const int Columns = 5;

        // Placeholder swatch tint per sprite name — thematically chosen (medal metals, diamond cyan,
        // gold star/crown, etc.) purely so the 24 icons are visually distinguishable from each other
        // in the sign-off/manual-QA pass; NOT meant to read as final art (see class doc).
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
            ["emoji_sunglasses"] = new Color32(0x26, 0x26, 0x26, 0xFF),
            ["emoji_party"] = new Color32(0xFF, 0x69, 0xB4, 0xFF),
            ["emoji_shield"] = new Color32(0x00, 0xDD, 0xDD, 0xFF),
            ["emoji_train"] = new Color32(0x66, 0x66, 0x66, 0xFF),
            ["emoji_swords"] = new Color32(0xCC, 0x44, 0x44, 0xFF),
            ["emoji_money_bag"] = new Color32(0x44, 0xAA, 0x44, 0xFF),
            ["emoji_lightning"] = new Color32(0xFF, 0xE8, 0x00, 0xFF),
            ["emoji_tent"] = new Color32(0xEB, 0x75, 0x24, 0xFF),
            // Screen-copy coverage (SkinsShop title + Tutorial pages).
            ["emoji_dress"] = new Color32(0xFF, 0x8A, 0xC4, 0xFF),
            ["emoji_question"] = new Color32(0xFF, 0xFF, 0xFF, 0xFF),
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

            Texture2D atlas = BuildAtlasTexture(spriteNames, rows);
            SaveAtlasPng(atlas);
            SliceAtlasSprites(spriteNames, rows);
            BuildSpriteAsset();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static Texture2D BuildAtlasTexture(string[] spriteNames, int rows)
        {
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
                Color32 tint = SwatchColors.TryGetValue(spriteNames[i], out var c) ? c : new Color32(255, 0, 255, 255);
                DrawCircleSwatch(tex, originX, originY, CellSize, tint);
            }

            tex.Apply(false, false);
            return tex;
        }

        private static void DrawCircleSwatch(Texture2D tex, int originX, int originY, int size, Color32 tint)
        {
            float radius = size * 0.42f;
            float center = size * 0.5f;
            float ringWidth = size * 0.06f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - center;
                    float dy = y + 0.5f - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    Color32 pixel;
                    if (dist <= radius - ringWidth)
                        pixel = tint;
                    else if (dist <= radius)
                        pixel = new Color32(255, 255, 255, 230); // soft white ring border for pop/contrast.
                    else
                        pixel = new Color32(0, 0, 0, 0);

                    tex.SetPixel(originX + x, originY + y, pixel);
                }
            }
        }

        private static void SaveAtlasPng(Texture2D atlas)
        {
            if (!Directory.Exists(AtlasDir))
                Directory.CreateDirectory(AtlasDir);

            // DeleteAsset before rewriting, not just an overwrite+ForceUpdate reimport (confirmed via a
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
