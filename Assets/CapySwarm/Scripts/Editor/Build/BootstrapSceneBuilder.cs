using System.Linq;
using CapySwarm.Game;
using CapySwarm.Services;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors <c>Assets/CapySwarm/Content/Scenes/Bootstrap.unity</c> PROGRAMMATICALLY, the same
    /// full-scene-rebuild pattern as <see cref="GameSceneBuilder"/> (idempotent by construction — the
    /// scene is rebuilt from empty every call).
    ///
    /// Hierarchy:
    ///   GlobalState      — DontDestroyOnLoad singleton (round-start selection + IDevFlags)
    ///   AudioManager     — DontDestroyOnLoad singleton, wired to CapyMixer.mixer + all 10 audio
    ///                      clips (see <see cref="WireAudioManager"/>)
    ///   BootstrapLoader  — hands off to MainMenu.unity on Start
    ///
    /// Headless entry:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Build.BootstrapSceneBuilder.BuildAll
    /// </summary>
    public static class BootstrapSceneBuilder
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Bootstrap.unity";

        private const string SfxRoot = "Assets/CapySwarm/Content/Audio/SFX/";
        private const string MusicClipPath = "Assets/CapySwarm/Content/Audio/Music/game_music.wav";

        private static readonly (SFX Sfx, string Path)[] SfxAssetPaths =
        {
            (SFX.ButtonClick, SfxRoot + "click1.ogg"),
            (SFX.ButtonHover, SfxRoot + "rollover6.ogg"),
            (SFX.Toggle, SfxRoot + "switch1.ogg"),
            (SFX.FoodPickup, SfxRoot + "pepSound1.ogg"),
            (SFX.CoinPickup, SfxRoot + "powerUp2.ogg"),
            (SFX.ShieldPickup, SfxRoot + "impactGeneric_light_000.ogg"),
            (SFX.Grow, SfxRoot + "powerUp1.ogg"),
            (SFX.HitObstacle, SfxRoot + "impactPunch_medium_001.ogg"),
            (SFX.Damage, SfxRoot + "impactSoft_heavy_000.ogg"),
        };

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
            var audioManager = audioGo.AddComponent<AudioManager>();
            WireAudioManager(audioManager);

            var loaderGo = new GameObject("BootstrapLoader");
            loaderGo.AddComponent<BootstrapLoader>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("BootstrapSceneBuilder: BuildAll complete (Bootstrap.unity).");
        }

        // Unlike GameSceneBuilder/MainMenuSceneBuilder/
        // ArenaSelectSceneBuilder/SkinsShopSceneBuilder, this builder never registered Bootstrap.unity
        // in EditorBuildSettings — real builds need Bootstrap as scene 0 for the Bootstrap->MainMenu
        // flow. Mirrors GameSceneBuilder.RegisterSceneInBuildSettings exactly (append-if-missing).
        private static void RegisterSceneInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath))
                return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>Wires the AudioManager's serialized mixer-group + clip
        /// references via <c>SerializedObject</c> (same pattern GameSceneBuilder uses for every
        /// other private-field cross-reference) rather than public setters, so the fields stay
        /// private/Inspector-only on the runtime component.</summary>
        private static void WireAudioManager(AudioManager audioManager)
        {
            AudioMixer mixer = AudioMixerBuilder.Build();
            AudioMixerGroup musicGroup = null;
            AudioMixerGroup sfxGroup = null;
            if (mixer != null)
            {
                var musicMatches = mixer.FindMatchingGroups(AudioMixerBuilder.MusicGroupName);
                var sfxMatches = mixer.FindMatchingGroups(AudioMixerBuilder.SfxGroupName);
                musicGroup = musicMatches.Length > 0 ? musicMatches[0] : null;
                sfxGroup = sfxMatches.Length > 0 ? sfxMatches[0] : null;
                if (musicGroup == null || sfxGroup == null)
                    Debug.LogError("BootstrapSceneBuilder: CapyMixer.mixer is missing its Music/SFX group — rerun AudioMixerBuilder.");
            }
            else
            {
                Debug.LogError("BootstrapSceneBuilder: AudioMixerBuilder.Build() returned null — AudioManager will have no mixer routing.");
            }

            AudioClip musicClip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicClipPath);
            if (musicClip == null)
                Debug.LogError($"BootstrapSceneBuilder: missing music clip at {MusicClipPath}.");

            var sfxEntries = new SfxClipEntry[SfxAssetPaths.Length];
            for (int i = 0; i < SfxAssetPaths.Length; i++)
            {
                var (sfx, path) = SfxAssetPaths[i];
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null)
                    Debug.LogError($"BootstrapSceneBuilder: missing SFX clip for {sfx} at {path}.");
                sfxEntries[i] = new SfxClipEntry { Sfx = sfx, Clip = clip };
            }

            var so = new SerializedObject(audioManager);
            so.FindProperty("_musicGroup").objectReferenceValue = musicGroup;
            so.FindProperty("_sfxGroup").objectReferenceValue = sfxGroup;
            so.FindProperty("_musicClip").objectReferenceValue = musicClip;

            SerializedProperty sfxClipsProp = so.FindProperty("_sfxClips");
            sfxClipsProp.arraySize = sfxEntries.Length;
            for (int i = 0; i < sfxEntries.Length; i++)
            {
                SerializedProperty entryProp = sfxClipsProp.GetArrayElementAtIndex(i);
                entryProp.FindPropertyRelative("Sfx").enumValueIndex = (int)sfxEntries[i].Sfx;
                entryProp.FindPropertyRelative("Clip").objectReferenceValue = sfxEntries[i].Clip;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
