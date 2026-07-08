using CapySwarm.Game;
using CapySwarm.Services;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// full-scene-rebuild pattern as <see cref="GameSceneBuilder"/> (idempotent by construction — the
    /// scene is rebuilt from empty every call).
    ///
    /// Hierarchy (plan "Bootstrap scene: GlobalState + stub save + AudioManager placeholder"):
    ///   GlobalState      — DontDestroyOnLoad singleton (round-start selection + IDevFlags)
    ///   AudioManager     — DontDestroyOnLoad singleton (API-surface-only placeholder)
    ///   BootstrapLoader  — hands off to Game.unity on Start
    ///
    /// Headless entry:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Build.BootstrapSceneBuilder.BuildAll
    /// </summary>
    public static class BootstrapSceneBuilder
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Bootstrap.unity";

        [MenuItem("CapySwarm/Rebuild Bootstrap Scene")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Bootstrap Scene", "Built Bootstrap.unity.", "OK");
        }

        public static void BuildAll()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var globalStateGo = new GameObject("GlobalState");
            globalStateGo.AddComponent<GlobalState>();

            var audioGo = new GameObject("AudioManager");
            audioGo.AddComponent<AudioManager>();

            var loaderGo = new GameObject("BootstrapLoader");
            loaderGo.AddComponent<BootstrapLoader>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("BootstrapSceneBuilder: BuildAll complete (Bootstrap.unity).");
        }
    }
}
