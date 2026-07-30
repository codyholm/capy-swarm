using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    /// <summary>
    /// Enforces the character sprite-import convention. Applies to every texture under
    /// <c>Assets/CapySwarm/Content/Art/Characters/**</c> and NOTHING else — pickup/arena/UI art get their own
    /// importers.
    ///
    /// The preset supports both character-frame contracts:
    /// player frames keep a fixed 64x64 presentation canvas with grounded feet, while enemy frames
    /// keep their per-direction tight canvas. Both families share these import settings:
    ///   • Texture Type = Sprite (Single)     — one sprite per PNG (frames are separate files).
    ///   • Pixels Per Unit = 96               — the fixed import-time ratio (matches
    ///                                          <c>ViewScale.PixelsPerUnit</c>); not derived from,
    ///                                          and no longer coincident with, any character's
    ///                                          rendered width, which varies per species/skin.
    ///   • Pivot = Bottom-Center              — reproduces the "feet stay anchored, headroom varies"
    ///                                          padding rule; differing frame heights within a
    ///                                          direction no longer jitter.
    ///   • Filter = Point, no mipmaps         — character art is small pixel art rendered well above
    ///                                          native size at the gameplay zoom; bilinear smears the
    ///                                          non-integer upscale into a soft blur, point keeps
    ///                                          pixels crisp.
    ///   • Full-rect mesh                     — keeps <c>Sprite.rect</c> == the full texture rect.
    ///                                          Enemy gameplay footprints measure that rect; player
    ///                                          sets provide their authored gameplay footprint.
    ///   • iOS + Android override = RGBA32    — block compression visibly smears small high-contrast
    ///                                          sprites, and a full species' frame set is under half
    ///                                          a megabyte, so the VRAM cost of uncompressed is
    ///                                          negligible. (Arena/pickup/UI importers keep ASTC —
    ///                                          their textures are large enough for it to matter.)
    ///
    /// SILENT-KILLER NOTE: PPU/pivot drift detunes
    /// formation-footprint spacing with NO runtime error. This postprocessor re-applies the preset on
    /// every (re)import so an inspector edit can't silently drift it; the EditMode import validator
    /// (CharacterImportValidatorTests) asserts the settings landed.
    /// </summary>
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
