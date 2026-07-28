using System;
using System.Reflection;
using CapySwarm.Services;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace CapySwarm.Editor.Build
{
    public static class AudioMixerBuilder
    {
        public const string MixerPath = "Assets/CapySwarm/Content/Audio/CapyMixer.mixer";
        public const string MusicGroupName = "Music";
        public const string SfxGroupName = "SFX";

        private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;
        private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;

        [MenuItem("CapySwarm/Rebuild Audio Mixer")]
        public static void BuildMenu()
        {
            AudioMixer mixer = Build();
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Audio Mixer", mixer != null ? $"Built {MixerPath}." : "Build FAILED — see Console.", "OK");
        }

        /// <summary>Headless entry: <c>-executeMethod CapySwarm.Editor.Build.AudioMixerBuilder.BuildAll</c>.</summary>
        public static void BuildAll()
        {
            AudioMixer mixer = Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (mixer == null)
            {
                Debug.LogError("AudioMixerBuilder: BuildAll FAILED — mixer asset not created.");
                return;
            }
            Debug.Log($"AudioMixerBuilder: BuildAll complete ({MixerPath}).");
        }

        /// <summary>Thrown by the <c>Require*</c> reflection-lookup helpers when a
        /// method/property/field this builder depends on is missing — caught once at the top of
        /// <see cref="Build"/> so every lookup below gets the same friendly "Unity version
        /// mismatch?" LogError instead of a raw NullReferenceException on a future Unity upgrade
        /// that renames/removes one of these internal members.</summary>
        private sealed class ReflectionUnavailableException : Exception
        {
            public ReflectionUnavailableException(string message) : base(message) { }
        }

        private static MethodInfo RequireMethod(Type type, string name, BindingFlags flags)
        {
            MethodInfo method = type.GetMethod(name, flags);
            if (method == null)
                throw new ReflectionUnavailableException($"{type.FullName}.{name}(...) method not found — Unity version mismatch?");
            return method;
        }

        private static PropertyInfo RequireProperty(Type type, string name, BindingFlags flags)
        {
            PropertyInfo property = type.GetProperty(name, flags);
            if (property == null)
                throw new ReflectionUnavailableException($"{type.FullName}.{name} property not found — Unity version mismatch?");
            return property;
        }

        private static FieldInfo RequireField(Type type, string name, BindingFlags flags)
        {
            FieldInfo field = type.GetField(name, flags);
            if (field == null)
                throw new ReflectionUnavailableException($"{type.FullName}.{name} field not found — Unity version mismatch?");
            return field;
        }

        public static AudioMixer Build()
        {
            AudioMixer existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (existing != null)
                return existing;

            try
            {
                EnsureFolder("Assets/CapySwarm/Content/Audio");

                Assembly editorAsm = typeof(AssetDatabase).Assembly;
                Type controllerType = editorAsm.GetType("UnityEditor.Audio.AudioMixerController");
                Type groupType = editorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");
                // AudioParameterPath is abstract (base for group-attenuation vs. effect-parameter
                // paths) — AudioGroupParameterPath is the concrete type for "expose a group's
                // volume/pitch fader", with a public (group, GUID) constructor.
                Type pathType = editorAsm.GetType("UnityEditor.Audio.AudioGroupParameterPath");
                Type exposedType = editorAsm.GetType("UnityEditor.Audio.ExposedAudioParameter");

                if (controllerType == null || groupType == null || pathType == null || exposedType == null)
                {
                    Debug.LogError("AudioMixerBuilder: could not resolve internal UnityEditor.Audio types — Unity version mismatch?");
                    return null;
                }

                MethodInfo createAtPath = RequireMethod(controllerType, "CreateMixerControllerAtPath", PublicStatic);
                object controller = createAtPath.Invoke(null, new object[] { MixerPath });
                if (controller == null)
                {
                    Debug.LogError("AudioMixerBuilder: CreateMixerControllerAtPath returned null.");
                    return null;
                }

                PropertyInfo masterGroupProp = RequireProperty(controllerType, "masterGroup", PublicInstance);
                object master = masterGroupProp.GetValue(controller);

                object musicGroup = CreateChildGroup(controllerType, groupType, controller, master, MusicGroupName);
                object sfxGroup = CreateChildGroup(controllerType, groupType, controller, master, SfxGroupName);

                ExposeVolumeParameter(controllerType, groupType, pathType, exposedType, controller, musicGroup, AudioManager.MusicVolumeParam);
                ExposeVolumeParameter(controllerType, groupType, pathType, exposedType, controller, sfxGroup, AudioManager.SfxVolumeParam);

                var mixerObj = (AudioMixer)controller;
                EditorUtility.SetDirty(mixerObj);
                AssetDatabase.SaveAssets();

                return AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            }
            catch (ReflectionUnavailableException ex)
            {
                Debug.LogError($"AudioMixerBuilder: {ex.Message}");
                return null;
            }
        }

        private static object CreateChildGroup(Type controllerType, Type groupType, object controller, object master, string name)
        {
            MethodInfo createNewGroup = RequireMethod(controllerType, "CreateNewGroup", PublicInstance);
            object group = createNewGroup.Invoke(controller, new object[] { name, false });

            // AddChildToParent throws (IndexOutOfRangeException, verified empirically against
            // 6000.5.2f1) when called right after CreateNewGroup in a headless/no-window context —
            // it appears to assume some Editor-window-only bookkeeping (current view/selection) is
            // already populated. Setting the master group's children array directly is the same
            // end state (verified via masterGroup.children after this call) without that
            // dependency.
            PropertyInfo childrenProp = RequireProperty(groupType, "children", PublicInstance);
            var existingChildren = (Array)childrenProp.GetValue(master);
            int oldLength = existingChildren?.Length ?? 0;
            Array newChildren = Array.CreateInstance(groupType, oldLength + 1);
            for (int i = 0; i < oldLength; i++)
                newChildren.SetValue(existingChildren.GetValue(i), i);
            newChildren.SetValue(group, oldLength);
            childrenProp.SetValue(master, newChildren);

            // NOTE: AddGroupToCurrentView (the "make it visible in the Audio Mixer window's default
            // view" call) also throws IndexOutOfRangeException headlessly for the same reason as
            // AddChildToParent above — it assumes Editor-window view-state that doesn't exist in
            // batchmode. Skipped: purely cosmetic (which columns the window shows), not load-bearing
            // for the group hierarchy or runtime SetFloat/mute behavior. A human opening the Audio
            // Mixer window for the first time may need to tick "Music"/"SFX" visible in the view
            // dropdown — harmless, one-time, and not gate-relevant.

            return group;
        }

        private static void ExposeVolumeParameter(Type controllerType, Type groupType, Type pathType, Type exposedType,
            object controller, object group, string exposedName)
        {
            MethodInfo getGuidForVolume = RequireMethod(groupType, "GetGUIDForVolume", PublicInstance);
            object guid = getGuidForVolume.Invoke(group, null);

            // AudioGroupParameterPath(AudioMixerGroupController group, GUID parameter) — public ctor.
            object path = Activator.CreateInstance(pathType, new object[] { group, guid });

            MethodInfo addExposed = RequireMethod(controllerType, "AddExposedParameter", PublicInstance);
            addExposed.Invoke(controller, new object[] { path });

            // Rename the just-exposed parameter (default name mirrors the group, e.g. "Music/Volume")
            // to our script-facing constant — the same rename gesture as the Audio Mixer window's
            // "Exposed Parameters" panel.
            PropertyInfo exposedProp = RequireProperty(controllerType, "exposedParameters", PublicInstance);
            var exposedArray = (Array)exposedProp.GetValue(controller);
            FieldInfo guidField = RequireField(exposedType, "guid", PublicInstance);
            FieldInfo nameField = RequireField(exposedType, "name", PublicInstance);

            for (int i = 0; i < exposedArray.Length; i++)
            {
                object entry = exposedArray.GetValue(i);
                object entryGuid = guidField.GetValue(entry);
                if (entryGuid.Equals(guid))
                {
                    nameField.SetValue(entry, exposedName);
                    exposedArray.SetValue(entry, i);
                }
            }

            exposedProp.SetValue(controller, exposedArray);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
