using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.UI
{
    /// <summary>
    /// Drives the <c>UI/CapyGlowRect</c> shader on a uGUI <see cref="Image"/> from a
    /// <see cref="GlowStyle"/> — the component half of the Decision Log's "Glow = one custom UI
    /// shader ... driven per-instance by a GlowPanel : MonoBehaviour" plan. This is THE fidelity
    /// shadow_color/shadow_size/shadow_offset, which uGUI has no built-in equivalent for).
    ///
    /// GEOMETRY CONTRACT (read before placing a GlowPanel in a prefab):
    ///   • This GameObject's own RectTransform is the FULL padded quad — content box PLUS glow
    ///     bleed room on every side. It is NOT the visual button/card size.
    ///   • Call <see cref="ApplyStyle"/> to compute the required bleed padding from the style's
    ///     GlowSize/GlowOffset and lay out <see cref="ContentRect"/> (an auto-created inset child)
    ///     to the padding-adjusted rect. Parent actual content (TMP labels, icon Images) under
    ///     <see cref="ContentRect"/>, not under this GameObject directly, or they will sit under the
    ///     glow bleed margin instead of the visual content box.
    ///   • Use <see cref="ComputeBleedPadding"/> up front (e.g. in a layout/prefab-sizing script) if
    ///     you need to size the outer RectTransform to an exact visual content size before calling
    ///     ApplyStyle: outerSize = desiredContentSize + 2 * ComputeBleedPadding(style).
    ///
    /// BATCHING: never sets any per-instance value on the Material (see GlowMaterialCache's doc) —
    /// rect size/content padding are baked into one packed per-vertex UV channel here (see
    /// <see cref="ModifyMesh"/>) instead, so identical GlowStyle values share one Material/one draw
    /// call regardless of the panel's actual pixel size.
    ///
    /// diagnosis): a Canvas only forwards TEXCOORD0 to shaders by default; any custom UV channel a
    /// BaseMeshEffect bakes (uv1/TEXCOORD1 here) needs that canvas's
    /// <see cref="Canvas.additionalShaderChannels"/> to explicitly include
    /// <see cref="AdditionalCanvasShaderChannels.TexCoord1"/> or CanvasRenderer silently drops it —
    /// <see cref="OnEnable"/> below sets that flag on the root canvas idempotently. (The earlier,
    /// incorrect theory — that a THIRD channel, uv2/TEXCOORD2, specifically "doesn't survive" — was a
    /// misdiagnosis: TMP happens to OR in the TexCoord1 flag on any canvas it lives on, so a capture
    /// scene with a TMP label sharing the canvas masked the real bug by accident. A GlowPanel with no
    /// TMP sibling on its canvas would still have failed. Packing into one TEXCOORD1 channel instead
    /// of two remains correct and is kept — it's simply cheaper — but the channel still needs this
    /// explicit opt-in regardless of how many custom channels are used.)
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    [AddComponentMenu("Capy Swarm/UI/Glow Panel")]
    public sealed class GlowPanel : BaseMeshEffect
    {
        [SerializeField] private Image _image;
        [SerializeField] private RectTransform _contentRect;

        // in the Editor (not Play Mode) does not survive a domain reload/prefab re-open — OnValidate's
        // re-apply-if-_hasStyle path would silently no-op after reload since both fields reset to
        // their C# defaults, leaving a previously-styled panel blank until ApplyStyle is called again.
        [SerializeField] private GlowStyle _style;
        [SerializeField] private bool _hasStyle;
        private Vector2 _contentPad;

        // Per-panel, uncached material for ApplyStyleAnimated — see that method's doc and
        private Material _animatedMaterialInstance;

        /// <summary>Inset child RectTransform for actual content (labels/icons) — anchored inside the
        /// glow bleed padding. Created lazily on the first <see cref="ApplyStyle"/> call.</summary>
        public RectTransform ContentRect => _contentRect;

        public GlowStyle CurrentStyle => _style;

        /// <summary>Extra room (px, per axis) a panel's RectTransform must extend beyond its visual
        /// content box for this style's glow to never clip against the panel's own mesh bounds. +2px
        /// covers the shader's antialiasing feather.</summary>
        public static Vector2 ComputeBleedPadding(GlowStyle style)
        {
            float padX = style.GlowSize + Mathf.Abs(style.GlowOffset.x) + 2f;
            float padY = style.GlowSize + Mathf.Abs(style.GlowOffset.y) + 2f;
            return new Vector2(padX, padY);
        }

        protected override void Awake()
        {
            base.Awake();
            if (_image == null)
                _image = GetComponent<Image>();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureAdditionalShaderChannel();
            if (_hasStyle)
                ApplyStyle(_style); // re-bake the packed UV channel — a fresh mesh may exist post-enable/reparent.
        }

        /// <summary>
        /// Opts the root Canvas into forwarding TEXCOORD1 to shaders (see class doc "ADDITIONAL SHADER
        /// CHANNELS") — without this, CanvasRenderer drops the custom UV channel GlowPanel bakes in
        /// <see cref="ModifyMesh"/> and every panel on that canvas renders as a near-zero-size point
        /// regardless of correct CPU-side mesh data. Idempotent (bitwise OR): safe to call from every
        /// GlowPanel's OnEnable without repeatedly stomping flags another panel/component set.
        /// </summary>
        private void EnsureAdditionalShaderChannel()
        {
            Canvas canvas = _image != null ? _image.canvas : GetComponent<Image>()?.canvas;
            if (canvas == null)
                return;

            Canvas root = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
            if ((root.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1) == 0)
            {
                root.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(root);
#endif
            }
        }

        /// <summary>
        /// Applies a STATIC glow style: resolves/creates the SHARED Material for this style's paint
        /// values (<see cref="GlowMaterialCache.GetMaterial"/> — one Material per distinct style value,
        /// reused across every panel using it), recomputes glow-bleed padding, lays out
        /// <see cref="ContentRect"/>, and marks the mesh dirty so the size/padding rebake into the
        /// vertex UV channel the shader reads.
        ///
        /// DO NOT call this every frame with a changing (Lerp'd/HSV'd/etc.) style — that mints a brand
        /// <c>AnimationUtils.AnimateRainbowBorder</c> loop would leak ~3,600 materials/minute at 60fps).
        /// Use <see cref="ApplyStyleAnimated"/> for any style that changes over time.
        /// </summary>
        public void ApplyStyle(GlowStyle style)
        {
            if (_image == null)
                _image = GetComponent<Image>();

            ApplyGeometryAndImageDefaults(style);
            _image.material = GlowMaterialCache.GetMaterial(style);

            if (graphic != null)
                graphic.SetVerticesDirty();
        }

        /// <summary>
        /// Applies a style that changes every frame (a tween/pulse/hue-cycle in progress) WITHOUT
        /// the fix for the cache-growth leak <see cref="AnimationUtils"/>'s glow-pulse/border-glow/
        /// Lazily creates ONE uncached per-panel <see cref="Material"/> instance
        /// (<see cref="GlowMaterialCache.CreateStandaloneMaterial"/>) on first use and mutates its
        /// properties in place on every subsequent call — <see cref="OnDestroy"/> destroys it, so its
        /// lifetime is scoped to this panel, not the whole project.
        ///
        /// Everything else (geometry/content padding/mesh dirty) is identical to <see cref="ApplyStyle"/>
        /// — only the material-sourcing strategy differs, which is exactly what needs to differ between
        /// "static, worth caching forever" and "transient, would leak if cached" styles.
        /// </summary>
        public void ApplyStyleAnimated(GlowStyle style)
        {
            if (_image == null)
                _image = GetComponent<Image>();

            ApplyGeometryAndImageDefaults(style);

            if (_animatedMaterialInstance == null)
            {
                _animatedMaterialInstance = GlowMaterialCache.CreateStandaloneMaterial(style);
            }
            else
            {
                GlowMaterialCache.ApplyStyleToMaterial(_animatedMaterialInstance, style);
            }
            _image.material = _animatedMaterialInstance;

            if (graphic != null)
                graphic.SetVerticesDirty();
        }

        /// <summary>Shared setup between <see cref="ApplyStyle"/>/<see cref="ApplyStyleAnimated"/>:
        /// records the style, recomputes glow-bleed padding, resets the Image to a plain white/null-
        /// sprite quad (the shader paints purely from SDF math and ignores _MainTex; Image still needs
        /// SOME material to route through our shader instead of the default UI/Default, which the
        /// caller assigns right after this returns), and lays out <see cref="ContentRect"/>.</summary>
        private void ApplyGeometryAndImageDefaults(GlowStyle style)
        {
            _style = style;
            _hasStyle = true;
            _contentPad = ComputeBleedPadding(style);

            _image.sprite = null;
            _image.color = Color.white;

            EnsureContentRect();
            ApplyContentRectPadding();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_animatedMaterialInstance != null)
            {
                if (Application.isPlaying)
                    Destroy(_animatedMaterialInstance);
                else
                    DestroyImmediate(_animatedMaterialInstance);
                _animatedMaterialInstance = null;
            }
        }

        private void EnsureContentRect()
        {
            if (_contentRect != null)
                return;

            var existing = transform.Find("Content") as RectTransform;
            if (existing != null)
            {
                _contentRect = existing;
                return;
            }

            var go = new GameObject("Content", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            _contentRect = rt;
        }

        private void ApplyContentRectPadding()
        {
            if (_contentRect == null)
                return;

            _contentRect.anchorMin = Vector2.zero;
            _contentRect.anchorMax = Vector2.one;
            _contentRect.offsetMin = _contentPad;
            _contentRect.offsetMax = -_contentPad;
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || !_hasStyle)
                return;

            // Packed into ONE UV channel (uv1/TEXCOORD1: xy=rect size, zw=content padding) rather than
            // spread across uv1+uv2 — one Vector4 channel has exactly enough room for both 2D vectors,
            // and it's the cheapest channel count that works. Requires the canvas to actually forward
            // TEXCOORD1 to the shader (see class doc "ADDITIONAL SHADER CHANNELS" / EnsureAdditional
            // ShaderChannel, called from OnEnable) — without that, CanvasRenderer drops this channel
            // entirely and every panel collapses to a near-zero-size point regardless of correct
            Rect rect = ((RectTransform)transform).rect;
            Vector4 packed = new Vector4(rect.width, rect.height, _contentPad.x, _contentPad.y);

            UIVertex vertex = default;
            int count = vh.currentVertCount;
            for (int i = 0; i < count; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                vertex.uv1 = packed;
                vh.SetUIVertex(vertex, i);
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (_hasStyle)
                ApplyStyle(_style);
        }
#endif
    }
}
