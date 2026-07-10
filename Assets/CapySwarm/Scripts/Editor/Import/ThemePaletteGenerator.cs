using System;
using System.IO;
using CapySwarm.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public static class ThemePaletteGenerator
    {
        private const string OutputDir = "Assets/CapySwarm/Content/Resources/Theme";
        private const string AssetPath = OutputDir + "/ThemePalette.asset";

        private const string KenneyFuturePath = "Assets/CapySwarm/Content/Fonts/Generated/KenneyFuture SDF.asset";
        private const string NunitoRegularPath = "Assets/CapySwarm/Content/Fonts/Generated/Nunito-Regular SDF.asset";
        private const string NunitoBoldPath = "Assets/CapySwarm/Content/Fonts/Generated/Nunito-Bold SDF.asset";
        private const string EmojiSpriteAssetPath = "Assets/CapySwarm/Content/Fonts/Generated/EmojiSpriteAsset.asset";
        private const string GlowShaderPath = "Assets/CapySwarm/Content/Art/UI/Shaders/CapyGlowRect.shader";

        [MenuItem("CapySwarm/Theme/Generate Theme Palette")]
        public static void GenerateMenu()
        {
            Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("ThemePaletteGenerator: rebuilt ThemePalette.asset.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void GenerateAll()
        {
            int exit = 1;
            try
            {
                Build();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Console.WriteLine("theme_palette_generator: OK");
                exit = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"ThemePaletteGenerator.GenerateAll failed: {ex}");
                Console.WriteLine($"theme_palette_generator: FAIL — {ex.Message}");
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        /// <summary>Convenience one-shot: runs the font + emoji generators, then this one, in the
        /// required order — the sequence the sign-off capture tool and headless gate scripts should
        /// call rather than invoking the three generators individually.</summary>
        public static void GenerateFoundationAssets()
        {
            int exit = 1;
            try
            {
                // Both classes expose GenerateAllInternal as `internal` specifically so this combined
                // entry point can call them directly (same CapySwarm.Editor assembly) without going
                // through their own GenerateAll — which calls EditorApplication.Exit on completion and
                // would abort this run before ThemePalette gets built.
                TmpFontAssetGenerator.GenerateAllInternal();
                EmojiSpriteAssetGenerator.GenerateAllInternal();
                Build();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Console.WriteLine("theme_foundation_generator: OK");
                exit = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"ThemePaletteGenerator.GenerateFoundationAssets failed: {ex}");
                Console.WriteLine($"theme_foundation_generator: FAIL — {ex.Message}");
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        private static void Build()
        {
            if (!Directory.Exists(OutputDir))
                Directory.CreateDirectory(OutputDir);

            var palette = AssetDatabase.LoadAssetAtPath<ThemePalette>(AssetPath);
            bool isNew = palette == null;
            if (isNew)
            {
                palette = ScriptableObject.CreateInstance<ThemePalette>();
            }
            else
            {
                // Reset every field to the CURRENT C# defaults before rewiring the asset references
                // below. Unity only applies a field's initializer to a BRAND NEW asset — changing a
                // GlowStyle/Color/float default in ThemePalette.cs never retroactively updates an
                // already-serialized ThemePalette.asset on disk, so re-running this generator against
                // an existing asset would otherwise silently keep stale preset values forever (a real
                // had only ever rewired font/shader references, never the presets themselves).
                var fresh = ScriptableObject.CreateInstance<ThemePalette>();
                EditorUtility.CopySerialized(fresh, palette);
                UnityEngine.Object.DestroyImmediate(fresh);
            }

            palette.KenneyFuture = LoadRequired<TMP_FontAsset>(KenneyFuturePath);
            palette.NunitoRegular = LoadRequired<TMP_FontAsset>(NunitoRegularPath);
            palette.NunitoBold = LoadRequired<TMP_FontAsset>(NunitoBoldPath);
            palette.EmojiSpriteAsset = LoadRequired<TMP_SpriteAsset>(EmojiSpriteAssetPath);
            palette.GlowShader = LoadRequired<Shader>(GlowShaderPath);

            if (isNew)
                AssetDatabase.CreateAsset(palette, AssetPath);
            else
                EditorUtility.SetDirty(palette);
        }

        private static T LoadRequired<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
                throw new InvalidOperationException(
                    $"ThemePaletteGenerator: required asset not found at '{path}'. Run " +
                    "TmpFontAssetGenerator/EmojiSpriteAssetGenerator (or GenerateFoundationAssets) first.");
            return asset;
        }
    }
}
