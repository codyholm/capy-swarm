using UnityEngine;

namespace CapySwarm.Rendering
{
    public static class ViewScale
    {
        /// <summary>
        /// Pixels per Unity world unit. Ties the view layer to the gameplay layer: 96px = 1 unit.
        /// This is the single source of truth for that convention: the Editor importers
        /// (CharacterSpriteImporter.CharacterPixelsPerUnit / ArenaSpriteImporter.ArenaPixelsPerUnit)
        /// and ArenaPrefabBuilder all reference THIS constant. All trace to GameConstants.PlayerBaseline = 96.
        /// </summary>
        public const float PixelsPerUnit = 96f;

        /// <summary>Gameplay pixels → view units.</summary>
        public static float PxToUnits(float px) => px / PixelsPerUnit;

        /// <summary>View units → gameplay pixels.</summary>
        public static float UnitsToPx(float units) => units * PixelsPerUnit;
    }
}
