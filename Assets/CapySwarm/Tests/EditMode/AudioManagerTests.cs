namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.Audio;
    using UnityEngine.SceneManagement;
    using CapySwarm.Services;

    /// <summary>
    /// Headless-testable slices of the real <see cref="AudioManager"/>:
    /// the pure mute-dB mapping, and completeness/resolution of the SFX-enum↔clip wiring baked into
    /// <c>Assets/CapySwarm/Content/Scenes/Bootstrap.unity</c> by <c>Editor.Build.BootstrapSceneBuilder</c>. Actual
    /// PlayMode audio playback (does a sound audibly play, does mixer SetFloat actually silence a
    /// live source) is NOT covered here — batchmode Unity has no live audio device, so
    /// <c>AudioMixer.SetFloat</c> is unverifiable headlessly (confirmed empirically while building
    /// <c>AudioMixerBuilder</c>: it returns false in -batchmode even against a well-formed mixer).
    /// Those are manual-QA items.
    /// </summary>
    [TestFixture]
    public sealed class AudioManagerTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Bootstrap.unity";
        private const string MixerPath = "Assets/CapySwarm/Content/Audio/CapyMixer.mixer";

        private static readonly Dictionary<SFX, string> ExpectedSfxClipNames = new Dictionary<SFX, string>
        {
            { SFX.ButtonClick, "click1" },
            { SFX.ButtonHover, "rollover6" },
            { SFX.Toggle, "switch1" },
            { SFX.FoodPickup, "pepSound1" },
            { SFX.CoinPickup, "powerUp2" },
            { SFX.ShieldPickup, "impactGeneric_light_000" },
            { SFX.Grow, "powerUp1" },
            { SFX.HitObstacle, "impactPunch_medium_001" },
            { SFX.Damage, "impactSoft_heavy_000" },
        };

        [Test]
        public void MuteDb_MapsEnabledToUnmuteAndDisabledToMinus80()
        {
            Assert.AreEqual(AudioManager.UnmuteVolumeDb, AudioManager.MuteDb(true));
            Assert.AreEqual(AudioManager.MuteVolumeDb, AudioManager.MuteDb(false));
            Assert.AreEqual(0f, AudioManager.MuteDb(true), "unmute must be 0dB (mixer group neutral), not merely 'not -80'.");
            Assert.AreEqual(-80f, AudioManager.MuteDb(false), "mute must be -80dB.");
        }

        [Test]
        public void SfxEnum_EveryValueHasTheExpectedClip_InBootstrapScene()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), $"Bootstrap scene missing at {ScenePath} (run BootstrapSceneBuilder.BuildAll).");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                AudioManager audioManager = FindInScene<AudioManager>(scene);
                Assert.IsNotNull(audioManager, "Bootstrap scene must contain an AudioManager.");

                var so = new SerializedObject(audioManager);
                SerializedProperty sfxClipsProp = so.FindProperty("_sfxClips");
                Assert.IsNotNull(sfxClipsProp, "AudioManager must have a serialized _sfxClips array.");

                var seen = new Dictionary<SFX, AudioClip>();
                for (int i = 0; i < sfxClipsProp.arraySize; i++)
                {
                    SerializedProperty entry = sfxClipsProp.GetArrayElementAtIndex(i);
                    var sfx = (SFX)entry.FindPropertyRelative("Sfx").enumValueIndex;
                    var clip = entry.FindPropertyRelative("Clip").objectReferenceValue as AudioClip;
                    seen[sfx] = clip;
                }

                foreach (SFX sfx in Enum.GetValues(typeof(SFX)))
                {
                    Assert.IsTrue(seen.ContainsKey(sfx), $"SFX.{sfx} has no entry in AudioManager's _sfxClips array.");
                    AudioClip clip = seen[sfx];
                    Assert.IsNotNull(clip, $"SFX.{sfx}'s clip entry is present but null — asset failed to resolve.");

                    string expectedName = ExpectedSfxClipNames[sfx];
                    Assert.AreEqual(expectedName, clip.name,
                        $"SFX.{sfx} must resolve to '{expectedName}' (got '{clip.name}') — every SFX mapping to the same clip would pass a mere non-null check.");
                }
            }
            finally
            {
                if (scene.IsValid())
                    EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        [Test]
        public void MusicClip_And_MixerGroups_AreWired_InBootstrapScene()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                AudioManager audioManager = FindInScene<AudioManager>(scene);
                Assert.IsNotNull(audioManager);

                var so = new SerializedObject(audioManager);
                Assert.IsNotNull(so.FindProperty("_musicClip").objectReferenceValue, "music clip must be wired.");

                var musicGroup = so.FindProperty("_musicGroup").objectReferenceValue as AudioMixerGroup;
                var sfxGroup = so.FindProperty("_sfxGroup").objectReferenceValue as AudioMixerGroup;
                Assert.IsNotNull(musicGroup, "Music mixer group must be wired.");
                Assert.IsNotNull(sfxGroup, "SFX mixer group must be wired.");
                Assert.AreNotEqual(musicGroup.name, sfxGroup.name, "Music and SFX must be distinct groups.");

                // Group-swap guard: a mixup that hands AudioManager the
                // SFX group as "_musicGroup" (and vice versa) would still pass every other assertion
                // here — only checking the actual group NAME catches it.
                Assert.AreEqual("Music", musicGroup.name, "_musicGroup must be the group literally named 'Music'.");
                Assert.AreEqual("SFX", sfxGroup.name, "_sfxGroup must be the group literally named 'SFX'.");
            }
            finally
            {
                if (scene.IsValid())
                    EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        [Test]
        public void MixerVolumeParamNames_RoundTrip_ResolveOnTheActualMixer()
        {
            // Reads whatever string AudioManager's OWN serialized
            // _musicVolumeParam/_sfxVolumeParam fields hold (not the AudioManager.MusicVolumeParam/
            // SfxVolumeParam constants directly) and proves THAT value resolves against the real
            // mixer — a rename of the constant with a stale serialized default (or vice versa) fails
            // this test even though CapyMixer_HasExactlyOneMusicGroupAndOneSfxGroup_WithExposedVolumeParams
            // (which asserts the constants directly) would not catch the drift.
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                AudioManager audioManager = FindInScene<AudioManager>(scene);
                Assert.IsNotNull(audioManager);

                var so = new SerializedObject(audioManager);
                string musicParamName = so.FindProperty("_musicVolumeParam").stringValue;
                string sfxParamName = so.FindProperty("_sfxVolumeParam").stringValue;
                Assert.IsNotEmpty(musicParamName, "_musicVolumeParam must not be blank.");
                Assert.IsNotEmpty(sfxParamName, "_sfxVolumeParam must not be blank.");

                var musicGroup = so.FindProperty("_musicGroup").objectReferenceValue as AudioMixerGroup;
                Assert.IsNotNull(musicGroup?.audioMixer, "music group must reference a live mixer to round-trip against.");
                AudioMixer mixer = musicGroup.audioMixer;

                Assert.IsTrue(mixer.GetFloat(musicParamName, out _), $"_musicVolumeParam ('{musicParamName}') must resolve on the actual mixer.");
                Assert.IsTrue(mixer.GetFloat(sfxParamName, out _), $"_sfxVolumeParam ('{sfxParamName}') must resolve on the actual mixer.");
            }
            finally
            {
                if (scene.IsValid())
                    EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        [Test]
        public void CapyMixer_HasExactlyOneMusicGroupAndOneSfxGroup_WithExposedVolumeParams()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            Assert.IsNotNull(mixer, $"{MixerPath} must exist (run AudioMixerBuilder.BuildAll).");

            AudioMixerGroup[] musicGroups = mixer.FindMatchingGroups("Music");
            AudioMixerGroup[] sfxGroups = mixer.FindMatchingGroups("SFX");
            Assert.AreEqual(1, musicGroups.Length, "expected exactly one Music group.");
            Assert.AreEqual(1, sfxGroups.Length, "expected exactly one SFX group.");

            // GetFloat on an exposed parameter succeeds even headlessly (verified empirically) —
            // it is the readable proxy for "this parameter exists and is correctly exposed" that
            // SetFloat cannot serve as in batchmode (see class doc).
            Assert.IsTrue(mixer.GetFloat(AudioManager.MusicVolumeParam, out _), $"{AudioManager.MusicVolumeParam} must be an exposed parameter.");
            Assert.IsTrue(mixer.GetFloat(AudioManager.SfxVolumeParam, out _), $"{AudioManager.SfxVolumeParam} must be an exposed parameter.");
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }
            return null;
        }
    }
}
