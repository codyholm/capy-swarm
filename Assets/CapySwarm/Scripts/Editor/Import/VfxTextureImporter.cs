using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public sealed class VfxTextureImporter : AssetPostprocessor
    {
        public const string VfxArtRoot = "Assets/CapySwarm/Content/Art/VFX/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(VfxArtRoot, System.StringComparison.Ordinal))
                return;

            var importer = (TextureImporter)assetImporter;

            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = true;

            CharacterSpriteImporter.ApplyAstcOverride(importer, "iPhone");
            CharacterSpriteImporter.ApplyAstcOverride(importer, "Android");
        }
    }
}
