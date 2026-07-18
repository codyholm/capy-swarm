namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using NUnit.Framework;
    using CapySwarm.Validation;

    [TestFixture]
    public sealed class ShaderFindAuditTests
    {
        private string _projectRoot;

        [SetUp]
        public void SetUp()
        {
            _projectRoot = Path.Combine(Path.GetTempPath(), "capy_shader_find_audit_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_projectRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_projectRoot))
                Directory.Delete(_projectRoot, recursive: true);
        }

        [Test]
        public void FindRuntimeShaderFindViolations_StringsCannotHideCallsAndCommentsPreserveLines()
        {
            WriteSource(
                "Assets/CapySwarm/Scripts/Runtime/Game/RuntimeHit.cs",
                "public sealed class RuntimeHit\n" +
                "{\n" +
                "    public void Build()\n" +
                "    {\n" +
                "        string url = \"https://example.test\"; Shader.Find(\"CaughtAfterUrl\");\n" +
                "        string blockOpen = \"/*\";\n" +
                "        Shader.Find(\"CaughtBetweenMarkers\");\n" +
                "        string blockClose = \"*/\";\n" +
                "        string verbatim = @\"// literal\"; Shader.Find(\"CaughtAfterVerbatim\");\n" +
                "        string interpolated = $\"// literal\"; Shader.Find(\"CaughtAfterInterpolated\");\n" +
                "        char slash = '/'; Shader.Find(\"CaughtAfterCharacter\");\n" +
                "        // Shader.Find(\"IgnoredLineComment\")\n" +
                "        /*\n" +
                "        Shader.Find(\"IgnoredBlockComment\")\n" +
                "        */\n" +
                "        Shader.Find(\"CaughtAfterRealComments\");\n" +
                "    }\n" +
                "}\n");

            List<string> violations = AssetAudit.FindRuntimeShaderFindViolations(_projectRoot);

            Assert.That(violations, Has.Count.EqualTo(6));
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/RuntimeHit.cs:5");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/RuntimeHit.cs:7");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/RuntimeHit.cs:9");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/RuntimeHit.cs:10");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/RuntimeHit.cs:11");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/RuntimeHit.cs:16");
            AssertContains(violations, "serialized shader or material reference");
        }

        [Test]
        public void FindRuntimeShaderFindViolations_OnlyExactGlowAllowlistAndRootEditorSourcesPass()
        {
            WriteSource(
                "Assets/CapySwarm/Scripts/Runtime/UI/Glow/GlowMaterialCache.cs",
                "public sealed class GlowMaterialCache\n" +
                "{\n" +
                "    private const string ShaderName = \"Allowed\";\n" +
                "    void Build() { string warning = \"Shader.Find('{ShaderName}')\"; Shader.Find(ShaderName); }\n" +
                "}\n");
            WriteSource(
                "Assets/CapySwarm/Scripts/Editor/Build/EditorBuilder.cs",
                "public sealed class EditorBuilder { void Build() { Shader.Find(\"EditorOnly\"); } }\n");

            List<string> initialViolations = AssetAudit.FindRuntimeShaderFindViolations(_projectRoot);

            Assert.That(initialViolations, Is.Empty);

            WriteSource(
                "Assets/CapySwarm/Scripts/Runtime/UI/Glow/GlowMaterialCache.cs",
                "public sealed class GlowMaterialCache\n" +
                "{\n" +
                "    private const string ShaderName = \"Allowed\";\n" +
                "    void Build() { string warning = \"Shader.Find('{ShaderName}')\"; Shader.Find(ShaderName); }\n" +
                "    void Extra() { Shader.Find(\"Rejected\"); }\n" +
                "}\n");
            WriteSource(
                "Assets/CapySwarm/Scripts/Runtime/UI/Glow/GlowMaterialCacheCopy.cs",
                "public sealed class GlowMaterialCacheCopy { void Build() { Shader.Find(\"Rejected\"); } }\n");

            List<string> violations = AssetAudit.FindRuntimeShaderFindViolations(_projectRoot);

            Assert.That(violations, Has.Count.EqualTo(2));
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/UI/Glow/GlowMaterialCache.cs:5");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/UI/Glow/GlowMaterialCacheCopy.cs:1");
        }

        [Test]
        public void FindRuntimeShaderFindViolations_InterpolationExpressionsPreserveCallsAndIgnoreComments()
        {
            WriteSource(
                "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationHit.cs",
                "using System;\n" +
                "public sealed class InterpolationHit\n" +
                "{\n" +
                "    public void Build()\n" +
                "    {\n" +
                "        string regular = $\"{new Uri(\"https://example.test\")}\"; Shader.Find(\"CaughtAfterRegularExpression\");\n" +
                "        string verbatim = $@\"{new Uri(\"https://example.test\")}\"; Shader.Find(\"CaughtAfterVerbatimExpression\");\n" +
                "        string commented = $\"{1 /* Shader.Find(\"IgnoredInInterpolationComment\") */ + 2}\"; Shader.Find(\"CaughtAfterInterpolationComment\");\n" +
                "        string nested = $\"{new[] { $\"// {new Uri(\"https://inner.test\")}\", @\"/*\", '/' }.Length}\"; Shader.Find(\"CaughtAfterNestedExpression\");\n" +
                "    }\n" +
                "}\n");

            List<string> violations = AssetAudit.FindRuntimeShaderFindViolations(_projectRoot);

            Assert.That(violations, Has.Count.EqualTo(4));
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationHit.cs:6");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationHit.cs:7");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationHit.cs:8");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationHit.cs:9");
        }

        [Test]
        public void FindRuntimeShaderFindViolations_InterpolationFormatsPreserveCallsAndExpressionComments()
        {
            WriteSource(
                "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationFormatHit.cs",
                "using System;\n" +
                "public sealed class InterpolationFormatHit\n" +
                "{\n" +
                "    public void Build()\n" +
                "    {\n" +
                "        string regular = $\"{1:http://example.test}\"; Shader.Find(\"CaughtAfterRegularFormat\");\n" +
                "        string aligned = $\"{1,10:http://example.test}\"; Shader.Find(\"CaughtAfterAlignmentFormat\");\n" +
                "        string indexer = $\"{items?[0]:http://example.test}\"; Shader.Find(\"CaughtAfterNullConditionalIndexerFormat\");\n" +
                "        string nullableAligned = $\"{value as int?,10:http://example.test}\"; Shader.Find(\"CaughtAfterNullableAlignmentFormat\");\n" +
                "        string nullableGeneric = $\"{value as System.Collections.Generic.List<int?>:http://example.test}\"; Shader.Find(\"CaughtAfterNullableGenericFormat\");\n" +
                "        string verbatim = $@\"{1:/* format */}\"; Shader.Find(\"CaughtAfterVerbatimFormat\");\n" +
                "        string ternary = $\"{(true ? 1 : 2 /* Shader.Find(\"IgnoredInTernaryExpression\") */)}\"; Shader.Find(\"CaughtAfterTernary\");\n" +
                "        string alias = $\"{global::System.String.Empty /* Shader.Find(\"IgnoredInAliasExpression\") */}\"; Shader.Find(\"CaughtAfterAlias\");\n" +
                "    }\n" +
                "}\n");

            List<string> violations = AssetAudit.FindRuntimeShaderFindViolations(_projectRoot);

            Assert.That(violations, Has.Count.EqualTo(8));
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationFormatHit.cs:6");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationFormatHit.cs:7");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationFormatHit.cs:8");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationFormatHit.cs:9");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationFormatHit.cs:10");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationFormatHit.cs:11");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationFormatHit.cs:12");
            AssertContains(violations, "Assets/CapySwarm/Scripts/Runtime/Game/InterpolationFormatHit.cs:13");
        }

        private static void AssertContains(List<string> violations, string expectedText)
        {
            Assert.That(violations.Exists(violation => violation.Contains(expectedText)), Is.True,
                $"Expected a violation containing '{expectedText}'.");
        }

        private void WriteSource(string relativePath, string source)
        {
            string path = Path.Combine(_projectRoot, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, source);
        }
    }
}
