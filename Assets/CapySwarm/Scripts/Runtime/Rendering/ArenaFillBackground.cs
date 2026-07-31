using System.Collections.Generic;
using UnityEngine;

namespace CapySwarm.Rendering
{
    // ExecuteAlways: OnDestroy below must free the runtime-created grid/road texture+sprite in the
    // GameController.EnsureArenaFillBackground edit-mode-safe DestroyImmediate path too, not just Play
    // Mode teardown -- without this attribute, Unity doesn't invoke OnDestroy at all outside Play Mode
    // (same reason GlowPanel.cs carries it for its own OnDestroy cleanup).
    [ExecuteAlways]
    /// <summary>Builds a camera-filling arena backdrop from shared colors and tiled sprites.</summary>
    public sealed class ArenaFillBackground : MonoBehaviour
    {
        private const float PPU = ViewScale.PixelsPerUnit;

        /// <summary>Safety budget for a single Tiled SpriteRenderer's per-axis tile count:
        /// Unity's tiled-mesh generator silently fails to build geometry above some undocumented
        /// vertex/index budget rather than throwing -- observed directly in this project at 152x152
        /// tiles (92416 vertices / 138624 indices, Mall's 64px floor tile stretched across the
        /// 101.25-unit default arena) as the logged error "Cannot generate 9 slice most likely because
        /// the size is too big". 32x32 (1024 quads) keeps every chunk over 20x under that observed
        /// failure point regardless of arena size or tile texture resolution -- see
        /// <see cref="ApplyTiled"/>.</summary>
        private const int MaxTilesPerAxis = 32;

        private Rect _boundsUnits;
        private SpriteRenderer _fillRenderer;
        private SpriteRenderer _tileRenderer;
        private SpriteRenderer _gridRenderer;
        private SpriteRenderer _roadRenderer;

        // Populated by ApplyTiled only when a layer's tile count exceeds MaxTilesPerAxis (Mall's floor
        // tile today; any future arena/tile config that crosses the same budget tomorrow) -- empty
        // otherwise, so the overwhelming majority of configs never allocate any of these.
        private readonly List<GameObject> _tileChunks = new List<GameObject>();
        private readonly List<GameObject> _gridChunks = new List<GameObject>();
        private readonly List<GameObject> _roadChunks = new List<GameObject>();

        private Sprite _solidWhiteSprite;

        // Grid/Road textures + sprites are the only assets this component creates itself (Fill reuses
        // the shared _solidWhiteSprite; Tile reuses the caller-supplied tileSprite) -- tracked here so
        // they can be freed on re-config (ApplyTiledTexture) and on teardown (OnDestroy). Never destroy
        // anything else: this component doesn't own it.
        private Texture2D _gridTexture;
        private Sprite _gridSprite;
        private Texture2D _roadTexture;
        private Sprite _roadSprite;

        /// <summary>Must be called once, immediately after AddComponent, before any Configure call.</summary>
        public void Initialize(Rect boundsUnits, Sprite solidWhiteSprite)
        {
            _boundsUnits = boundsUnits;
            _solidWhiteSprite = solidWhiteSprite;

            _fillRenderer = CreateChild("Fill", sortingOrder: -1000);
            _tileRenderer = CreateChild("Tile", sortingOrder: -999);
            _gridRenderer = CreateChild("Grid", sortingOrder: -998);
            _roadRenderer = CreateChild("Road", sortingOrder: -997);

            _tileRenderer.enabled = false;
            _gridRenderer.enabled = false;
            _roadRenderer.enabled = false;
        }

        /// <summary>Frees the runtime-created grid/road textures and sprites (BuildGridTexture/
        /// BuildRoadTexture + the Sprite.Create wrapping them in ApplyTiledTexture) -- Unity does NOT
        /// cascade-destroy these when the GameObject holding the referencing SpriteRenderer is
        /// destroyed, since Sprite.Create/Texture2D are free-standing objects, not scene children.</summary>
        private void OnDestroy()
        {
            DestroyRuntimeObject(_gridSprite);
            DestroyRuntimeObject(_gridTexture);
            DestroyRuntimeObject(_roadSprite);
            DestroyRuntimeObject(_roadTexture);
        }

