using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    [DisallowMultipleComponent]
    public sealed class ArenaDefinition : MonoBehaviour
    {
        public const string SpawnPointsChildName = "SpawnPoints";
        public const string FoodSpawnPrefix = "FoodSpawn";
        public const string BotSpawnPrefix = "BotSpawn";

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

        /// <summary>Transforms of every <c>FoodSpawn*</c> child under <c>SpawnPoints</c>.</summary>
        public List<Transform> GetFoodSpawnPoints() => ScanSpawnPoints(FoodSpawnPrefix);

        /// <summary>Transforms of every <c>BotSpawn*</c> child under <c>SpawnPoints</c>.</summary>
        public List<Transform> GetBotSpawnPoints() => ScanSpawnPoints(BotSpawnPrefix);

        private List<Transform> ScanSpawnPoints(string namePrefix)
        {
            var result = new List<Transform>();
            var spawnRoot = transform.Find(SpawnPointsChildName);
            if (spawnRoot == null)
                return result;

            foreach (Transform child in spawnRoot)
            {
                if (child.name.StartsWith(namePrefix, System.StringComparison.Ordinal))
                    result.Add(child);
            }
            return result;
        }
    }
}
