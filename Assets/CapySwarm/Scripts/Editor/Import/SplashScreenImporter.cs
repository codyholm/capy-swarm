using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public sealed class SplashScreenImporter : AssetPostprocessor
    {
        public const string SplashArtRoot = "Assets/CapySwarm/Content/Art/UI/SplashScreen/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(SplashArtRoot, System.StringComparison.Ordinal))
                return;

            var importer = (TextureImporter)assetImporter;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.mipmapEnabled = false;
            settings.alphaIsTransparency = false;
            settings.filterMode = FilterMode.Bilinear;
            settings.wrapMode = TextureWrapMode.Clamp;

            importer.SetTextureSettings(settings);
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
