using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    public static class ArenaPosterMaterialCache
    {
        private struct PosterGradient
        {
            public Color Top;
            public Color Bottom;
        }

        private static readonly Dictionary<ArenaId, PosterGradient> GradientTable = new()
        {
            [ArenaId.Mall] = new PosterGradient { Top = new Color(0.07f, 0.55f, 0.60f, 1f), Bottom = new Color(0.07f, 0.12f, 0.14f, 1f) },
            [ArenaId.Ohio] = new PosterGradient { Top = new Color(0.92f, 0.46f, 0.14f, 1f), Bottom = new Color(0.14f, 0.10f, 0.09f, 1f) },
            [ArenaId.PoolParty] = new PosterGradient { Top = new Color(0.10f, 0.48f, 0.92f, 1f), Bottom = new Color(0.07f, 0.10f, 0.16f, 1f) },
            [ArenaId.Backrooms] = new PosterGradient { Top = new Color(0.70f, 0.72f, 0.22f, 1f), Bottom = new Color(0.10f, 0.10f, 0.07f, 1f) },
            [ArenaId.NightMarket] = new PosterGradient { Top = new Color(0.55f, 0.18f, 0.85f, 1f), Bottom = new Color(0.10f, 0.06f, 0.16f, 1f) },
            [ArenaId.VolcanoValley] = new PosterGradient { Top = new Color(0.96f, 0.26f, 0.12f, 1f), Bottom = new Color(0.12f, 0.06f, 0.05f, 1f) },
        };

        // Unmapped ids fall back to this rather than throwing — same "never throw on an unmapped id"
        // convention as ThemePalette.GetArenaAccent. SpriteShowcase is the dev-flag-gated card and has
        // no themed gradient, so it is the one id that actually takes this path today.
        private static readonly PosterGradient DefaultGradient =
            new PosterGradient { Top = new Color(0.20f, 0.25f, 0.30f, 1f), Bottom = new Color(0.05f, 0.06f, 0.07f, 1f) };

        private static readonly Color LockedTopTarget = new Color(0.13f, 0.14f, 0.16f, 1f);
        private static readonly Color LockedBottomTarget = new Color(0.08f, 0.09f, 0.10f, 1f);
        private const float LockedGradientLerpT = 0.70f;

        private const float DotStrengthUnlocked = 0.12f;
        private const float DotStrengthLocked = 0.06f;
        private const float VignetteStrengthUnlocked = 0.22f;
        private const float VignetteStrengthLocked = 0.30f;
        private const float NoiseStrengthUnlocked = 0.035f;
        private const float NoiseStrengthLocked = 0.02f;

        private static readonly Dictionary<(ArenaId Id, bool Locked), Material> Cache = new();
        private static Shader _boundShader;
        private static ThemePalette _boundPalette;

        /// <summary>Returns the shared material for <paramref name="id"/>/<paramref name="locked"/>,
        /// creating and caching it on first use. Returns null if <paramref name="shader"/> or
        /// <paramref name="palette"/> is null — the caller decides the fallback. The key remains
        /// (<paramref name="id"/>, <paramref name="locked"/>) only, and the cache assumes one shader
        /// and one palette bound at a time: passing a DIFFERENT shader or palette than the one
        /// currently bound rebuilds the whole cache against the new pair (a one-time orphan of the
        /// previously cached materials, at most 12) instead of silently serving stale materials built
        /// from the old pair.</summary>
        public static Material Get(Shader shader, ArenaId id, bool locked, ThemePalette palette)
        {
            if (shader == null || palette == null)
                return null;

            if (Cache.Count > 0 && (!ReferenceEquals(shader, _boundShader) || !ReferenceEquals(palette, _boundPalette)))
            {
                // No Destroy here: a Material some Image is still actively rendering going magenta
                // out from under it is worse than orphaning at most 12 instances once. Orphans are
                // native objects (not GC-collected); they linger until Resources.UnloadUnusedAssets
                // or app teardown — an accepted one-time cost on this exceptional path.
                Cache.Clear();
            }
            _boundShader = shader;
            _boundPalette = palette;

            var key = (id, locked);
            if (Cache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            var material = new Material(shader) { name = $"CapyArenaPoster_{id}_{(locked ? "Locked" : "Unlocked")}" };
            ApplyParameters(material, id, locked, palette);

            Cache[key] = material;
            return material;
        }

        private static void ApplyParameters(Material material, ArenaId id, bool locked, ThemePalette palette)
        {
            PosterGradient gradient = GradientTable.TryGetValue(id, out PosterGradient mapped) ? mapped : DefaultGradient;
            Color top = gradient.Top;
            Color bottom = gradient.Bottom;
            if (locked)
            {
                top = Color.Lerp(top, LockedTopTarget, LockedGradientLerpT);
                bottom = Color.Lerp(bottom, LockedBottomTarget, LockedGradientLerpT);
            }

            material.SetColor("_ColorTop", top);
            material.SetColor("_ColorBottom", bottom);
            material.SetColor("_ColorAccent", palette.GetArenaAccent(id).Primary);
            material.SetFloat("_DotStrength", locked ? DotStrengthLocked : DotStrengthUnlocked);
            material.SetFloat("_VignetteStrength", locked ? VignetteStrengthLocked : VignetteStrengthUnlocked);
            material.SetFloat("_NoiseStrength", locked ? NoiseStrengthLocked : NoiseStrengthUnlocked);
        }

        /// <summary>Test-only reset. EditMode tests run repeatedly in one domain reload; without this
        /// a test could observe a stale cached Material from an earlier test's (arena, locked) key.</summary>
        internal static void ClearForTests()
        {
            foreach (var material in Cache.Values)
            {
                if (material != null)
                    Object.DestroyImmediate(material);
            }
            Cache.Clear();
            _boundShader = null;
            _boundPalette = null;
        }
    }
}
