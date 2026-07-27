using System.Collections.Generic;
using UnityEngine;

namespace CapySwarm.UI
{
    /// <summary>
    /// Shares one <see cref="Material"/> instance per distinct <see cref="GlowStyle"/> value across
    /// every STATIC <see cref="GlowPanel"/> in the project — the uGUI batching-budget mitigation:
    /// shared materials for repeated styles, never dozens of uniquely-tinted animated glow panels on
    /// one canvas. Per-instance geometry (rect size,
    /// content padding) is NOT part of the cache key — it travels via mesh UV channels
    /// (<see cref="GlowPanel.ModifyMesh"/>), not material uniforms, specifically so two panels with
    /// the same style but different pixel sizes still share one material/one batch.
    ///
    /// NOT for animated styles (the cache-growth leak this fixes): a Lerp'd/HSV'd
    /// style changes value every frame, so caching it here would mint a brand-new Material EVERY
    /// FRAME forever (an infinite animated border-cycle loop alone would leak
    /// ~3,600 materials/minute at 60fps) — none of them ever get evicted, since this cache has no
    /// eviction policy (by design, for the static case: ~17 palette presets total, a fixed and known
    /// set worth keeping forever). Animated call sites must use
    /// <see cref="GlowPanel.ApplyStyleAnimated"/> instead of <see cref="GlowPanel.ApplyStyle"/> — that
    /// path owns one mutable per-panel <see cref="Material"/> instance (via
    /// <see cref="CreateStandaloneMaterial"/>) and mutates it in place every frame instead of touching
    /// this cache at all.
    /// </summary>
    public static class GlowMaterialCache
    {
        private const string ShaderName = "UI/CapyGlowRect";

        private static readonly Dictionary<GlowStyle, Material> Cache = new();
        private static Shader _shader;

        public static Material GetMaterial(GlowStyle style)
        {
            if (Cache.TryGetValue(style, out Material cached) && cached != null)
                return cached;

            Shader shader = ResolveShaderCached();
            if (shader == null)
                return null;

            var material = new Material(shader) { name = $"CapyGlow_{unchecked((uint)style.GetHashCode()):X8}" };
            ApplyStyleToMaterial(material, style);

            Cache[style] = material;
            return material;
        }

        /// <summary>
        /// Creates a standalone, uncached <see cref="Material"/> for a <see cref="GlowPanel"/>'s
        /// PER-INSTANCE animated-style path — never registered in
        /// <see cref="Cache"/>, so the caller (<see cref="GlowPanel.ApplyStyleAnimated"/>) owns its
        /// lifetime and is responsible for destroying it (e.g. on the panel's OnDestroy).
        /// </summary>
        public static Material CreateStandaloneMaterial(GlowStyle initialStyle)
        {
            Shader shader = ResolveShaderCached();
            if (shader == null)
                return null;

            var material = new Material(shader) { name = "CapyGlowAnimated" };
            ApplyStyleToMaterial(material, initialStyle);
            return material;
        }

        /// <summary>Writes every GlowStyle field onto a material's shader properties — the one place
        /// both the shared cache (<see cref="GetMaterial"/>) and the per-instance animated path
        /// (<see cref="GlowPanel.ApplyStyleAnimated"/>, via <see cref="CreateStandaloneMaterial"/> and
        /// direct re-calls every frame thereafter) route through, so the property name list never
        /// drifts between the two.</summary>
        public static void ApplyStyleToMaterial(Material material, GlowStyle style)
        {
            material.SetColor("_FillColor", style.Fill);
            material.SetColor("_BorderColor", style.BorderColor);
            material.SetFloat("_BorderWidth", style.BorderWidth);
            material.SetFloat("_CornerRadius", style.CornerRadius);
            material.SetColor("_GlowColor", style.GlowColor);
            material.SetFloat("_GlowSize", style.GlowSize);
            material.SetVector("_GlowOffset", style.GlowOffset);
        }

        private static Shader ResolveShaderCached()
        {
            if (_shader == null)
                _shader = ResolveShader();

            if (_shader == null)
                Debug.LogError($"GlowMaterialCache: shader '{ShaderName}' not found — was it deleted or renamed?");

            return _shader;
        }

        /// <summary>
        /// Resolves the shader through <see cref="ThemePalette.GlowShader"/> first:
        /// <c>Shader.Find</c> only finds shaders Unity's build pipeline has already decided
        /// to include (either an "Always Included Shaders" project-settings entry, or a shader actually
        /// referenced by some Material/scene/Resources asset) — CapyGlowRect was referenced by no
        /// Material/scene/Resources asset anywhere, so a device BUILD strips it entirely and
        /// <c>Shader.Find</c> returns null there (every glow silently renders as a flat white rect,
        /// with no error in the Editor since Shader.Find still works there against the AssetDatabase).
        /// A real <see cref="Shader"/> object reference on the already-Resources-loaded ThemePalette
        /// asset forces the build pipeline to include it, the same way any other asset reference would.
        /// <c>Shader.Find</c> remains a fallback (with a warning) for the narrow case of a test/tool
        /// running before ThemePalette exists — never silently the only path in a real build.
        /// </summary>
        private static Shader ResolveShader()
        {
            var palette = ThemePalette.Load();
            if (palette != null && palette.GlowShader != null)
                return palette.GlowShader;

            Debug.LogWarning($"GlowMaterialCache: ThemePalette.GlowShader is unset — falling back to " +
                              $"Shader.Find('{ShaderName}'), which is NOT build-safe (the shader can be " +
                              "stripped from a device build if nothing else references it). Run " +
                              "ThemePaletteGenerator to wire GlowShader.");
            return Shader.Find(ShaderName);
        }

        /// <summary>Count of distinct materials currently cached — surfaced for the sign-off capture
        /// tool/tests to sanity-check the batching claim (identical styles should not multiply this).</summary>
        public static int CachedMaterialCount => Cache.Count;

        /// <summary>Test-only reset. EditMode tests run repeatedly in one domain reload; without this
        /// a test that mutates GlowStyle values field-by-field could observe a stale cached Material
        /// from an earlier test's style of the same hash.</summary>
        internal static void ClearForTests()
        {
            foreach (var material in Cache.Values)
            {
                if (material != null)
                    Object.DestroyImmediate(material);
            }
            Cache.Clear();
        }
    }
}
