using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    [DisallowMultipleComponent]
    public sealed class ArenaDefinition : MonoBehaviour
    {
        /// <summary>Default world bounds: 9720px ÷ 96 PPU = 101.25 units square, centered on origin.</summary>
        public static readonly Rect DefaultWorldBoundsUnits =
            new Rect(-50.625f, -50.625f, 101.25f, 101.25f);

        [SerializeField] private ArenaId _id = ArenaId.Mall;

        [Tooltip("Authored, fixed arena bounds in WORLD UNITS (centered on origin). Default 101.25² " +
                 "= 9720px ÷ 96 PPU. The loader converts to gameplay pixels.")]
        [SerializeField] private Rect _worldBounds = new Rect(-50.625f, -50.625f, 101.25f, 101.25f);

        public ArenaId Id => _id;

        /// <summary>Arena bounds in WORLD UNITS, centered on the prefab origin (+Y up).</summary>
        public Rect WorldBounds => _worldBounds;
    }
}
