using System;
using System.Collections.Generic;
using System.IO;
using CapySwarm.Editor.Build;
using CapySwarm.Editor.Import;
using CapySwarm.UI;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Validation
{
    /// <summary>
    /// Read-only comparison of the selected deterministic generated-art surfaces. The expected
    /// representations come from the same in-memory builders used by the writer paths; no writer,
    /// importer, or asset-save entry point is called here.
    /// </summary>
    public static class GeneratedArtFreshnessAudit
    {
        internal enum FreshnessStatus
        {
            Fresh,
            Stale,
            Error,
        }

        internal enum SurfaceKind
        {
            EmojiAtlas,
            EnergyPickup,
            GlowPickup,
            ThemePalette,
        }

        internal sealed class SurfaceDefinition
        {
            internal SurfaceDefinition(string surfaceId, string generatorName, string outputPath, SurfaceKind kind)
            {
                SurfaceId = surfaceId;
                GeneratorName = generatorName;
                OutputPath = outputPath;
                Kind = kind;
            }

            internal string SurfaceId { get; }
            internal string GeneratorName { get; }
            internal string OutputPath { get; }
            internal SurfaceKind Kind { get; }
        }

        internal sealed class SurfaceResult
        {
            private SurfaceResult(SurfaceDefinition surface, FreshnessStatus status, string detail)
            {
                SurfaceId = surface.SurfaceId;
                GeneratorName = surface.GeneratorName;
                OutputPath = surface.OutputPath;
                Status = status;
                Detail = detail ?? string.Empty;
            }

            internal string SurfaceId { get; }
            internal string GeneratorName { get; }
            internal string OutputPath { get; }
            internal FreshnessStatus Status { get; }
            internal string Detail { get; }

            internal bool IsFresh => Status == FreshnessStatus.Fresh;

            internal static SurfaceResult Fresh(SurfaceDefinition surface) =>
                new SurfaceResult(surface, FreshnessStatus.Fresh, string.Empty);

            internal static SurfaceResult Stale(SurfaceDefinition surface, string detail) =>
                new SurfaceResult(surface, FreshnessStatus.Stale, detail);

            internal static SurfaceResult Error(SurfaceDefinition surface, Exception exception) =>
                new SurfaceResult(surface, FreshnessStatus.Error,
                    $"exception={exception.GetType().Name}: {exception.Message}");
        }

        private static readonly SurfaceDefinition[] Registry =
        {
            new SurfaceDefinition(
                "emoji-icon-atlas",
                "EmojiSpriteAssetGenerator",
                EmojiSpriteAssetGenerator.AtlasPath,
                SurfaceKind.EmojiAtlas),
            new SurfaceDefinition(
                "pickup-energy",
                "PickupAssetBuilder",
                PickupAssetBuilder.EnergyIconPath,
                SurfaceKind.EnergyPickup),
            new SurfaceDefinition(
                "pickup-glow",
                "PickupAssetBuilder",
                PickupAssetBuilder.GlowPath,
                SurfaceKind.GlowPickup),
            new SurfaceDefinition(
                "theme-palette",
                "ThemePaletteGenerator",
                ThemePaletteGenerator.AssetPath,
                SurfaceKind.ThemePalette),
        };

        internal static IReadOnlyList<SurfaceDefinition> Surfaces => Registry;

        /// <summary>Runs all four checks without terminating the editor or modifying project state.</summary>
        internal static IReadOnlyList<SurfaceResult> CheckAll()
        {
            var results = new SurfaceResult[Registry.Length];
            for (int i = 0; i < Registry.Length; i++)
            {
                SurfaceDefinition surface = Registry[i];
                try
                {
                    results[i] = CheckSurface(surface);
                }
                catch (Exception exception)
                {
                    results[i] = SurfaceResult.Error(surface, exception);
                }
            }

            return results;
        }

        /// <summary>Headless -executeMethod entry point. Exits 0 only when every surface is fresh.</summary>
        public static void Run()
        {
            int exitCode = 1;
            try
            {
                IReadOnlyList<SurfaceResult> results = CheckAll();
                int stale = 0;
                int errors = 0;
                for (int i = 0; i < results.Count; i++)
                {
                    SurfaceResult result = results[i];
                    if (result.Status == FreshnessStatus.Stale)
                        stale++;
                    else if (result.Status == FreshnessStatus.Error)
                        errors++;

                    if (!result.IsFresh)
                        Console.WriteLine(FormatDiagnostic(result));
                }

                Console.WriteLine($"generated_art_freshness: checked=4 stale={stale} errors={errors}");
                exitCode = stale == 0 && errors == 0 ? 0 : 1;
            }
            catch (Exception exception)
            {
                Console.WriteLine(
                    $"generated_art_freshness: ERROR surface=run generator=GeneratedArtFreshnessAudit " +
                    $"output=<none> detail=exception={exception.GetType().Name}: {exception.Message}");
                Console.WriteLine("generated_art_freshness: checked=0 stale=0 errors=1");
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        internal static string FormatDiagnostic(SurfaceResult result)
        {
            return $"generated_art_freshness: {result.Status.ToString().ToUpperInvariant()} " +
                   $"surface={result.SurfaceId} generator={result.GeneratorName} " +
                   $"output={result.OutputPath} detail={result.Detail}";
        }

        internal static SurfaceResult ComparePngBytes(
            SurfaceDefinition surface,
            int expectedWidth,
            int expectedHeight,
            Color32[] expectedPixels,
            byte[] candidateBytes)
        {
            if (candidateBytes == null || candidateBytes.Length == 0)
                return SurfaceResult.Stale(surface, "missing output");

            var candidate = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!candidate.LoadImage(candidateBytes, markNonReadable: false))
                    return SurfaceResult.Stale(surface, "corrupt or undecodable PNG");

                return ComparePixels(
                    surface,
                    expectedWidth,
                    expectedHeight,
                    expectedPixels,
                    candidate.width,
                    candidate.height,
                    candidate.GetPixels32());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(candidate);
            }
        }

        internal static SurfaceResult ComparePixels(
            SurfaceDefinition surface,
            int expectedWidth,
            int expectedHeight,
            Color32[] expectedPixels,
            int candidateWidth,
            int candidateHeight,
            Color32[] candidatePixels)
        {
            if (expectedPixels == null || candidatePixels == null)
                return SurfaceResult.Stale(surface, "missing pixel data");

            if (expectedWidth != candidateWidth || expectedHeight != candidateHeight)
            {
                return SurfaceResult.Stale(
                    surface,
                    $"dimensions expected={expectedWidth}x{expectedHeight} actual={candidateWidth}x{candidateHeight}");
            }

            int expectedLength = expectedWidth * expectedHeight;
            if (expectedPixels.Length != expectedLength || candidatePixels.Length != expectedLength)
            {
                return SurfaceResult.Stale(
                    surface,
                    $"pixel data length expected={expectedLength} actual={candidatePixels.Length}");
            }

            for (int i = 0; i < expectedLength; i++)
            {
                if (!ColorsEqual(expectedPixels[i], candidatePixels[i]))
                {
                    return SurfaceResult.Stale(
                        surface,
                        $"pixel index={i} expected={FormatColor(expectedPixels[i])} actual={FormatColor(candidatePixels[i])}");
                }
            }

            return SurfaceResult.Fresh(surface);
        }

        internal static SurfaceResult CompareTheme(
            SurfaceDefinition surface,
            ThemePalette expected,
            ThemePalette candidate)
        {
            if (expected == null || candidate == null)
                return SurfaceResult.Stale(surface, "missing ThemePalette object");

            var expectedSerialized = new SerializedObject(expected);
            var candidateSerialized = new SerializedObject(candidate);
            expectedSerialized.UpdateIfRequiredOrScript();
            candidateSerialized.UpdateIfRequiredOrScript();

            SerializedProperty property = expectedSerialized.GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                SerializedProperty candidateProperty = candidateSerialized.FindProperty(property.propertyPath);
                if (candidateProperty == null)
                    return SurfaceResult.Stale(surface, $"property={property.propertyPath} missing");
                if (!SerializedProperty.DataEquals(property, candidateProperty))
                    return SurfaceResult.Stale(surface, $"property={property.propertyPath}");
            }

            return SurfaceResult.Fresh(surface);
        }

        private static SurfaceResult CheckSurface(SurfaceDefinition surface)
        {
            switch (surface.Kind)
            {
                case SurfaceKind.EmojiAtlas:
                    return CheckPng(surface, EmojiSpriteAssetGenerator.BuildAtlasTexture);
                case SurfaceKind.EnergyPickup:
                    return CheckPng(surface, PickupAssetBuilder.BuildEnergyIconTexture);
                case SurfaceKind.GlowPickup:
                    return CheckPng(surface, PickupAssetBuilder.BuildGlowTexture);
                case SurfaceKind.ThemePalette:
                    return CheckTheme(surface);
                default:
                    throw new ArgumentOutOfRangeException(nameof(surface.Kind), surface.Kind, "Unknown generated-art surface.");
            }
        }

        private static SurfaceResult CheckPng(SurfaceDefinition surface, Func<Texture2D> buildExpected)
        {
            Texture2D expected = null;
            try
            {
                expected = buildExpected();
                string outputPath = ResolveOutputPath(surface.OutputPath);
                if (!File.Exists(outputPath))
                    return SurfaceResult.Stale(surface, "missing output");

                byte[] candidateBytes = File.ReadAllBytes(outputPath);
                return ComparePngBytes(
                    surface,
                    expected.width,
                    expected.height,
                    expected.GetPixels32(),
                    candidateBytes);
            }
            finally
            {
                if (expected != null)
                    UnityEngine.Object.DestroyImmediate(expected);
            }
        }

        private static string ResolveOutputPath(string projectRelativePath)
        {
            DirectoryInfo projectRoot = Directory.GetParent(Application.dataPath);
            if (projectRoot == null)
                throw new InvalidOperationException("Unity project root could not be resolved from Application.dataPath.");
            return Path.Combine(projectRoot.FullName, projectRelativePath);
        }

        private static SurfaceResult CheckTheme(SurfaceDefinition surface)
        {
            ThemePalette expected = null;
            try
            {
                expected = ScriptableObject.CreateInstance<ThemePalette>();
                ThemePaletteGenerator.ApplyExpectedState(expected);
                ThemePalette candidate = AssetDatabase.LoadAssetAtPath<ThemePalette>(surface.OutputPath);
                if (candidate == null)
                    return SurfaceResult.Stale(surface, "missing output");
                return CompareTheme(surface, expected, candidate);
            }
            finally
            {
                if (expected != null)
                    UnityEngine.Object.DestroyImmediate(expected);
            }
        }

        private static bool ColorsEqual(Color32 left, Color32 right)
        {
            return left.r == right.r && left.g == right.g && left.b == right.b && left.a == right.a;
        }

        private static string FormatColor(Color32 color)
        {
            return $"({color.r},{color.g},{color.b},{color.a})";
        }
    }
}
