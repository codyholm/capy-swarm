using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    /// <summary>
    /// Generates the three TMP SDF font assets the THEME FOUNDATION needs (KenneyFuture for
    /// buttons/labels/panels, Nunito-Regular/Nunito-Bold for rich text) from the raw
    /// <c>.ttf</c> files already sitting at
    /// <c>Assets/CapySwarm/Content/Fonts/*.ttf</c>. Nunito-SemiBold is imported (a 4th font file that
    /// exists on disk but is unused in the theme resource) but intentionally has no generated TMP
    /// asset or <see cref="ThemePalette"/> field — nothing in the project theme references it, so
    /// generating an unused SDF atlas would just be waste.
    ///
    /// Uses <c>TMP_FontAsset.CreateFontAsset(Font, ...)</c> against a properly-imported <c>Font</c>
    /// asset (NOT the file-path overload) so <c>TMP_FontAsset.sourceFontFile</c> is a real asset
    /// reference the build pipeline can package — the file-path overload only stores an absolute
    /// machine path, which silently breaks dynamic glyph addition on any other machine/device.
    /// Requires "Include Font Data" enabled on the source .ttf's importer (<see cref="EnsureFontDataIncluded"/>);
    /// <see cref="TMP_FontAsset.CreateFontAsset(Font,int,int,GlyphRenderMode,int,int,AtlasPopulationMode,bool)"/>
    /// otherwise fails with a console warning and returns null.
    ///
    /// Atlas population mode is Dynamic (not Static/pre-baked, not DynamicOS) — glyphs are added to
    /// the SDF atlas on demand the first time a screen actually renders them, so this generator does
    /// NOT need to know the full character set up front (menu/button copy, achievement titles, arena
    /// names, etc. all resolve lazily).
    ///
    /// Headless entry point:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Import.TmpFontAssetGenerator.GenerateAll
    /// </summary>
    public static class TmpFontAssetGenerator
    {
        private const string FontsDir = "Assets/CapySwarm/Content/Fonts";
        private const string GeneratedDir = "Assets/CapySwarm/Content/Fonts/Generated";
        private const int SamplingPointSize = 90;
        private const int AtlasPadding = 9;
        private const int AtlasWidth = 1024;
        private const int AtlasHeight = 1024;

        private struct FontSpec
        {
            public string TtfName;
            public string AssetName;
        }

        private static readonly FontSpec[] Specs =
        {
            new FontSpec { TtfName = "KenneyFuture.ttf", AssetName = "KenneyFuture SDF" },
            new FontSpec { TtfName = "Nunito-Regular.ttf", AssetName = "Nunito-Regular SDF" },
            new FontSpec { TtfName = "Nunito-Bold.ttf", AssetName = "Nunito-Bold SDF" },
        };

        [MenuItem("CapySwarm/Theme/Generate TMP Font Assets")]
        public static void GenerateMenu()
        {
            GenerateAllInternal();
            Debug.Log("TmpFontAssetGenerator: regenerated TMP font assets.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void GenerateAll()
        {
            int exit = 1;
            try
            {
                GenerateAllInternal();
                Console.WriteLine("tmp_font_asset_generator: OK");
                exit = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"TmpFontAssetGenerator.GenerateAll failed: {ex}");
                Console.WriteLine($"tmp_font_asset_generator: FAIL — {ex.Message}");
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        internal static void GenerateAllInternal()
        {
            if (!Directory.Exists(GeneratedDir))
                Directory.CreateDirectory(GeneratedDir);

            foreach (var spec in Specs)
                GenerateOne(spec);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void GenerateOne(FontSpec spec)
        {
            string ttfPath = $"{FontsDir}/{spec.TtfName}";
            EnsureFontDataIncluded(ttfPath);

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null)
                throw new InvalidOperationException($"TmpFontAssetGenerator: could not load Font at '{ttfPath}'.");

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                SamplingPointSize,
                AtlasPadding,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                AtlasWidth,
                AtlasHeight,
                AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: true);

            if (fontAsset == null)
                throw new InvalidOperationException(
                    $"TmpFontAssetGenerator: TMP_FontAsset.CreateFontAsset returned null for '{ttfPath}' " +
                    "(check that 'Include Font Data' is enabled on the source .ttf importer).");

            fontAsset.name = spec.AssetName;

            string assetPath = $"{GeneratedDir}/{spec.AssetName}.asset";

            // A load-or-create pattern would be preferable here (DeleteAsset + CreateAsset
            // assigns a brand new GUID, dangling any existing reference until re-wired by hand). A
            // EditorUtility.CopySerialized-based in-place version was attempted and REVERTED: it left
            // the copied TMP_FontAsset's `m_AtlasTextures` unassigned (confirmed via a real failing
            // test — EmojiTextUtilTests threw UnassignedReferenceException rendering real text), most
            // likely because TMP_FontAsset's atlas-texture wiring is more than a plain serialized-field
            // copy can safely reproduce (TMP's own multi-atlas bookkeeping, editor resource-change
            // callbacks, etc.). Kept as delete+recreate — the practical GUID-churn risk is currently
            // zero-impact: ThemePalette is the ONLY consumer of these three font assets, and
            // ThemePaletteGenerator re-resolves them by PATH (not by a stale GUID reference) on every
            // run in the same combined pass (see GenerateFoundationAssets). Revisit with a real
            // font-asset-safe in-place regeneration path if/when something else starts referencing
            // these fonts directly (a prefab, a scene, a serialized MonoBehaviour field).
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
                AssetDatabase.DeleteAsset(assetPath);

            AssetDatabase.CreateAsset(fontAsset, assetPath);
            TMP_FontAsset target = fontAsset;

            // Atlas texture + default material are created as in-memory sub-objects by
            // CreateFontAsset — persist them alongside the font asset explicitly, same pattern TMP's
            // own Font Asset Creator window uses (TMP_FontAssetCreatorWindow.Save_Bold), or they'd be
            // GC'd/orphaned on the next domain reload despite the .asset file existing.
            if (target.atlasTexture != null)
                AssetDatabase.AddObjectToAsset(target.atlasTexture, target);
            if (target.material != null)
                AssetDatabase.AddObjectToAsset(target.material, target);

            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(assetPath); // re-import to finalize the multi-object asset, mirrors TMP_SpriteAssetMenu's own pattern.
        }

        /// <summary>Enables "Include Font Data" on the .ttf's <see cref="TrueTypeFontImporter"/> so
        /// <c>FontEngine.LoadFontFace(Font, ...)</c> can read the raw glyph outlines — without this the
        /// Font-object overload of <c>CreateFontAsset</c> logs a warning and returns null (see that
        /// method's own doc comment in the TMP source).</summary>
        private static void EnsureFontDataIncluded(string ttfPath)
        {
            var importer = AssetImporter.GetAtPath(ttfPath) as TrueTypeFontImporter;
            if (importer == null)
                throw new InvalidOperationException($"TmpFontAssetGenerator: no TrueTypeFontImporter at '{ttfPath}' — was the .ttf imported yet?");

            if (importer.includeFontData)
                return;

            importer.includeFontData = true;
            importer.SaveAndReimport();
        }
    }
}
