using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CapySwarm.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CapySwarm.Validation
{
    /// <summary>
    /// Touch-target size audit: touch targets must be at least 44px at the reference resolution,
    /// kept as a permanent audit rather than a one-off check.
    /// Sweeps every scene under <c>Assets/CapySwarm/Content/Scenes/</c> and every prefab under <c>Assets/</c>, flagging
    /// any interactive <see cref="Selectable"/> (Button/Toggle/Slider/TMP_Dropdown — TMP_Dropdown
    /// derives from Selectable too, so one sweep covers all of them, plus anything added later) whose
    /// RectTransform is smaller than <see cref="ThemePalette.MinTouchTargetPx"/> (44px — Apple HIG's
    /// ~44pt minimum) on either axis.
    ///
    /// "At the project's 1080x1920 reference resolution" is the exact same convention every sibling
    /// *SceneTests/*PrefabTests touch-target spot-check already uses (e.g.
    /// <c>SkinsShopSceneTests.SkinsShopScene_BackButtonAndNavTabs_MeetMinimumTouchTargetSize</c>,
    /// <c>TutorialOverlayPrefabTests.Prefab_RealButtons_MeetMinimumTouchTargetSize</c>): read
    /// <c>RectTransform.rect</c> after <see cref="Canvas.ForceUpdateCanvases"/>, with no explicit
    /// Screen/DPI simulation — every project Canvas/CanvasScaler and RectTransform is authored directly
    /// against the 1080x1920 design, so this is generalizing those scattered per-screen
    /// spot checks into one permanent, repo-wide audit rather than inventing a new measurement
    /// technique.
    ///
    /// The audit has no Settings-specific allowlist. The Settings builder explicitly sizes the stock
    /// TMP dropdown item and scrollbar to the same minimum as every project-authored control, so a
    /// future regression in those nested controls fails the normal gate.
    ///
    /// Same "pure Validate(), separate Run() exit-code wrapper" split as
    /// <see cref="UiSceneValidator"/>/<see cref="AssetAudit"/> so this stays unit-testable without
    /// terminating the editor.
    ///
    /// Headless entry point:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Validation.TouchTargetAudit.Run
    /// </summary>
    public static class TouchTargetAudit
    {
        private const string ScenesDir = "Assets/CapySwarm/Content/Scenes";
        private const float FallbackMinTouchTargetPx = 44f;

        public readonly struct Violation
        {
            public readonly string AssetPath;
            public readonly string HierarchyPath;
            public readonly string ComponentType;
            public readonly float Width;
            public readonly float Height;
            public readonly float MinRequired;

            public Violation(string assetPath, string hierarchyPath, string componentType, float width, float height, float minRequired)
            {
                AssetPath = assetPath;
                HierarchyPath = hierarchyPath;
                ComponentType = componentType;
                Width = width;
                Height = height;
                MinRequired = minRequired;
            }

            public override string ToString() =>
                $"{AssetPath} :: {HierarchyPath} ({ComponentType}) {Width:0.#}x{Height:0.#}px, below the {MinRequired:0.#}px minimum";
        }

        public sealed class AuditResult
        {
            public readonly List<Violation> Violations = new List<Violation>();
            public int Checked;
        }

        /// <summary>Entry point for -executeMethod. Exits the editor process.</summary>
        public static void Run()
        {
            int exitCode = 1;
            try
            {
                AuditResult result = Validate();
                string summary = result.Violations.Count == 0
                    ? $"PASS: {result.Checked} interactive controls checked, 0 undersized"
                    : $"FAIL: {result.Checked} interactive controls checked, {result.Violations.Count} undersized";

                Console.WriteLine($"touch_target_audit: {summary}");
                Debug.Log($"touch_target_audit: {summary}");
                foreach (var violation in result.Violations)
                {
                    Console.WriteLine($"  {violation}");
                    Debug.LogError($"touch_target_audit: {violation}");
                }

                exitCode = result.Violations.Count == 0 ? 0 : 1;
            }
            catch (Exception e)
            {
                Console.WriteLine($"touch_target_audit: ERROR {e.GetType().Name}: {e.Message}");
                Debug.LogError($"touch_target_audit: ERROR {e}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        /// <summary>Runs the sweep and returns full results. Separated from <see cref="Run"/> so it
        /// stays unit-testable without terminating the editor (mirrors
        /// <c>UiSceneValidator.Validate</c>/<c>AssetAudit.Audit</c>).</summary>
        public static AuditResult Validate()
        {
            var result = new AuditResult();
            float minSize = LoadMinTouchTargetPx();

            if (Directory.Exists(ScenesDir))
            {
                foreach (string scenePath in Directory.GetFiles(ScenesDir, "*.unity", SearchOption.AllDirectories)
                             .Select(p => p.Replace('\\', '/'))
                             .OrderBy(p => p, StringComparer.Ordinal))
                {
                    ValidateScene(scenePath, minSize, result);
                }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab").OrderBy(g => g, StringComparer.Ordinal))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/", StringComparison.Ordinal))
                    continue; // ignore Packages/ prefabs -- not this project's code to fix.

                ValidatePrefab(path, minSize, result);
            }

            return result;
        }

        private static float LoadMinTouchTargetPx()
        {
            var palette = ThemePalette.Load();
            return palette != null ? palette.MinTouchTargetPx : FallbackMinTouchTargetPx;
        }

        private static void ValidateScene(string scenePath, float minSize, AuditResult result)
        {
            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                if (!scene.IsValid())
                    return;

                Canvas.ForceUpdateCanvases();

                foreach (var root in scene.GetRootGameObjects())
                    WalkForUndersizedSelectables(root.transform, null, scenePath, minSize, result);
            }
            finally
            {
                if (scene.IsValid())
                    EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static void ValidatePrefab(string prefabPath, float minSize, AuditResult result)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                return;

            // Cheap pre-check directly on the saved asset (no live Canvas needed for presence) -- most
            // prefabs in this project (arena props, VFX, non-UI content) carry zero Selectables, so
            // skip the instantiate+Canvas-layout-pass cost for all of them.
            if (prefab.GetComponentsInChildren<Selectable>(true).Length == 0)
                return;

            // A LayoutGroup-driven RectTransform only reflects its computed size after a real Canvas
            // layout pass has run against a LIVE instance -- same trap every sibling *PrefabTests
            // touch-target test documents (e.g.
            // TutorialOverlayPrefabTests.Prefab_RealButtons_MeetMinimumTouchTargetSize).
            var canvasGo = new GameObject("TouchTargetAuditCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                GameObject instance = UnityEngine.Object.Instantiate(prefab);
                instance.name = prefab.name; // strip Instantiate's "(Clone)" suffix from the reported path.
                instance.transform.SetParent(canvasGo.transform, false);
                Canvas.ForceUpdateCanvases();

                // stopAt: instance.transform -- the reported hierarchy path must match the prefab's OWN
                // authored hierarchy, not this audit's scratch instantiation scaffold (a bare host
                // Canvas has no bearing on the asset and would make any future allowlist entry keyed on
                // this class's own instantiation-order implementation detail).
                WalkForUndersizedSelectables(instance.transform, instance.transform, prefabPath, minSize, result);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        private static void WalkForUndersizedSelectables(Transform root, Transform stopAt, string assetPath, float minSize, AuditResult result)
        {
            foreach (var selectable in root.GetComponentsInChildren<Selectable>(true))
            {
                result.Checked++;
                var rect = ((RectTransform)selectable.transform).rect;

                if (rect.width < minSize || rect.height < minSize)
                {
                    string hierarchyPath = GetHierarchyPath(selectable.transform, stopAt);
                    result.Violations.Add(new Violation(assetPath, hierarchyPath,
                        selectable.GetType().Name, rect.width, rect.height, minSize));
                }
            }
        }

        // Identical to AssetAudit.GetHierarchyPath/UiSceneValidator.GetPath, plus an optional stop
        // boundary (used for prefab instances, where the true root is this audit's own scratch host
        // Canvas, not part of the asset) -- not unified since none is public and there's no shared call
        // site today. Unify if any of the three evolves.
        private static string GetHierarchyPath(Transform t, Transform stopAt = null)
        {
            string path = t.name;
            while (t.parent != null && t != stopAt)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}
