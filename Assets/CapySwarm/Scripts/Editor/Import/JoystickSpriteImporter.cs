using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public sealed class JoystickSpriteImporter : AssetPostprocessor
    {
        public const string JoystickArtRoot = "Assets/CapySwarm/Content/Art/UI/Joystick/";
        public const float JoystickPixelsPerUnit = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(JoystickArtRoot, System.StringComparison.Ordinal))
                return;

            var importer = (TextureImporter)assetImporter;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = JoystickPixelsPerUnit;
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
