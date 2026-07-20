using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public sealed class CharacterSpriteImporter : AssetPostprocessor
    {
        // Only these textures are governed by this importer.
        public const string CharacterArtRoot = "Assets/CapySwarm/Content/Art/Characters/";

        // Single source of truth: the runtime view/gameplay seam constant (Rendering.ViewScale).
        public const float CharacterPixelsPerUnit = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        // Already-imported textures only re-run an AssetPostprocessor when its version changes, so
        // a preset edit here silently leaves every cached Library (editor, CI, other lanes) on the
        // OLD settings until someone reimports by hand. Bump this with every preset change.
        public override uint GetVersion()
        {
            return 2;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(CharacterArtRoot, System.StringComparison.Ordinal))
                return;

            var importer = (TextureImporter)assetImporter;

            // Read-modify-write the full settings struct so spriteAlignment (which has no discrete
            // TextureImporter property) is set consistently with the other fields.
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = CharacterPixelsPerUnit;
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.mipmapEnabled = false;
            settings.filterMode = FilterMode.Point;
            settings.wrapMode = TextureWrapMode.Clamp;

            importer.SetTextureSettings(settings);

            ApplyUncompressedOverride(importer, "iPhone");
            ApplyUncompressedOverride(importer, "Android");
        }

        // Characters only — the other importers (arena/pickup/UI/VFX) keep ApplyAstcOverride below:
        // their textures are large enough for block compression to pay for itself.
        private static void ApplyUncompressedOverride(TextureImporter importer, string platform)
        {
            var ps = importer.GetPlatformTextureSettings(platform);
            ps.overridden = true;
            ps.format = TextureImporterFormat.RGBA32;
            ps.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(ps);
        }

        internal static void ApplyAstcOverride(TextureImporter importer, string platform)
        {
            var ps = importer.GetPlatformTextureSettings(platform);
            ps.overridden = true;
            ps.format = TextureImporterFormat.ASTC_6x6;
            ps.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(ps);
        }
    }
}
