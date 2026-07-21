namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Rendering;

    /// <summary>
    /// ArenaFillBackground.BuildGridTexture/BuildRoadTexture
    /// each bake a runtime Texture2D, and ApplyTiledTexture wraps it in a runtime Sprite.Create, but
    /// neither was ever freed: GameController.EnsureArenaFillBackground destroys the GameObject on every
    /// round restart (DestroyImmediate, edit-mode safe -- same pattern RoundFlowOrchestrator uses for
    /// the arena instance itself) while the grid/road texture+sprite it created lived on as orphaned
    /// native objects (~1MB grid-only arenas, ~4.5MB Ohio grid+road, PER RESTART). Pins both fix paths:
    /// OnDestroy frees the runtime-created assets, and ApplyTiledTexture frees the PREVIOUS bake before
    /// installing a replacement (SetGrid/SetRoadGrid re-call safety). Does NOT cover Fill/Tile: those
    /// reuse caller-supplied sprites (_solidWhiteSprite / tileSprite) that this component must never own.
    /// </summary>
    [TestFixture]
    public sealed class ArenaFillBackgroundTests
    {
        private const string SolidWhiteSpritePath = "Assets/CapySwarm/Content/Art/Arenas/Shared/solid_white.png";

        private GameObject _instance;

        [TearDown]
        public void TearDown()
        {
            if (_instance != null)
            {
                Object.DestroyImmediate(_instance);
                _instance = null;
            }
        }

        private ArenaFillBackground BuildComponent(out Sprite solidWhiteSprite)
        {
            solidWhiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SolidWhiteSpritePath);
            Assert.IsNotNull(solidWhiteSprite, $"solid_white sprite not found at {SolidWhiteSpritePath} (run ArenaSharedAssets bake).");

            _instance = new GameObject("ArenaFillBackground");
            var component = _instance.AddComponent<ArenaFillBackground>();
            component.Initialize(new Rect(-5f, -5f, 10f, 10f), solidWhiteSprite);
            return component;
        }

        private static SpriteRenderer FindChildRenderer(ArenaFillBackground component, string childName)
        {
            var child = component.transform.Find(childName);
            Assert.IsNotNull(child, $"ArenaFillBackground must create a '{childName}' child.");
            return child.GetComponent<SpriteRenderer>();
        }

        [Test]
        public void OnDestroy_FreesRuntimeCreatedGridAndRoadAssets_ButNotSharedFillSprite()
        {
            var component = BuildComponent(out Sprite solidWhiteSprite);
            component.Configure(Color.black);
            component.SetGrid(true);
            component.SetRoadGrid(true, blockSizePx: 960f, roadWidthPx: 192f);

            var gridSprite = FindChildRenderer(component, "Grid").sprite;
            var roadSprite = FindChildRenderer(component, "Road").sprite;
            Assert.IsNotNull(gridSprite, "SetGrid(true) must assign a runtime sprite to the Grid renderer.");
            Assert.IsNotNull(roadSprite, "SetRoadGrid(true, ...) must assign a runtime sprite to the Road renderer.");
            var gridTexture = gridSprite.texture;
            var roadTexture = roadSprite.texture;

            Object.DestroyImmediate(_instance);
            _instance = null;

            Assert.IsTrue(gridSprite == null, "OnDestroy must free the runtime-created Grid sprite.");
            Assert.IsTrue(gridTexture == null, "OnDestroy must free the runtime-created Grid texture.");
            Assert.IsTrue(roadSprite == null, "OnDestroy must free the runtime-created Road sprite.");
            Assert.IsTrue(roadTexture == null, "OnDestroy must free the runtime-created Road texture.");
            Assert.IsFalse(solidWhiteSprite == null,
                "the shared solid_white sprite is caller-owned and must survive ArenaFillBackground teardown.");
        }

        [Test]
        public void SetGrid_CalledAgain_FreesThePreviousBakeInsteadOfOrphaningIt()
        {
            var component = BuildComponent(out _);
            component.Configure(Color.black);
            component.SetGrid(true, cellSizePx: 96f, majorEvery: 4);

            var firstSprite = FindChildRenderer(component, "Grid").sprite;
            var firstTexture = firstSprite.texture;

            component.SetGrid(true, cellSizePx: 64f, majorEvery: 2); // different bake -> re-config, not first-time.

            Assert.IsTrue(firstSprite == null, "re-calling SetGrid must free the previous bake's sprite, not orphan it.");
            Assert.IsTrue(firstTexture == null, "re-calling SetGrid must free the previous bake's texture, not orphan it.");

            var secondSprite = FindChildRenderer(component, "Grid").sprite;
            Assert.IsNotNull(secondSprite, "the replacement bake must still be assigned to the Grid renderer.");
            Assert.AreNotSame(firstSprite, secondSprite, "the replacement must be a genuinely new sprite, not the freed one reused.");
        }

        /// <summary>
        /// Regression pin: Mall's 64px floor tile, applied as ONE Tiled SpriteRenderer across
        /// the arena's real 101.25-unit WorldBounds, asks Unity's tiled-mesh generator for 152x152 =
        /// 23104 quads (92416 vertices / 138624 indices) -- observed to fail during a real (non
        /// -nographics) render with "Cannot generate 9 slice most likely because the size is too big",
        /// silently leaving the floor layer unrendered. Exercises the exact production config
        /// (GameController.EnsureArenaFillBackground's Mall case) and asserts every SpriteRenderer this
        /// component actually enables stays far under that observed failure point, so the explosion
        /// class can't return silently for Mall or any future arena/tile config that crosses it.
        /// </summary>
        [Test]
        public void ConfigureTiled_MallFloorTileAtRealArenaBounds_NoRendererApproachesTheTiledMeshBudget()
        {
            const string mallFloorTilePath = "Assets/CapySwarm/Content/Art/Arenas/Mall/Textures/mall_floor_tile.png";
            Sprite mallFloorTile = AssetDatabase.LoadAssetAtPath<Sprite>(mallFloorTilePath);
            Assert.IsNotNull(mallFloorTile, $"mall floor tile sprite not found at {mallFloorTilePath}.");

            Sprite solidWhiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SolidWhiteSpritePath);
            Assert.IsNotNull(solidWhiteSprite, $"solid_white sprite not found at {SolidWhiteSpritePath} (run ArenaSharedAssets bake).");

            _instance = new GameObject("ArenaFillBackground");
            var component = _instance.AddComponent<ArenaFillBackground>();
            component.Initialize(ArenaDefinition.DefaultWorldBoundsUnits, solidWhiteSprite);
            component.ConfigureTiled(new Color(0.06f, 0.18f, 0.20f, 1f), mallFloorTile, Vector2.one,
                new Color(1f, 1f, 1f, 0.78f));

            // >20x under the observed 23104-quad failure; matches this fix's chunking budget with
            // headroom, without coupling the test to that private implementation constant.
            const int safeQuadCeiling = 4096;

            var renderers = component.GetComponentsInChildren<SpriteRenderer>(includeInactive: true);

            // Initialize always creates 4 base children (Fill/Tile/Grid/Road) regardless of this fix,
            // so renderers.Length alone doesn't discriminate old vs. new behavior -- the OLD code (one
            // oversized Tile renderer) and the FIXED code both have renderers.Length > 1. What actually
            // distinguishes them is how many of those renderers are ENABLED and Tiled: the old code
            // enables exactly one (the Tile renderer itself, oversized); the fix disables it and enables
            // several bounded chunk renderers instead.
            Vector2 tileSizeUnits = mallFloorTile.bounds.size;
            int enabledTiledRenderers = 0;
            foreach (var sr in renderers)
            {
                if (!sr.enabled || sr.drawMode != SpriteDrawMode.Tiled)
                    continue;

                enabledTiledRenderers++;
                int quadCount = Mathf.CeilToInt(sr.size.x / tileSizeUnits.x) * Mathf.CeilToInt(sr.size.y / tileSizeUnits.y);
                Assert.LessOrEqual(quadCount, safeQuadCeiling,
                    $"renderer '{sr.name}' would ask Unity's tiled-mesh generator for {quadCount} quads -- must chunk further.");
            }

            Assert.Greater(enabledTiledRenderers, 1,
                "this config must chunk into more than one enabled Tiled renderer -- the old code used exactly one, which is what actually overflowed the tiled-mesh budget.");
        }
    }
}
