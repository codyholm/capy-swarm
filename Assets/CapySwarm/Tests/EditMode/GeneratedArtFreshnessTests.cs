namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using CapySwarm.Editor.Import;
    using CapySwarm.UI;
    using CapySwarm.Validation;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;

    [TestFixture]
    public sealed class GeneratedArtFreshnessTests
    {
        [Test]
        public void Registry_ContainsExactlyTheFourSelectedSurfacesInOrder()
        {
            IReadOnlyList<GeneratedArtFreshnessAudit.SurfaceDefinition> surfaces =
                GeneratedArtFreshnessAudit.Surfaces;

            Assert.AreEqual(4, surfaces.Count);
            AssertSurface(surfaces[0], "emoji-icon-atlas", "EmojiSpriteAssetGenerator",
                "Assets/CapySwarm/Content/Art/UI/Icons/EmojiIconAtlas.png");
            AssertSurface(surfaces[1], "pickup-energy", "PickupAssetBuilder",
                "Assets/CapySwarm/Content/Art/Pickups/energy.png");
            AssertSurface(surfaces[2], "pickup-glow", "PickupAssetBuilder",
                "Assets/CapySwarm/Content/Art/Pickups/glow.png");
            AssertSurface(surfaces[3], "theme-palette", "ThemePaletteGenerator",
                "Assets/CapySwarm/Content/Resources/Theme/ThemePalette.asset");
        }

        [Test]
        public void CheckAll_CurrentTrackedOutputs_AreFresh()
        {
            IReadOnlyList<GeneratedArtFreshnessAudit.SurfaceResult> results =
                GeneratedArtFreshnessAudit.CheckAll();
            var nonFresh = results
                .Where(result => result.Status != GeneratedArtFreshnessAudit.FreshnessStatus.Fresh)
                .Select(GeneratedArtFreshnessAudit.FormatDiagnostic)
                .ToArray();

            Assert.AreEqual(4, results.Count);
            Assert.IsEmpty(nonFresh, string.Join("; ", nonFresh));
        }

        [Test]
        public void ComparePixels_ChangedCandidatePixel_IsStaleWithStableOwnership()
        {
            GeneratedArtFreshnessAudit.SurfaceDefinition surface = GeneratedArtFreshnessAudit.Surfaces[1];
            var expected = new[]
            {
                new Color32(1, 2, 3, 4), new Color32(5, 6, 7, 8),
                new Color32(9, 10, 11, 12), new Color32(13, 14, 15, 16),
            };
            var candidate = (Color32[])expected.Clone();
            candidate[2] = new Color32(99, 10, 11, 12);

            GeneratedArtFreshnessAudit.SurfaceResult result = GeneratedArtFreshnessAudit.ComparePixels(
                surface, 2, 2, expected, 2, 2, candidate);
            string diagnostic = GeneratedArtFreshnessAudit.FormatDiagnostic(result);

            Assert.AreEqual(GeneratedArtFreshnessAudit.FreshnessStatus.Stale, result.Status);
            StringAssert.Contains("surface=pickup-energy", diagnostic);
            StringAssert.Contains("generator=PickupAssetBuilder", diagnostic);
            StringAssert.Contains("output=Assets/CapySwarm/Content/Art/Pickups/energy.png", diagnostic);
            StringAssert.Contains("pixel index=2", diagnostic);
        }

        [Test]
        public void CompareTheme_ChangedTransientProperty_IsStaleWithPropertyPath()
        {
            var expected = ScriptableObject.CreateInstance<ThemePalette>();
            var candidate = ScriptableObject.CreateInstance<ThemePalette>();
            try
            {
                ThemePaletteGenerator.ApplyExpectedState(expected);
                ThemePaletteGenerator.ApplyExpectedState(candidate);

                var serialized = new SerializedObject(candidate);
                serialized.FindProperty("DarkBg").colorValue = Color.red;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                GeneratedArtFreshnessAudit.SurfaceResult result = GeneratedArtFreshnessAudit.CompareTheme(
                    GeneratedArtFreshnessAudit.Surfaces[3], expected, candidate);

                Assert.AreEqual(GeneratedArtFreshnessAudit.FreshnessStatus.Stale, result.Status);
                StringAssert.Contains("property=DarkBg", result.Detail);
            }
            finally
            {
                Object.DestroyImmediate(expected);
                Object.DestroyImmediate(candidate);
            }
        }

        [Test]
        public void ComparePngBytes_CorruptCandidate_IsStaleWithStableOwnership()
        {
            GeneratedArtFreshnessAudit.SurfaceDefinition surface = GeneratedArtFreshnessAudit.Surfaces[2];
            var expected = new[] { new Color32(255, 255, 255, 255) };

            GeneratedArtFreshnessAudit.SurfaceResult result = GeneratedArtFreshnessAudit.ComparePngBytes(
                surface, 1, 1, expected, new byte[] { 0x01, 0x02, 0x03 });
            string diagnostic = GeneratedArtFreshnessAudit.FormatDiagnostic(result);

            Assert.AreEqual(GeneratedArtFreshnessAudit.FreshnessStatus.Stale, result.Status);
            StringAssert.Contains("surface=pickup-glow", diagnostic);
            StringAssert.Contains("generator=PickupAssetBuilder", diagnostic);
            StringAssert.Contains("output=Assets/CapySwarm/Content/Art/Pickups/glow.png", diagnostic);
            StringAssert.Contains("corrupt or undecodable PNG", diagnostic);
        }

        private static void AssertSurface(
            GeneratedArtFreshnessAudit.SurfaceDefinition surface,
            string surfaceId,
            string generatorName,
            string outputPath)
        {
            Assert.AreEqual(surfaceId, surface.SurfaceId);
            Assert.AreEqual(generatorName, surface.GeneratorName);
            Assert.AreEqual(outputPath, surface.OutputPath);
        }
    }
}
