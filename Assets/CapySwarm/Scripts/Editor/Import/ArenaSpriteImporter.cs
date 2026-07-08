using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public sealed class ArenaSpriteImporter : AssetPostprocessor
    {
        public const string ArenaArtRoot = "Assets/CapySwarm/Content/Art/Arenas/";
        // Single source of truth: the runtime view/gameplay seam constant (Rendering.ViewScale).
        public const float ArenaPixelsPerUnit = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArenaArtRoot, System.StringComparison.Ordinal))
                return;

            var importer = (TextureImporter)assetImporter;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = ArenaPixelsPerUnit;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.mipmapEnabled = false;
            settings.filterMode = FilterMode.Bilinear;
            settings.wrapMode = IsTilingFloor(assetPath)
                ? TextureWrapMode.Repeat
                : TextureWrapMode.Clamp;

            importer.SetTextureSettings(settings);

            ApplyAstcOverride(importer, "iPhone");
            ApplyAstcOverride(importer, "Android");
        }

        // The mall/ohio floor tiles are drawn as a Tiled SpriteRenderer sized to arena bounds, so
        // their texture must repeat seamlessly. Props are discrete and clamp.
        private static bool IsTilingFloor(string path)
            => path.IndexOf("floor_tile", System.StringComparison.OrdinalIgnoreCase) >= 0;

        private static void ApplyAstcOverride(TextureImporter importer, string platform)
        {
            var ps = importer.GetPlatformTextureSettings(platform);
            ps.overridden = true;
            ps.format = TextureImporterFormat.ASTC_6x6;
            ps.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(ps);
        }
    }
}
