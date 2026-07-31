using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public sealed class JoystickSpriteImporter : AssetPostprocessor
    {
        public const string JoystickArtRoot = "Assets/ThirdParty/VirtualJoystick/Skins/";
        public const float JoystickPixelsPerUnit = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        // Existing textures only re-run this postprocessor in warm Libraries when its version
        // changes. Bump this after changing the governed root or preset.
        public override uint GetVersion()
        {
            return 1;
        }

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
