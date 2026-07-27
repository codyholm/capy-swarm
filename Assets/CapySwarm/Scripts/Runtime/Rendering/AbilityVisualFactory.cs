using UnityEngine;

namespace CapySwarm.Rendering
{
    /// <summary>
    /// Procedurally-baked, statically-cached soft-circle/ring sprites shared by every
    /// ability visual (<c>AbilitySystem</c>'s <c>Create*Visual</c>/<c>Add*Effect</c> bodies) AND
    /// <c>HerdView</c>'s BubbleGuard shield-charge display. Lives in <c>CapySwarm.Rendering</c>
    /// (not <c>CapySwarm.Game.Abilities</c>) specifically so both call sites can reach it without an
    /// awkward cross-namespace dependency — everything still compiles into the one
    /// <c>CapySwarm.Runtime</c> assembly, so this is an organizational choice, not a hard boundary.
    ///
    /// WHY PROCEDURAL: <c>AbilitySystem</c> is a plain C# class with no MonoBehaviour
    /// or scene presence, so it cannot reach <c>AssetDatabase</c> (Editor-only) or a
    /// <c>Resources/</c> folder (none exists in this project) to load the literal <c>glow.png</c>
    /// asset at runtime. Rather than plumb new scene-serialized references through for a visual
    /// pass, this factory reuses <c>PickupAssetBuilder.BakeGlowTexture</c>'s EXACT formula (64×64,
    /// radius 30, alpha = (1 - dist/radius)^1.5) at runtime instead of import-time — the same math
    /// already established for pickup glow, just generated lazily in memory instead of baked to disk.
    /// Built ONCE per process and cached; Unity's overridden <c>UnityEngine.Object == null</c> check
    /// makes the lazy rebuild self-healing across scene/domain reloads (a destroyed-but-not-explicitly-
    /// nulled reference correctly re-triggers the build).
    /// </summary>
    public static class AbilityVisualFactory
    {
        private const int TextureSize = 64;
        private const float TextureRadius = 30f; // PickupAssetBuilder.BakeGlowTexture value
        private const float SpritePixelsPerUnit = TextureSize;

        private static Sprite _softCircleSprite;
        private static Sprite _ringSprite;
        private static Sprite _hazardRingSprite;
        private static Sprite _sparkSprite;

        /// <summary>Filled, soft-edged radial-gradient circle (matching
        /// <c>PickupAssetBuilder.BakeGlowTexture</c> formula) — used for zone tints
        /// (MudPuddle/PicnicPatch) and as the faint "fill" layer under pulse rings.</summary>
        public static Sprite SoftCircleSprite => _softCircleSprite != null ? _softCircleSprite : (_softCircleSprite = BuildSoftCircleSprite());

        /// <summary>Hollow annulus (outer band only) — used for HerdRoar's expanding pulse ring,
        /// BubbleGuard's break-pop ring, and the BubbleGuard shield-charge bubbles.</summary>
        public static Sprite RingSprite => _ringSprite != null ? _ringSprite : (_ringSprite = BuildRingSprite());

        /// <summary>Same band geometry as <see cref="RingSprite"/> but with evenly-spaced radial
        /// notches cut out of it — a boundary that still reads as "danger ring, not a plain circle" in
        /// greyscale, so a hazard's edge never depends on hue alone to be legible.</summary>
        public static Sprite HazardRingSprite => _hazardRingSprite != null ? _hazardRingSprite : (_hazardRingSprite = BuildHazardRingSprite());

        /// <summary>Small four-point star — a compact impact/expiry accent (e.g. Thunder Lash's strike
        /// flare) distinct in silhouette from the round pickup/zone glyphs above.</summary>
        public static Sprite SparkSprite => _sparkSprite != null ? _sparkSprite : (_sparkSprite = BuildSparkSprite());

        /// <summary>
        /// Scales <paramref name="renderer"/>'s transform so its sprite renders at exactly
        /// <paramref name="radiusUnits"/> world-unit radius, regardless of which sprite (procedural or
        /// a real imported asset, e.g. the reused food icon) is assigned — normalizes against the
        /// sprite's own baked <see cref="Sprite.bounds"/> rather than assuming a fixed PPU/pivot.
        /// </summary>
        public static void ScaleSpriteToRadius(SpriteRenderer renderer, float radiusUnits)
        {
            if (renderer == null || renderer.sprite == null)
                return;

            Vector2 native = renderer.sprite.bounds.size;
            float nativeRadius = Mathf.Max(native.x, native.y) * 0.5f;
            if (nativeRadius <= 0.0001f)
                return;

            float scale = radiusUnits / nativeRadius;
            renderer.transform.localScale = Vector3.one * scale;
        }

