using UnityEngine;

namespace CapySwarm.Rendering
{
    /// <summary>
    /// ability visual (<c>AbilitySystem</c>'s <c>Create*Visual</c>/<c>Add*Effect</c> bodies) AND
    /// <c>HerdView</c>'s BubbleGuard shield-charge display. Lives in <c>CapySwarm.Rendering</c>
    /// (not <c>CapySwarm.Game.Abilities</c>) specifically so both call sites can reach it without an
    /// awkward cross-namespace dependency — everything still compiles into the one
    /// <c>CapySwarm.Runtime</c> assembly, so this is an organizational choice, not a hard boundary.
    ///
    /// pickup circle/glow sprites"): <c>AbilitySystem</c> is a plain C# class with no MonoBehaviour
    /// or scene presence, so it cannot reach <c>AssetDatabase</c> (Editor-only) or a
    /// asset at runtime. Rather than plumb new scene-serialized references through for a scenario visual
    /// pass, this factory reuses <c>PickupAssetBuilder.BakeGlowTexture</c>'s EXACT formula (64×64,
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

        /// for zone tints (MudPuddle/PicnicPatch) and as the faint "fill" layer under pulse rings.</summary>
        public static Sprite SoftCircleSprite => _softCircleSprite != null ? _softCircleSprite : (_softCircleSprite = BuildSoftCircleSprite());

        /// <summary>Hollow annulus (outer band only) — used for HerdRoar's expanding pulse ring,
        /// BubbleGuard's break-pop ring, and the BubbleGuard shield-charge bubbles.</summary>
        public static Sprite RingSprite => _ringSprite != null ? _ringSprite : (_ringSprite = BuildRingSprite());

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
    }
}
