using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;
using CapySwarm.Rendering;

namespace CapySwarm.Game
{
    /// <summary>
    /// Geometry read from an instantiated arena prefab, expressed in GAMEPLAY PIXELS (the config
    /// <see cref="Instance"/> GameObject itself lives in Unity world units (+Y up, centered) for the
    /// view; only this data is pixel-space.
    /// </summary>
    public sealed class LoadedArena
    {
        public ArenaId Id;

        /// <summary>The instantiated arena root (Unity world, units). Caller owns its lifetime.</summary>
        public GameObject Instance;

        public float WidthPx;
        public float HeightPx;

        /// <summary>Obstacles in gameplay-pixel config space, ready to drop into ArenaConfig.</summary>
        public List<ObstacleConfig> Obstacles = new List<ObstacleConfig>();

        /// <summary>Food spawn markers in gameplay-pixel config space.</summary>
        public List<Vector2> FoodSpawnsPx = new List<Vector2>();

        /// <summary>Bot spawn markers in gameplay-pixel config space.</summary>
        public List<Vector2> BotSpawnsPx = new List<Vector2>();
    }

    /// <summary>
    /// Instantiates an arena prefab and reads its bounds/obstacles/spawn points into a
    /// crosses into the gameplay-pixels layer (see <see cref="ViewScale"/>): every position/radius is
    /// converted units → pixels (× 96) and centered-+Y-up → corner-origin-+Y-down here.
    ///
    /// The loader owns prefab geometry ONLY. Merging in the data-only tuning/roster from
    /// <see cref="ArenaConfigAssembler.Merge"/> — NOT this class.
    /// </summary>
    public static class ArenaLoader
    {
        /// <summary>
        /// Look up <paramref name="id"/>'s prefab in <paramref name="registry"/>, instantiate it, and
        /// read its geometry. Throws if the arena is unregistered or the prefab lacks an
        /// <see cref="ArenaDefinition"/>.
        /// </summary>
        public static LoadedArena Load(ArenaRegistry registry, ArenaId id)
        {
            if (registry == null)
                throw new ArgumentNullException(nameof(registry));

            var prefab = registry.GetPrefab(id);
            if (prefab == null)
                throw new InvalidOperationException(
                    $"ArenaRegistry has no prefab for arena '{id}'.");

            var instance = UnityEngine.Object.Instantiate(prefab);
            instance.name = prefab.name; // strip the "(Clone)" suffix for stable debugging
            return ReadInstance(instance);
        }

        /// <summary>
        /// Read geometry from an already-instantiated arena root. Exposed for tests and for callers
        /// that instantiate the prefab themselves (e.g. parenting it before reading).
        /// </summary>
        public static LoadedArena ReadInstance(GameObject instance)
        {
            if (instance == null)
                throw new ArgumentNullException(nameof(instance));

            var def = instance.GetComponent<ArenaDefinition>();
            if (def == null)
                throw new InvalidOperationException(
                    $"Arena instance '{instance.name}' has no ArenaDefinition on its root.");

            float ppu = ViewScale.PixelsPerUnit;
            Rect bounds = def.WorldBounds; // world units, +Y up
            var root = instance.transform;

            var result = new LoadedArena
            {
                Id = def.Id,
                Instance = instance,
                WidthPx = bounds.width * ppu,
                HeightPx = bounds.height * ppu,
            };

            // Obstacles: scan the whole subtree, convert each to pixel-space config data.
            //
            // INVARIANT (coordinate-space agreement): the conversions below use root-LOCAL space
            // (InverseTransformPoint) — they agree with the WORLD-space conversions in
            // GameContext.UnitsToPx / HerdView.UnitsToPx (same affine map) ONLY while the arena
            // instance root's WORLD transform is identity. That holds iff the Game scene's "World"
            // mount is at world-identity (position zero, rotation identity, scale one) AND this
            // prefab's root is at local-identity (so SetParent(mount, false) preserves it).
            // GameSceneTests.WorldMount_IsAtWorldIdentity and ...ArenaRoot_AfterLoadAndParenting_
            // IsAtWorldIdentity guard this — if either drifts, the local-space and world-space
            // gameplay-pixel conversions diverge and obstacles/spawns land in the wrong place.
            foreach (var obstacle in instance.GetComponentsInChildren<ArenaObstacle>())
            {
                Vector2 configPx = ToConfigPoint(root.InverseTransformPoint(obstacle.transform.position), bounds, ppu);
                result.Obstacles.Add(new ObstacleConfig
                {
                    Id = obstacle.gameObject.name,
                    Type = obstacle.Type,
                    X = configPx.x,
                    Y = configPx.y,
                    Radius = obstacle.EffectiveRadius * ppu,
                });
            }

            foreach (var t in def.GetFoodSpawnPoints())
                result.FoodSpawnsPx.Add(ToConfigPoint(root.InverseTransformPoint(t.position), bounds, ppu));

            foreach (var t in def.GetBotSpawnPoints())
                result.BotSpawnsPx.Add(ToConfigPoint(root.InverseTransformPoint(t.position), bounds, ppu));

            return result;
        }

        // --- unit(+Y up, centered) → gameplay-pixel(corner-origin, +Y down) conversion --------------
        // space) — this call site is root-LOCAL space; see CoordinateMap's doc comment for the
        // identity invariant that makes the two agree.

        private static Vector2 ToConfigPoint(Vector3 localUnits, Rect boundsUnits, float ppu)
            => CoordinateMap.UnitsToPx(new Vector2(localUnits.x, localUnits.y), boundsUnits, ppu);
    }
}
