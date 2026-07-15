using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public sealed class PickupSpriteImporter : AssetPostprocessor
    {
        public const string PickupArtRoot = "Assets/CapySwarm/Content/Art/Pickups/";
        public const float PickupPixelsPerUnit = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(PickupArtRoot, System.StringComparison.Ordinal))
                return;

            var importer = (TextureImporter)assetImporter;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = PickupPixelsPerUnit;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.mipmapEnabled = false;
            settings.filterMode = FilterMode.Bilinear;
            settings.wrapMode = TextureWrapMode.Clamp;

            importer.SetTextureSettings(settings);

            CharacterSpriteImporter.ApplyAstcOverride(importer, "iPhone");
            CharacterSpriteImporter.ApplyAstcOverride(importer, "Android");
        }
    }
}
