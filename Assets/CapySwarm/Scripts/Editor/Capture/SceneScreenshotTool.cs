using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CapySwarm.Editor.Capture
{
    /// <summary>
    /// Generic "open a scene headlessly, render its own Camera to a PNG" tool — a permanent, reusable
    /// visual-QA capture for whichever screen scene needs a quick sign-off/regression screenshot.
    /// Unlike <see cref="ThemeReferenceCaptureTool"/> (which builds a synthetic throwaway
    /// Canvas/Camera in isolation to prove a GlowStyle recipe), this renders the REAL scene as-authored
    /// by its SceneBuilder — first consumer is MainMenu.unity.
    ///
    /// Headless entry:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Capture.SceneScreenshotTool.CaptureMainMenu
    /// </summary>
    public static class SceneScreenshotTool
    {
        private const string OutputDir = ".artifacts/shots/main-menu";
        private const string ArenaSelectOutputDir = ".artifacts/shots/arena-select";

        [MenuItem("CapySwarm/Theme/Capture Main Menu Screenshot")]
        public static void CaptureMainMenuMenu()
        {
            CaptureScene("Assets/CapySwarm/Content/Scenes/MainMenu.unity", OutputDir, "main_menu.png", 1080, 1920);
            Debug.Log($"SceneScreenshotTool: wrote {OutputDir}/main_menu.png");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void CaptureMainMenu()
        {
            int exit = 1;
            try
            {
                CaptureScene("Assets/CapySwarm/Content/Scenes/MainMenu.unity", OutputDir, "main_menu.png", 1080, 1920);
                Console.WriteLine("scene_screenshot_tool: OK");
                exit = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"SceneScreenshotTool.CaptureMainMenu failed: {ex}");
                Console.WriteLine($"scene_screenshot_tool: FAIL — {ex.Message}");
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        [MenuItem("CapySwarm/Theme/Capture Arena Select Screenshot")]
        public static void CaptureArenaSelectMenu()
        {
            CaptureScene("Assets/CapySwarm/Content/Scenes/ArenaSelect.unity", ArenaSelectOutputDir, "arena_select.png", 1080, 1920);
            Debug.Log($"SceneScreenshotTool: wrote {ArenaSelectOutputDir}/arena_select.png");
        }

        /// <summary>Headless -executeMethod entry point (this tool's second consumer).
        /// Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void CaptureArenaSelect()
        {
            int exit = 1;
            try
            {
                CaptureScene("Assets/CapySwarm/Content/Scenes/ArenaSelect.unity", ArenaSelectOutputDir, "arena_select.png", 1080, 1920);
                Console.WriteLine("scene_screenshot_tool: OK");
                exit = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"SceneScreenshotTool.CaptureArenaSelect failed: {ex}");
                Console.WriteLine($"scene_screenshot_tool: FAIL — {ex.Message}");
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        private static void CaptureScene(string scenePath, string outputDir, string fileName, int width, int height)
        {
            if (!Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            try
            {
                Camera camera = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    camera = root.GetComponentInChildren<Camera>(true);
                    if (camera != null)
                        break;
                }
                if (camera == null)
                    throw new InvalidOperationException($"SceneScreenshotTool: no Camera found in '{scenePath}'.");

                // Real game scenes use RenderMode.ScreenSpaceOverlay canvases (GameSceneBuilder's own
                // convention) — an Overlay canvas is composited directly onto the final display,
                // bypassing camera.Render()/targetTexture ENTIRELY (confirmed empirically: a first
                // attempt without this fix rendered a fully black PNG despite a correctly-configured
                // camera). Temporarily flip every Canvas in the scene to ScreenSpaceCamera pointed at
                // the capture camera so camera.Render() actually picks it up, then restore afterward —
                // this scene is never saved back to disk, so the flip is purely in-memory for capture.
                var canvases = new System.Collections.Generic.List<Canvas>();
                foreach (var root in scene.GetRootGameObjects())
                    canvases.AddRange(root.GetComponentsInChildren<Canvas>(true));

                var previousRenderModes = new RenderMode[canvases.Count];
                var previousWorldCameras = new Camera[canvases.Count];
                for (int i = 0; i < canvases.Count; i++)
                {
                    previousRenderModes[i] = canvases[i].renderMode;
                    previousWorldCameras[i] = canvases[i].worldCamera;
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = camera;
                    canvases[i].planeDistance = 1f;
                }

                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "SceneScreenshotRT" };
                var previousTarget = camera.targetTexture;
                camera.targetTexture = rt;
                camera.aspect = (float)width / height;

                // A ScreenSpaceCamera canvas still respects the camera's culling mask (unlike
                // ScreenSpaceOverlay, which ignores it entirely) — a scene built with cullingMask=0
                // (e.g. MainMenuSceneBuilder's "pure UI scene, nothing in World space" camera) rendered
                // fully black here until this was force-opened to everything for the capture.
                var previousCullingMask = camera.cullingMask;
                camera.cullingMask = ~0;

                Canvas.ForceUpdateCanvases();
                camera.Render();

                camera.cullingMask = previousCullingMask;

                for (int i = 0; i < canvases.Count; i++)
                {
                    canvases[i].renderMode = previousRenderModes[i];
                    canvases[i].worldCamera = previousWorldCameras[i];
                }

                var previousActive = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = previousActive;

                File.WriteAllBytes(Path.Combine(outputDir, fileName), tex.EncodeToPNG());

                UnityEngine.Object.DestroyImmediate(tex);
                camera.targetTexture = previousTarget;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
            finally
            {
                // Deliberately does not close/remove the scene — CaptureScene opened it Single (fully
                // replacing whatever was loaded), matching a real player scene switch; nothing to
                // restore it to. Callers running this standalone (not as part of a bigger batch) don't
                // need the scene closed since the process exits right after via CaptureMainMenu.
            }
        }
    }
}