        /// <summary>Destroys an object this component created itself, the same way GlowPanel.OnDestroy
        /// frees its own runtime material: Destroy defers to end of frame (fine and expected in Play
        /// Mode); DestroyImmediate is required for the free to take effect at all outside Play Mode.
        /// Explicit == null check only (not ?./??): Unity's fake-null doesn't route through those
        /// operators, so they'd miss an already-destroyed-but-not-yet-collected reference.</summary>
        private static void DestroyRuntimeObject(Object obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private SpriteRenderer CreateChild(string name, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            return sr;
        }


        public void Configure(Color fillColor)
        {
            ApplyFill(fillColor);
            _tileRenderer.enabled = false;
            DestroyChunks(_tileChunks);
        }

        public void ConfigureTiled(Color fillColor, Sprite tileSprite, Vector2 tileScale, Color tileModulate)
        {
            ApplyFill(fillColor);

            if (tileSprite == null)
            {
                _tileRenderer.enabled = false;
                DestroyChunks(_tileChunks);
                return;
            }

            ApplyTiled(_tileRenderer, _tileChunks, tileSprite, tileModulate);

            if (tileScale != Vector2.one)
                Debug.LogWarning("ArenaFillBackground.ConfigureTiled: non-unit tileScale requested but " +
                                  "not supported (no call site needs it today) -- rendering at tileScale=1.");
        }

        public void SetGrid(bool enabled, float cellSizePx = 96f, float lineWidthPx = 1f, int majorEvery = 4,
            Color? minorColorOverride = null, Color? majorColorOverride = null)
        {
            _gridRenderer.enabled = enabled;
            if (!enabled)
            {
                DestroyChunks(_gridChunks);
                return;
            }

            Color minor = minorColorOverride ?? GetAutoGridColor(_lastFillColor, 0.08f);
            Color major = majorColorOverride ?? GetAutoGridColor(_lastFillColor, 0.14f);

            var tex = BuildGridTexture(Mathf.Max(8f, cellSizePx), Mathf.Max(0.5f, lineWidthPx), Mathf.Max(1, majorEvery), minor, major);
            ApplyTiledTexture(_gridRenderer, _gridChunks, tex, ref _gridTexture, ref _gridSprite);
        }

        public void SetRoadGrid(bool enabled, float blockSizePx, float roadWidthPx,
            Color? roadColor = null, Color? laneColor = null, Color? centerLaneColor = null, Color? crosswalkColor = null)
        {
            _roadRenderer.enabled = enabled;
            if (!enabled)
            {
                DestroyChunks(_roadChunks);
                return;
            }

            var tex = BuildRoadTexture(
                Mathf.Max(200f, blockSizePx),
                Mathf.Max(80f, roadWidthPx),
                roadColor ?? new Color(0.43f, 0.43f, 0.50f, 1f),
                laneColor ?? new Color(1f, 1f, 1f, 0.35f),
                centerLaneColor ?? new Color(1f, 0.88f, 0.25f, 0.45f),
                crosswalkColor ?? new Color(1f, 1f, 1f, 0.55f));
            ApplyTiledTexture(_roadRenderer, _roadChunks, tex, ref _roadTexture, ref _roadSprite);
        }

        // ======================================================================================
        //  Fill
        // ======================================================================================

        private Color _lastFillColor = Color.black;

        private void ApplyFill(Color color)
        {
            _lastFillColor = color;
            _fillRenderer.sprite = _solidWhiteSprite;
            _fillRenderer.color = color;
            _fillRenderer.transform.localPosition = _boundsUnits.center;
            _fillRenderer.transform.localScale = new Vector3(_boundsUnits.width * PPU, _boundsUnits.height * PPU, 1f);
        }

        // ======================================================================================
        //  Tiled-texture plumbing shared by Grid + Road
        // ======================================================================================

        /// <summary>Re-call safety: SetGrid/SetRoadGrid can run again (e.g. re-Configure), so the
        /// PREVIOUS bake tracked in <paramref name="trackedTexture"/>/<paramref name="trackedSprite"/>
        /// must be freed before the new one replaces it, or each call orphans another texture+sprite.</summary>
        private void ApplyTiledTexture(SpriteRenderer renderer, List<GameObject> chunks, Texture2D tex, ref Texture2D trackedTexture, ref Sprite trackedSprite)
        {
            DestroyRuntimeObject(trackedSprite);
            DestroyRuntimeObject(trackedTexture);

            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), PPU,
                0, SpriteMeshType.FullRect);
            ApplyTiled(renderer, chunks, sprite, Color.white);

            trackedTexture = tex;
            trackedSprite = sprite;
        }

        // ======================================================================================
        //  Chunked tiling -- shared by Tile/Grid/Road
        // ======================================================================================

