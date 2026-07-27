using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    /// <summary>
    /// Enforces the audio import convention — the audio sibling of
    /// <see cref="CharacterSpriteImporter"/>/<see cref="ArenaSpriteImporter"/>/<see cref="PickupSpriteImporter"/>
    /// (each asset root gets its own importer). Applies to every clip under
    /// <c>Assets/CapySwarm/Content/Audio/SFX/**</c> and <c>Assets/CapySwarm/Content/Audio/Music/**</c> and nothing else.
    ///
    /// Settings:
    ///   • SFX (short one-shots played through the pooled <see cref="CapySwarm.Services.AudioManager"/>
    ///     source pool): DecompressOnLoad — decoded once at load, zero per-play decode latency, and
    ///     these Kenney clips are tiny (well under the "few hundred KB" DecompressOnLoad guidance).
    ///   • Music (the single looping background track, held DontDestroyOnLoad for the whole
    ///     session): CompressedInMemory — decodes on the fly during playback instead of ballooning
    ///     memory with a fully decompressed loop track; streaming-from-disk (Streaming) is unwarranted
    ///     for one small always-resident track.
    ///   • Both: Vorbis compression (matches the source Kenney .ogg encoding; the source .wav music
    ///     track gets transcoded to Vorbis on import here — Unity re-encodes based on importer
    ///     settings regardless of source container), quality 70 (Unity default — no reported artifacts
    ///     at this content's short/simple-mix profile), preload so first play has no import-time
    ///     stall.
    /// </summary>
    public sealed class AudioImportSettings : AssetPostprocessor
    {
        public const string SfxRoot = "Assets/CapySwarm/Content/Audio/SFX/";
        public const string MusicRoot = "Assets/CapySwarm/Content/Audio/Music/";

        private void OnPreprocessAudio()
        {
            bool isSfx = assetPath.StartsWith(SfxRoot, System.StringComparison.Ordinal);
            bool isMusic = assetPath.StartsWith(MusicRoot, System.StringComparison.Ordinal);
            if (!isSfx && !isMusic)
                return;

            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = false;

            var sample = new AudioImporterSampleSettings
            {
                loadType = isSfx ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = 0.7f,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                preloadAudioData = true,
            };

            importer.defaultSampleSettings = sample;
        }
    }
}
