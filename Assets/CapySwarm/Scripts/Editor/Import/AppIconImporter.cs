using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public sealed class AppIconImporter : AssetPostprocessor
    {
        public const string AppIconArtRoot = "Assets/CapySwarm/Content/Art/UI/AppIcons/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(AppIconArtRoot, System.StringComparison.Ordinal))
                return;

            var importer = (TextureImporter)assetImporter;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            settings.textureType = TextureImporterType.Default;
            settings.mipmapEnabled = false;
            settings.alphaIsTransparency = true;
            settings.filterMode = FilterMode.Bilinear;
            settings.wrapMode = TextureWrapMode.Clamp;

            importer.SetTextureSettings(settings);
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