        /// <summary>Assigns <paramref name="sprite"/> across the full arena bounds as a Tiled layer on
        /// <paramref name="anchor"/>, chunking into multiple bounded child SpriteRenderers instead of
        /// one when the naive single-renderer tile count would exceed <see cref="MaxTilesPerAxis"/>.
        /// The common case (every arena's Grid/Road bake, and every tile sprite except Mall's undersized
        /// floor tile) fits in one renderer and takes the same direct assignment ConfigureTiled/
        /// ApplyTiledTexture made before this method existed -- <paramref name="chunks"/> stays empty.</summary>
        private void ApplyTiled(SpriteRenderer anchor, List<GameObject> chunks, Sprite sprite, Color tint)
        {
            DestroyChunks(chunks);

            Vector2 tileSize = sprite.bounds.size;
            int tilesX = tileSize.x > 0f ? Mathf.CeilToInt(_boundsUnits.width / tileSize.x) : 1;
            int tilesY = tileSize.y > 0f ? Mathf.CeilToInt(_boundsUnits.height / tileSize.y) : 1;

            if (tilesX <= MaxTilesPerAxis && tilesY <= MaxTilesPerAxis)
            {
                anchor.sprite = sprite;
                anchor.drawMode = SpriteDrawMode.Tiled;
                anchor.size = _boundsUnits.size;
                anchor.color = tint;
                anchor.transform.localPosition = _boundsUnits.center;
                anchor.enabled = true;
                return;
            }

            // Over budget: a single renderer this size would ask Unity's tiled-mesh generator for more
            // geometry than it can build (see MaxTilesPerAxis's doc) and silently fail to render rather
            // than throwing. Split into a grid of child renderers, each <= MaxTilesPerAxis tiles per
            // side, so no single Tiled mesh ever approaches that budget. Every chunk width/height is an
            // exact tile-size multiple except the last row/column, so interior seams land exactly on a
            // tile boundary -- only the arena's own outer edge can overhang by a partial tile, the same
            // overhang Unity's Continuous tiling already allowed there before this fix (bounds are
            // rarely an exact multiple of tile size). Seam-freedom verified analytically (this reasoning)
            // and manually (real-render screenshots, both Mall's subtle floor tile and Backrooms' bolder
            // carpet pattern, no visible discontinuity at any chunk boundary) -- not yet pinned by an
            // automated capture-diff test.
            anchor.enabled = false;
            anchor.sprite = null;

            int chunkCols = Mathf.CeilToInt((float)tilesX / MaxTilesPerAxis);
            int chunkRows = Mathf.CeilToInt((float)tilesY / MaxTilesPerAxis);
            float chunkWidthUnits = MaxTilesPerAxis * tileSize.x;
            float chunkHeightUnits = MaxTilesPerAxis * tileSize.y;

            for (int row = 0; row < chunkRows; row++)
            {
                float chunkBottom = _boundsUnits.yMin + (row * chunkHeightUnits);
                float chunkHeight = Mathf.Min(chunkHeightUnits, _boundsUnits.yMax - chunkBottom);
                for (int col = 0; col < chunkCols; col++)
                {
                    float chunkLeft = _boundsUnits.xMin + (col * chunkWidthUnits);
                    float chunkWidth = Mathf.Min(chunkWidthUnits, _boundsUnits.xMax - chunkLeft);

                    var go = new GameObject($"{anchor.name}Chunk_{row}_{col}");
                    go.transform.SetParent(transform, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = anchor.sortingOrder;
                    sr.sprite = sprite;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.size = new Vector2(chunkWidth, chunkHeight);
                    sr.color = tint;
                    sr.transform.localPosition = new Vector3(chunkLeft + (chunkWidth * 0.5f), chunkBottom + (chunkHeight * 0.5f), 0f);
                    sr.enabled = true; // matches the sibling "fits" branch above -- explicit, though a fresh SpriteRenderer already defaults to enabled.
                    chunks.Add(go);
                }
            }
        }

        /// <summary>Destroys chunk GameObjects created by a previous over-budget ApplyTiled call (re-call
        /// safety, same rationale as ApplyTiledTexture's tracked-sprite/texture cleanup above). Not
        /// needed for final teardown -- chunks are ordinary children of this component's own transform,
        /// so OnDestroy's DestroyImmediate on the root already cascades to them like any other child.</summary>
        private static void DestroyChunks(List<GameObject> chunks)
        {
            for (int i = 0; i < chunks.Count; i++)
                DestroyRuntimeObject(chunks[i]);
            chunks.Clear();
        }

        // ======================================================================================
        //  Grid texture bake
        // ======================================================================================

        private static Texture2D BuildGridTexture(float cellSizePx, float lineWidthPx, int majorEvery, Color minor, Color major)
        {
            int texSize = Mathf.Max(8, Mathf.RoundToInt(cellSizePx * majorEvery));
            var pixels = new Color32[texSize * texSize];
            var minor32 = (Color32)minor;
            var major32 = (Color32)major;
            var clear = new Color32(0, 0, 0, 0);
            float half = lineWidthPx / 2f;

            for (int y = 0; y < texSize; y++)
            {
                bool onH = DistanceToNearestMultiple(y, cellSizePx) <= half;
                bool majorH = onH && IsMajorLine(y, cellSizePx, majorEvery);
                for (int x = 0; x < texSize; x++)
                {
                    bool onV = DistanceToNearestMultiple(x, cellSizePx) <= half;
                    if (!onV && !onH) { pixels[(y * texSize) + x] = clear; continue; }

                    bool majorV = onV && IsMajorLine(x, cellSizePx, majorEvery);
                    pixels[(y * texSize) + x] = (majorV || majorH) ? major32 : minor32;
                }
            }

            var tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                name = "ArenaFillBackground_Grid"
            };
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false);
            return tex;
        }

        // ======================================================================================
        //  Road texture bake (Ohio only)
        // ======================================================================================

        private static Texture2D BuildRoadTexture(float blockSizePx, float roadWidthPx,
            Color roadColor, Color laneColor, Color centerLaneColor, Color crosswalkColor)
        {
            int texSize = Mathf.Max(8, Mathf.RoundToInt(blockSizePx));
            var pixels = new Color32[texSize * texSize];
            var clear = new Color32(0, 0, 0, 0);
            var road32 = (Color32)roadColor;
            var lane32 = (Color32)laneColor;
            var center32 = (Color32)centerLaneColor;
            var crosswalk32 = (Color32)crosswalkColor;

            const float laneLineWidthPx = 5f;
            const float dashLengthPx = 44f;
            const float dashGapPx = 28f;
            const float crosswalkStripeWidthPx = 14f;
            const float crosswalkStripeGapPx = 10f;

            float halfRoad = roadWidthPx / 2f;
            float halfLane = laneLineWidthPx / 2f;

            for (int y = 0; y < texSize; y++)
            {
                float distY = DistanceToNearestMultiple(y, blockSizePx);
                bool onHRoad = distY <= halfRoad;
                bool onHCenterLane = distY <= halfLane;

                for (int x = 0; x < texSize; x++)
                {
                    float distX = DistanceToNearestMultiple(x, blockSizePx);
                    bool onVRoad = distX <= halfRoad;
                    bool onVCenterLane = distX <= halfLane;

                    if (!onVRoad && !onHRoad) { pixels[(y * texSize) + x] = clear; continue; }

                    // Intersection square: simplified crosswalk striping (see class doc).
                    if (onVRoad && onHRoad)
                    {
                        bool horizontalStripe = IsDashOn(y, crosswalkStripeWidthPx, crosswalkStripeGapPx);
                        pixels[(y * texSize) + x] = horizontalStripe ? crosswalk32 : road32;
                        continue;
                    }

                    if (onVRoad)
                    {
                        // Vertical road strip: dashed center lane runs along Y.
                        pixels[(y * texSize) + x] = onVCenterLane && IsDashOn(y, dashLengthPx, dashGapPx) ? center32 : road32;
                        continue;
                    }

                    // Horizontal road strip: dashed lane runs along X.
                    pixels[(y * texSize) + x] = onHCenterLane && IsDashOn(x, dashLengthPx, dashGapPx) ? lane32 : road32;
                }
            }

            var tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                name = "ArenaFillBackground_Road"
            };
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false);
            return tex;
        }

        private static bool IsDashOn(int coord, float dashLength, float dashGap)
        {
            float period = dashLength + dashGap;
            float pos = coord % period;
            if (pos < 0f) pos += period;
            return pos < dashLength;
        }

        // ======================================================================================
        //  Shared helpers
        // ======================================================================================

        /// <summary>Distance (px) from an integer coordinate to the nearest multiple of
        /// <paramref name="period"/>, wrapping correctly at 0/period so a texture built at exactly
        /// N periods tiles seamlessly (the wrap-adjacent multiple is exactly as "near" as the one
        /// inside the tile).</summary>
        private static float DistanceToNearestMultiple(int coord, float period)
        {
            float mod = coord % period;
            if (mod < 0f) mod += period;
            return Mathf.Min(mod, period - mod);
        }

        private static bool IsMajorLine(int coord, float cellSize, int majorEvery)
        {
            int index = Mathf.RoundToInt(coord / cellSize);
            int mod = index % majorEvery;
            if (mod < 0) mod += majorEvery;
            return mod == 0;
        }

        private static Color GetAutoGridColor(Color baseColor, float alpha)
        {
            float luminance = (baseColor.r * 0.299f) + (baseColor.g * 0.587f) + (baseColor.b * 0.114f);
            return luminance >= 0.5f ? new Color(0f, 0f, 0f, alpha) : new Color(1f, 1f, 1f, alpha);
        }
    }
}
