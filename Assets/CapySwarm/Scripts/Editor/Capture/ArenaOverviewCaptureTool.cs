using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CapySwarm.Editor.Capture
{
    /// <summary>
    /// Renders each arena prefab full-frame -- floor + every prop, straight from the prefab with no
    /// ArenaLoader and no gameplay -- to a square PNG for overview comparison against the reference
    /// arena layouts. The intended use is verifying the build-time layout stretch actually spreads
    /// props across the whole floor instead of clustering them near spawn; it renders the prefab's own
    /// content (the single source of truth for obstacle/decor positions), independent of the runtime
    /// arena-load path.
    ///
    /// Standalone editor capture, following the <see cref="SceneScreenshotTool"/> /
    /// <see cref="ThemeReferenceCaptureTool"/> precedent: a throwaway empty scene + orthographic camera
    /// + RenderTexture per arena, torn down immediately. Nothing is saved back to disk.
    ///
    /// Headless entry:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Capture.ArenaOverviewCaptureTool.CaptureAll
    /// </summary>
    public static class ArenaOverviewCaptureTool
    {
        private const string OutputDir = ".artifacts/shots/arena-overviews";
        private const int RenderSize = 2160;

        // Orthographic half-size framing exactly the 101.25-unit-square arena bounds
        // (ArenaDefinition.DefaultWorldBoundsUnits is centered on origin, so half of 101.25). Square RT
        // + aspect 1 makes the frame match the square arena edge-to-edge.
        private const float CameraHalfSize = 50.625f;

        private static readonly (string Name, string PrefabPath)[] Arenas =
        {
            ("Mall", "Assets/CapySwarm/Content/Prefabs/Arenas/Mall.prefab"),
            ("Ohio", "Assets/CapySwarm/Content/Prefabs/Arenas/Ohio.prefab"),
            ("NightMarket", "Assets/CapySwarm/Content/Prefabs/Arenas/NightMarket.prefab"),
            ("PoolParty", "Assets/CapySwarm/Content/Prefabs/Arenas/PoolParty.prefab"),
            ("VolcanoValley", "Assets/CapySwarm/Content/Prefabs/Arenas/VolcanoValley.prefab"),
            ("Backrooms", "Assets/CapySwarm/Content/Prefabs/Arenas/Backrooms.prefab"),
        };

        [MenuItem("CapySwarm/Capture Arena Overviews")]
        public static void CaptureMenu()
        {
            CaptureAllInternal();
            Debug.Log($"ArenaOverviewCaptureTool: wrote {Arenas.Length} overviews to {OutputDir}/");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void CaptureAll()
        {
            int exit = 1;
            try
            {
                CaptureAllInternal();
                Console.WriteLine("arena_overview_capture: OK");
                exit = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"ArenaOverviewCaptureTool.CaptureAll failed: {ex}");
                Console.WriteLine($"arena_overview_capture: FAIL — {ex.Message}");
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        private static void CaptureAllInternal()
        {
            if (!Directory.Exists(OutputDir))
                Directory.CreateDirectory(OutputDir);

            foreach (var arena in Arenas)
                CaptureArena(arena.Name, arena.PrefabPath);
        }

        private static void CaptureArena(string name, string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                throw new InvalidOperationException($"Arena prefab not found at '{prefabPath}'.");

            // Fresh empty scene per arena so nothing from a previous arena lingers in the frame.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var instance = (GameObject)UnityEngine.Object.Instantiate(prefab);
            instance.transform.position = Vector3.zero;

            // Hide the authored floor sprite: at runtime it is hidden and replaced by the procedural
            // arena fill, and in this raw render path it can draw over the props on some arenas
            // (observed on Mall), hiding exactly what an overview exists to show. The overview
            // verifies PROP LAYOUT; the camera's solid clear color stands in for the floor.
            var authoredBackground = instance.transform.Find("Background");
            if (authoredBackground != null)
            {
                var backgroundRenderer = authoredBackground.GetComponent<SpriteRenderer>();
                if (backgroundRenderer != null)
                    backgroundRenderer.enabled = false;
            }

            var cameraGo = new GameObject("OverviewCamera", typeof(Camera));
            try
            {
                var camera = cameraGo.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = CameraHalfSize; // half-height in world units
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.transform.rotation = Quaternion.identity;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black; // arena Background sprite covers the frame; black shows any gap
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100f;
                camera.cullingMask = ~0;

                RenderTexture rt = null;
                Texture2D tex = null;
                try
                {
                    rt = new RenderTexture(RenderSize, RenderSize, 24, RenderTextureFormat.ARGB32)
                        { name = "ArenaOverviewRT_" + name };
                    camera.targetTexture = rt;
                    // Assign aspect AFTER targetTexture: a camera with a targetTexture auto-syncs its aspect
                    // to the texture, but that sync may not have run yet inside a single -executeMethod call
                    // (no frame boundary crossed) -- set it explicitly so the square frustum matches the RT.
                    camera.aspect = 1f;

                    // Render twice, read after the second: the FIRST camera render in a fresh batchmode
                    // editor process misses nested-prefab-instance sprites (observed reproducibly on
                    // whichever arena captures first — floor drew, props didn't; the very next render in
                    // the same process is complete). A discarded warm-up render per arena is cheap and
                    // makes the capture order-independent.
                    camera.Render();
                    camera.Render();

                    var previousActive = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex = new Texture2D(RenderSize, RenderSize, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, RenderSize, RenderSize), 0, 0);
                    tex.Apply();
                    RenderTexture.active = previousActive;

                    File.WriteAllBytes(Path.Combine(OutputDir, name + ".png"), tex.EncodeToPNG());
                }
                finally
                {
                    if (tex != null)
                        UnityEngine.Object.DestroyImmediate(tex);
                    camera.targetTexture = null;
                    if (rt != null)
                    {
                        rt.Release();
                        UnityEngine.Object.DestroyImmediate(rt);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cameraGo);
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }
    }
}
