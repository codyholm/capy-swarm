using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    /// <summary>
    /// Bakes the two white alpha masks used by the runtime rank badge. The PNG is overwritten in
    /// place so any scene references to its sprite sub-assets retain the texture asset's GUID.
    /// </summary>
    public static class RankBadgeSpriteGenerator
    {
        internal const string AtlasDirectory = "Assets/CapySwarm/Content/Art/UI/Rank";
        internal const string AtlasPath = AtlasDirectory + "/RankBadgeHex.png";
        internal const string SolidSpriteName = "rank_hex_solid";
        internal const string GlowSpriteName = "rank_hex_glow";

        private const int SliceSize = 256;
        private const int AtlasWidth = SliceSize * 2;
        private const int AtlasHeight = SliceSize;
        private const float SolidRadius = 116f;
        private const float GlowRadius = 96f;
        private const float GlowFalloff = 32f;
        private const float SqrtThree = 1.7320508f;

        [MenuItem("CapySwarm/Theme/Generate Rank Badge Sprites")]
        public static void GenerateMenu()
        {
            GenerateAllInternal();
            Debug.Log("RankBadgeSpriteGenerator: regenerated RankBadgeHex.png.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void GenerateAll()
        {
            int exitCode = 1;
            try
            {
                GenerateAllInternal();
                Console.WriteLine("rank_badge_sprite_generator: OK");
                exitCode = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"RankBadgeSpriteGenerator.GenerateAll failed: {ex}");
                Console.WriteLine($"rank_badge_sprite_generator: FAIL — {ex.Message}");
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        internal static void GenerateAllInternal()
        {
            Texture2D atlas = BuildAtlasTexture();
            try
            {
                if (!Directory.Exists(AtlasDirectory))
                    Directory.CreateDirectory(AtlasDirectory);

                File.WriteAllBytes(AtlasPath, atlas.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(atlas);
            }

            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
            ConfigureImporter();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static Texture2D BuildAtlasTexture()
        {
            var atlas = new Texture2D(AtlasWidth, AtlasHeight, TextureFormat.RGBA32, false, false)
            {
                name = "RankBadgeHex"
            };
            var pixels = new Color32[AtlasWidth * AtlasHeight];

            for (int y = 0; y < SliceSize; y++)
            {
                for (int x = 0; x < SliceSize; x++)
                {
                    float localX = x + 0.5f - SliceSize * 0.5f;
                    float localY = y + 0.5f - SliceSize * 0.5f;

                    float solidDistance = SignedDistanceToFlatTopHex(localX, localY, SolidRadius);
                    byte solidAlpha = ToAlpha(Mathf.Clamp01(0.5f - solidDistance));
                    pixels[y * AtlasWidth + x] = new Color32(255, 255, 255, solidAlpha);

                    float glowDistance = SignedDistanceToFlatTopHex(localX, localY, GlowRadius);
                    float glowAlpha = GlowAlpha(glowDistance);
                    pixels[y * AtlasWidth + SliceSize + x] =
                        new Color32(255, 255, 255, ToAlpha(glowAlpha));
                }
            }

            atlas.SetPixels32(pixels);
            atlas.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return atlas;
        }

        private static float SignedDistanceToFlatTopHex(float x, float y, float radius)
        {
            float absX = Mathf.Abs(x);
            float absY = Mathf.Abs(y);
            float halfHeight = SqrtThree * radius * 0.5f;

            float verticalSide = absX - radius;
            float horizontalSide = absY - halfHeight;
            float diagonalSide = (SqrtThree * absX + absY - SqrtThree * radius) * 0.5f;
            return Mathf.Max(verticalSide, Mathf.Max(horizontalSide, diagonalSide));
        }

        private static float GlowAlpha(float signedDistance)
        {
            if (signedDistance <= 0f)
                return 1f;

            float t = Mathf.Clamp01(signedDistance / GlowFalloff);
            float smoothT = t * t * (3f - 2f * t);
            return 1f - smoothT;
        }

        private static byte ToAlpha(float alpha)
            => (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);

        private static void ConfigureImporter()
        {
            var importer = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException($"RankBadgeSpriteGenerator: no texture importer for {AtlasPath}.");

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = 100f;

#pragma warning disable CS0618 // SpriteMetaData/spritesheet remains Unity's direct scripted slicing API.
            importer.spritesheet = new[]
            {
                CreateSlice(SolidSpriteName, x: 0),
                CreateSlice(GlowSpriteName, x: SliceSize),
            };
#pragma warning restore CS0618

            importer.SaveAndReimport();
        }

#pragma warning disable CS0618 // SpriteMetaData remains Unity's direct scripted slicing API.
        private static SpriteMetaData CreateSlice(string name, int x)
        {
            return new SpriteMetaData
            {
                name = name,
                rect = new Rect(x, 0, SliceSize, SliceSize),
                alignment = (int)SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
            };
        }
#pragma warning restore CS0618
    }
}