        private static Sprite BuildSoftCircleSprite()
        {
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "AbilityVisualFactory_SoftCircle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            const float center = TextureSize / 2f;
            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                float dy = y - center;
                for (int x = 0; x < TextureSize; x++)
                {
                    float dx = x - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float alpha = dist <= TextureRadius ? Mathf.Pow(1f - (dist / TextureRadius), 1.5f) : 0f;
                    pixels[(y * TextureSize) + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            return Sprite.Create(
                tex,
                new Rect(0f, 0f, TextureSize, TextureSize),
                new Vector2(0.5f, 0.5f),
                SpritePixelsPerUnit);
        }

        private static Sprite BuildRingSprite()
        {
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "AbilityVisualFactory_Ring",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            const float center = TextureSize / 2f;
            const float bandOuter = TextureRadius;
            const float bandInner = TextureRadius * 0.72f; // ring thickness ~= 28% of radius, phone-readable
            const float featherPx = 2.5f;

            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                float dy = y - center;
                for (int x = 0; x < TextureSize; x++)
                {
                    float dx = x - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float outerFade = Mathf.Clamp01((bandOuter - dist) / featherPx);
                    float innerFade = Mathf.Clamp01((dist - bandInner) / featherPx);
                    float alpha = outerFade * innerFade;
                    pixels[(y * TextureSize) + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            return Sprite.Create(
                tex,
                new Rect(0f, 0f, TextureSize, TextureSize),
                new Vector2(0.5f, 0.5f),
                SpritePixelsPerUnit);
        }

        private const int HazardRingNotchCount = 8;
        private const float HazardRingNotchFraction = 0.34f; // fraction of each angular slice the notch gap consumes
        private static readonly float HazardRingSliceRadians = (2f * Mathf.PI) / HazardRingNotchCount;
        private static readonly float HazardRingNotchHalfWidthRadians = HazardRingSliceRadians * HazardRingNotchFraction * 0.5f;

        private static Sprite BuildHazardRingSprite()
        {
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "AbilityVisualFactory_HazardRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            const float center = TextureSize / 2f;
            const float bandOuter = TextureRadius;
            const float bandInner = TextureRadius * 0.72f; // RingSprite band ratio
            const float featherPx = 2.5f;

            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                float dy = y - center;
                for (int x = 0; x < TextureSize; x++)
                {
                    float dx = x - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float outerFade = Mathf.Clamp01((bandOuter - dist) / featherPx);
                    float innerFade = Mathf.Clamp01((dist - bandInner) / featherPx);
                    float alpha = outerFade * innerFade;

                    if (alpha > 0f)
                    {
                        float angle = Mathf.Atan2(dy, dx);
                        if (angle < 0f)
                            angle += 2f * Mathf.PI;
                        float angleWithinSlice = angle % HazardRingSliceRadians;
                        float distanceFromSliceCenter = Mathf.Abs(angleWithinSlice - (HazardRingSliceRadians * 0.5f));
                        if (distanceFromSliceCenter < HazardRingNotchHalfWidthRadians)
                            alpha = 0f; // evenly-spaced radial notch: the non-colour danger-boundary read.
                    }

                    pixels[(y * TextureSize) + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            return Sprite.Create(
                tex,
                new Rect(0f, 0f, TextureSize, TextureSize),
                new Vector2(0.5f, 0.5f),
                SpritePixelsPerUnit);
        }

        private static Sprite BuildSparkSprite()
        {
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "AbilityVisualFactory_Spark",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            const float center = TextureSize / 2f;
            const float outerRadius = TextureRadius;
            const float innerRadius = TextureRadius * 0.22f;
            const float featherPx = 2f;
            const float lobeSharpness = 2.4f; // higher = narrower points

            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                float dy = y - center;
                for (int x = 0; x < TextureSize; x++)
                {
                    float dx = x - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float angle = Mathf.Atan2(dy, dx);
                    // Four-lobe polar star: |cos(2*angle)| peaks 4 times over a full turn, so the
                    // radius at this angle oscillates between innerRadius (between points) and
                    // outerRadius (at each of the 4 points).
                    float lobe = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 2f)), lobeSharpness);
                    float radiusAtAngle = innerRadius + ((outerRadius - innerRadius) * lobe);
                    float alpha = Mathf.Clamp01((radiusAtAngle - dist) / featherPx);
                    pixels[(y * TextureSize) + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            return Sprite.Create(
                tex,
                new Rect(0f, 0f, TextureSize, TextureSize),
                new Vector2(0.5f, 0.5f),
                SpritePixelsPerUnit);
        }
    }
}
