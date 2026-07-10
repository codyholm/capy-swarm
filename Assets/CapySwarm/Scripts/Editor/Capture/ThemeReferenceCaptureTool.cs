using System;
using System.IO;
using CapySwarm.Types;
using CapySwarm.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.Editor.Capture
{
    /// <summary>
    /// button, modal — the plan's "get user sign-off on these three BEFORE mass-producing screens"
    /// screenshots. Standalone editor-only capture (builds its own throwaway Canvas/Camera/RenderTexture
    /// per style and tears it down immediately) rather than reusing <c>DemoCaptureController</c> —
    /// that controller is wired to a live gameplay camera/round context (GameController owns it,
    /// AttachContext needs round metadata); there is no gameplay round or camera to attach to here,
    /// this is pure UI-in-isolation rendering, so a minimal purpose-built capture path is the more
    /// direct fit than bending gameplay capture infrastructure around a menu-less scenario.
    ///
    /// Requires <see cref="ThemePalette"/> + its generated font/emoji-sprite assets to already exist
    /// (<c>ThemePaletteGenerator.GenerateFoundationAssets</c> run first).
    ///
    /// Headless entry point:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Capture.ThemeReferenceCaptureTool.CaptureAll
    /// </summary>
    public static class ThemeReferenceCaptureTool
    {
        private const string OutputDir = "reports/earlier-theme";

        [MenuItem("CapySwarm/Theme/Capture Reference Styles")]
        public static void CaptureMenu()
        {
            CaptureAllInternal();
            Debug.Log($"ThemeReferenceCaptureTool: wrote captures to {OutputDir}/");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void CaptureAll()
        {
            int exit = 1;
            try
            {
                CaptureAllInternal();
                Console.WriteLine("theme_reference_capture: OK");
                exit = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"ThemeReferenceCaptureTool.CaptureAll failed: {ex}");
                Console.WriteLine($"theme_reference_capture: FAIL — {ex.Message}");
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        private static void CaptureAllInternal()
        {
            var palette = ThemePalette.Load();
            if (palette == null)
                throw new InvalidOperationException("ThemeReferenceCaptureTool: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");

            if (!Directory.Exists(OutputDir))
                Directory.CreateDirectory(OutputDir);

            CaptureArenaCard(palette);
            CaptureGoldCtaButton(palette);
            CaptureModal(palette);
        }

        // ==================== 1. Arena card (arena_card style, Mall Mayhem cyan/pink accent) ====================
        private static void CaptureArenaCard(ThemePalette palette)
        {
            RunCapture("arena_card_mall.png", 420, 560, palette, content =>
            {
                var cardStyle = StyleFactory.ArenaCardForArena(ArenaId.Mall, locked: false);
                var panel = CreateGlowPanel(content, "ArenaCard", new Vector2(360, 500), cardStyle);

                var title = CreateLabel(panel.ContentRect, "Title", "Mall Mayhem", palette.KenneyFuture, palette.SizeScale.XL, Color.white,
                    anchorMin: new Vector2(0f, 0.85f), anchorMax: new Vector2(1f, 1f));
                title.alignment = TextAlignmentOptions.Center;

                // Plain text, not star glyphs (e.g. "★★☆") — KenneyFuture/Nunito's SDF atlases don't
                // carry those glyphs either, and this capture tool's job is proving the THEME (glow/
                // color/font), not chasing an unrelated tofu artifact from an out-of-scope difficulty-
                // star component that doesn't exist yet.
                var difficulty = CreateLabel(panel.ContentRect, "Difficulty", "Difficulty: Medium", palette.NunitoRegular, palette.SizeScale.SM,
                    palette.GetArenaAccent(ArenaId.Mall).Primary,
                    anchorMin: new Vector2(0f, 0.05f), anchorMax: new Vector2(1f, 0.2f));
                difficulty.alignment = TextAlignmentOptions.Center;
            });
        }

        // ==================== 2. Gold CTA button (btn_normal style) ====================
        private static void CaptureGoldCtaButton(ThemePalette palette)
        {
            RunCapture("btn_normal_gold_cta.png", 360, 160, palette, content =>
            {
                var panel = CreateGlowPanel(content, "GoldCta", new Vector2(300, 100), palette.BtnNormal);

                var label = CreateLabel(panel.ContentRect, "Label", "PLAY", palette.KenneyFuture, palette.SizeScale.MD,
                    palette.ButtonFontColor, Vector2.zero, Vector2.one);
                label.alignment = TextAlignmentOptions.Center;
                label.fontStyle = FontStyles.Bold;
            });
        }

        // ==================== 3. Modal (modal style: gold border, 30px glow — largest in the theme) ====================
        private static void CaptureModal(ThemePalette palette)
        {
            RunCapture("modal.png", 560, 440, palette, content =>
            {
                var panel = CreateGlowPanel(content, "Modal", new Vector2(480, 360), palette.Modal);

                var titleGo = new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                var titleRect = (RectTransform)titleGo.transform;
                titleRect.SetParent(panel.ContentRect, false);
                titleRect.anchorMin = new Vector2(0f, 0.72f);
                titleRect.anchorMax = new Vector2(1f, 0.95f);
                titleRect.offsetMin = Vector2.zero;
                titleRect.offsetMax = Vector2.zero;
                var titleText = titleGo.GetComponent<TextMeshProUGUI>();
                titleText.font = palette.KenneyFuture;
                titleText.fontSize = palette.SizeScale.XL;
                titleText.alignment = TextAlignmentOptions.Center;
                titleText.text = "Settings";
                var neon = titleGo.AddComponent<NeonText>();
                neon.Apply();

                var body = CreateLabel(panel.ContentRect, "Body",
                    "Adjust audio, haptics, and accessibility options.\nReduced Motion and High Contrast are here too.",
                    palette.NunitoRegular, palette.SizeScale.SM, new Color(0.85f, 0.85f, 0.85f, 1f),
                    anchorMin: new Vector2(0.08f, 0.35f), anchorMax: new Vector2(0.92f, 0.68f));
                body.alignment = TextAlignmentOptions.TopLeft;
                body.enableWordWrapping = true;
            });
        }

        // ==================== shared capture plumbing ====================

        private static void RunCapture(string fileName, int width, int height, ThemePalette palette, Action<RectTransform> buildContent)
        {
            var root = new GameObject("CaptureRoot_" + fileName);
            try
            {
                var cameraGo = new GameObject("CaptureCamera", typeof(Camera));
                cameraGo.transform.SetParent(root.transform, false);
                var camera = cameraGo.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = palette.DarkBg;
                camera.orthographic = true;
                // Exact-frame math (WorldSpace canvas, not ScreenSpaceCamera): orthographicSize is
                // half-height in WORLD units; a camera assigned a targetTexture auto-syncs its aspect
                // to that texture's width/height, so orthographicSize = height/2 alone makes the
                // camera's view frustum exactly [-width/2, width/2] x [-height/2, height/2] — which
                // matches the canvas RectTransform below exactly, pixel-for-pixel. (ScreenSpaceCamera
                // was tried first and produced a badly mis-scaled render — ScreenSpaceOverlay/Camera's
                // implicit canvas-to-camera-viewport fitting does not reliably follow a manually-set
                // orthographic camera the way this explicit WorldSpace framing does.)
                camera.orthographicSize = height * 0.5f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.transform.rotation = Quaternion.identity;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100f;
                camera.cullingMask = ~0;

                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "CaptureRT_" + fileName };
                camera.targetTexture = rt;
                // Explicit, not relying on Camera.aspect's implicit per-frame auto-sync to
                // targetTexture — this single -executeMethod call never crosses a real frame boundary,
                // so the auto-sync may not have run yet by the time Render() executes below. Root
                // cause of the original "tiny blob instead of a full card" bug: aspect stayed at
                // whatever stale default the camera had, badly mis-framing the WorldSpace canvas
                // relative to the orthographic frustum.
                camera.aspect = (float)width / height;

                var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
                canvasGo.transform.SetParent(root.transform, false);
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var canvasRect = canvasGo.GetComponent<RectTransform>();
                canvasRect.sizeDelta = new Vector2(width, height);
                canvasRect.pivot = new Vector2(0.5f, 0.5f);
                canvasRect.position = new Vector3(0f, 0f, 0f);
                canvasRect.localScale = Vector3.one; // 1 canvas unit == 1 world unit == 1 texture pixel.
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

                var contentGo = new GameObject("Content", typeof(RectTransform));
                var contentRect = (RectTransform)contentGo.transform;
                contentRect.SetParent(canvasGo.transform, false);
                contentRect.anchorMin = Vector2.zero;
                contentRect.anchorMax = Vector2.one;
                contentRect.offsetMin = Vector2.zero;
                contentRect.offsetMax = Vector2.zero;

                buildContent(contentRect);

                // Without a live PlayMode frame loop, Graphic.SetVerticesDirty() (which GlowPanel.
                // ApplyStyle calls) only QUEUES a CanvasUpdateRegistry rebuild for "the next canvas
                // update pass" — which never happens on its own in a single batchmode -executeMethod
                // call with no ticking Update loop. Force it synchronously before rendering, or the
                // GlowPanel's baked rect-size/padding UVs never make it into the mesh CanvasRenderer
                // actually holds (observed as a barely-visible circular glow blob instead of a full
                // rounded-rect card before this fix — Awake's Image quad, not GlowPanel's rebuild).
                Canvas.ForceUpdateCanvases();

                camera.Render();

                var previousActive = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = previousActive;

                File.WriteAllBytes(Path.Combine(OutputDir, fileName), tex.EncodeToPNG());

                UnityEngine.Object.DestroyImmediate(tex);
                camera.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static GlowPanel CreateGlowPanel(RectTransform parent, string name, Vector2 size, GlowStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(style);
            return panel;
        }

        private static TextMeshProUGUI CreateLabel(RectTransform parent, string name, string text, TMP_FontAsset font, float fontSize, Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var label = go.GetComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = fontSize;
            label.color = color;
            label.text = text;
            return label;
        }
    }
}
