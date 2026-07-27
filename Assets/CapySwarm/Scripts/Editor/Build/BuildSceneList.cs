using System.Linq;
using UnityEditor;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Single source of truth for the FULL build scene list, in shipped-flow order.
    ///
    /// Each scene builder (<see cref="BootstrapSceneBuilder"/>/<see cref="MainMenuSceneBuilder"/>/
    /// <see cref="ArenaSelectSceneBuilder"/>/<see cref="SkinsShopSceneBuilder"/>/
    /// <see cref="GameSceneBuilder"/>) registers itself in <c>EditorBuildSettings</c> independently
    /// (append-if-missing, so re-running any single builder alone stays safe) — but that per-builder
    /// convention only guarantees PRESENCE, not ORDER: the list historically reflected whatever order
    /// the builders happened to run in, not the shipped Bootstrap -&gt; MainMenu -&gt; ArenaSelect -&gt;
    /// SkinsShop -&gt; Game flow. <see cref="ApplyCanonicalOrder"/> is the one place that
    /// resets the list to the exact shipped order — <see cref="BuildScripts"/> calls it before every
    /// real build, and it's re-runnable any time the list drifts (e.g. after rebuilding one scene in
    /// isolation re-appends it at the END instead of its canonical position).
    /// </summary>
    public static class BuildSceneList
    {
        public static readonly string[] CanonicalScenePaths =
        {
            "Assets/CapySwarm/Content/Scenes/Bootstrap.unity",
            "Assets/CapySwarm/Content/Scenes/MainMenu.unity",
            "Assets/CapySwarm/Content/Scenes/ArenaSelect.unity",
            "Assets/CapySwarm/Content/Scenes/SkinsShop.unity",
            "Assets/CapySwarm/Content/Scenes/Game.unity",
        };

        [MenuItem("CapySwarm/Fix Build Scene List Order")]
        public static void ApplyCanonicalOrderMenu()
        {
            ApplyCanonicalOrder();
            EditorUtility.DisplayDialog("Build Scene List", "EditorBuildSettings.scenes reset to canonical order.", "OK");
        }

        public static void ApplyCanonicalOrder()
        {
            EditorBuildSettings.scenes = CanonicalScenePaths
                .Select(path => new EditorBuildSettingsScene(path, true))
                .ToArray();
        }
    }
}
