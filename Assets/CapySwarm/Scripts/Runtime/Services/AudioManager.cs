using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.Services
{
    public enum SFX
    {
        ButtonClick,
        ButtonHover,
        Toggle,
        FoodPickup,
        CoinPickup,
        ShieldPickup,
        Grow,
        HitObstacle,
        Damage
    }

    /// <summary>
    /// One <see cref="SFX"/> id → <see cref="AudioClip"/> mapping entry. A plain serialized array
    /// (not a Dictionary) so it shows up as an editable list in the Inspector and can be wired by
    /// <c>Editor.Build.BootstrapSceneBuilder</c> via <c>SerializedObject</c> — same "direct
    /// serialized fields, no Addressables/string lookups at runtime" convention as every other
    /// content reference in this project.
    /// </summary>
    [Serializable]
    public struct SfxClipEntry
    {
        public SFX Sfx;
        public AudioClip Clip;
    }

    /// <summary>
    /// Persistent audio service with mixer-backed mute state, background music, and a reusable
    /// pool of one-shot sound-effect sources.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour
    {
        /// <summary>Mixer-group volume (dB) when muted — effectively silent, NOT 0 on individual
        /// AudioSources (mute lives on the mixer group, not per-source).</summary>
        public const float MuteVolumeDb = -80f;

        /// <summary>Mixer-group volume (dB) when unmuted — mixer group neutral (0dB attenuation);
        /// per-source/per-clip mix levels are independent of this.</summary>
        public const float UnmuteVolumeDb = 0f;

        private const float MusicSourceVolumeDb = -8f;

        private const int DefaultSfxPoolSize = 8;

        /// <summary>Exposed <c>AudioMixer</c> parameter name for the Music group's volume — the
        /// single source of truth for this string (it used to be
        /// duplicated as a bare literal in <c>AudioMixerBuilder</c> AND the default serialized field
        /// here AND tests; a rename in any one place would have made mute a silent no-op with every
        /// test still green). <see cref="Editor.Build.AudioMixerBuilder"/> exposes the parameter
        /// under this exact name; <see cref="AudioManagerTests"/> asserts the round trip.</summary>
        public const string MusicVolumeParam = "MusicVolume";

        /// <summary>Exposed <c>AudioMixer</c> parameter name for the SFX group's volume — see
        /// <see cref="MusicVolumeParam"/>'s doc.</summary>
        public const string SfxVolumeParam = "SFXVolume";

        public static AudioManager Instance { get; private set; }

        // Full properties (not auto-properties): ANY read — including a test simply asserting
        // `audioManager.MusicEnabled` right after AddComponent, with no other call — reliably
        // triggers EnsureInitialized() first, the same lazy-init guarantee
        // Game.GlobalState.State's getter gives every caller (see EnsureInitialized's doc for why
        // this project's EditMode test harness needs that guarantee: Awake() is not reliable there).
        // The getters ALSO delegate to Instance when `this` is a destroy-pending duplicate,
        // mirroring Game.GlobalState.State's own fix: a duplicate's Destroy() is
        // deferred in Play Mode, so code can still read its properties for the rest of that frame —
        // delegating means it reads the REAL singleton's live value instead of a soon-to-be-destroyed
        // local copy.
        public bool MusicEnabled
        {
            get
            {
                EnsureInitialized();
                return (Instance != null && Instance != this) ? Instance.MusicEnabled : _musicEnabled;
            }
            private set { _musicEnabled = value; }
        }

        public bool SoundsEnabled
        {
            get
            {
                EnsureInitialized();
                return (Instance != null && Instance != this) ? Instance.SoundsEnabled : _soundsEnabled;
            }
            private set { _soundsEnabled = value; }
        }

        private bool _musicEnabled = true;
        private bool _soundsEnabled = true;

        [Header("Mixer routing")]
        [SerializeField] private AudioMixerGroup _musicGroup;
        [SerializeField] private AudioMixerGroup _sfxGroup;
        [SerializeField] private string _musicVolumeParam = MusicVolumeParam;
        [SerializeField] private string _sfxVolumeParam = SfxVolumeParam;

        [Header("Clips")]
        [SerializeField] private AudioClip _musicClip;
        [SerializeField] private SfxClipEntry[] _sfxClips = Array.Empty<SfxClipEntry>();

        [Header("SFX pool")]
        [SerializeField] private int _sfxPoolSize = DefaultSfxPoolSize;

        private readonly Dictionary<SFX, AudioClip> _sfxCache = new Dictionary<SFX, AudioClip>();
        private AudioSource _musicSource;
        private AudioSource[] _sfxPool;
        private int _nextSfxPoolIndex;
        private bool _initialized;

        private void Awake()
        {
            EnsureInitialized();
        }

        /// <summary>
        /// Idempotent lazy init — mirrors <see cref="Game.GlobalState.EnsureInitialized"/>'s EXACT
        /// pattern/rationale, because <see cref="AudioManager"/> hits the SAME
        /// root cause: empirically verified (five separate diagnostics while building this task —
        /// AudioSource count stayed 0, no log line from inside <see cref="Awake"/> ever printed)
        /// that <c>Awake()</c> is NOT reliably invoked synchronously for a freshly-created
        /// GameObject within a single EditMode test method — neither for a bare
        /// <c>AddComponent&lt;AudioManager&gt;()</c> NOR for one loaded via a real
        /// <c>EditorSceneManager.OpenScene</c> additive scene open. (Real Play Mode gameplay is
        /// unaffected — Unity always dispatches <c>Awake</c> synchronously during an actual scene
        /// load there; this is purely an EditMode-test-harness characteristic.) Calling this from
        /// EVERY public entry point (<see cref="PlaySFX"/>, <see cref="PlayBackgroundMusic"/>,
        /// <see cref="StopBackgroundMusic"/>, <see cref="SetMusicEnabled"/>,
        /// <see cref="SetSoundsEnabled"/>) — not just <see cref="Awake"/> — makes initialization
        /// (including the <see cref="PullSettingsFromGlobalState"/> N8 fix) order-independent and
        /// testable, exactly like <see cref="Game.GlobalState.State"/>'s getter.
        /// </summary>
        private void EnsureInitialized()
        {
            if (_initialized) return;

            // Set the guard BEFORE the destroy branch below (mirrors GlobalState.EnsureInitialized's
            // duplicate-instance guard) — a duplicate instance's public methods re-enter this on every call; one
            // destroy attempt is enough.
            _initialized = true;

            if (Instance != null && Instance != this)
            {
                // Application.isPlaying guard (same fix GlobalState.cs needed):
                // Destroy() is deferred and Play-Mode-only — it throws InvalidOperationException in
                // Edit Mode for a script-built GameObject that never went through a real scene load.
                if (Application.isPlaying)
                    Destroy(gameObject);
                else
                    DestroyImmediate(gameObject);
                return;
            }

            Instance = this;

            // Application.isPlaying guard (same fix GlobalState.cs needed):
            // DontDestroyOnLoad throws InvalidOperationException outside Play Mode UNLESS the
            // GameObject came from a real scene load — a bare
            // `new GameObject().AddComponent<AudioManager>()` in an EditMode test is neither, and
            // needs this guard to reach the pull/pool-creation code below at all.
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            PullSettingsFromGlobalState();

            BuildSfxCache();
            CreateMusicSource();
            CreateSfxPool();

            // Apply the (pulled, or default-true/true if GlobalState wasn't available yet) mute
            // state to the mixer explicitly at startup — idempotent, but guarantees the mixer
            // parameter matches MusicEnabled/SoundsEnabled even if the authored .mixer asset's baked
            // default ever drifts. Reads the BACKING FIELDS directly (not the MusicEnabled/
            // SoundsEnabled properties) — their getters call EnsureInitialized(), which would just
            // re-enter and immediately return via the _initialized guard above, but there is no
            // reason to route through that indirection here.
            ApplyMixerMute(_musicGroup, _musicVolumeParam, _musicEnabled);
            ApplyMixerMute(_sfxGroup, _sfxVolumeParam, _soundsEnabled);
        }

        /// <summary>The PULL half of the settings-binding split — see class doc. Best-effort, not a
        /// hard dependency: <see cref="Game.GlobalState.Instance"/> is null for the deterministic
        /// gameplay harness / any EditMode test that builds a bare AudioManager without a GlobalState
        /// in the scene, and <see cref="MusicEnabled"/>/<see cref="SoundsEnabled"/> simply keep their
        /// true/true field-initializer defaults in that case.</summary>
        private void PullSettingsFromGlobalState()
        {
            // Explicit != null (NOT the ?. null-conditional operator) — see StopBackgroundMusic's
            // comment on why ?. is unsafe for a UnityEngine.Object reference: a stale/destroyed
            // GlobalState.Instance would otherwise get silently "resurrected" here (?. bypasses
            // Unity's fake-null detection, so `GlobalState.Instance?.State` would still invoke the
            // getter — including its own EnsureInitialized() — on a destroyed object).
            GlobalState gs = GlobalState.Instance;
            if (gs == null)
                return;

            GamePersistentState state = gs.State;
            if (state == null)
                return;

            _musicEnabled = state.MusicEnabled;
            _soundsEnabled = state.SoundEnabled;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Test-only seam (mirrors <see cref="Game.GlobalState.ResetForTests"/>): unconditionally
        /// clears the static singleton. EditMode tests that build ad-hoc AudioManager GameObjects
        /// must call this in TearDown rather than relying solely on <see cref="OnDestroy"/> firing in
        /// time — this project's EditMode harness does not guarantee synchronous destroy-callback
        /// timing for objects created outside a real Play Mode session (see
        /// <see cref="EnsureInitialized"/>'s doc for the fuller Awake-timing story this is part of).
        /// </summary>
        internal static void ResetForTests()
        {
            Instance = null;
        }

        private void BuildSfxCache()
        {
            _sfxCache.Clear();
            for (int i = 0; i < _sfxClips.Length; i++)
            {
                var entry = _sfxClips[i];
                if (entry.Clip == null)
                    continue;
                _sfxCache[entry.Sfx] = entry.Clip;
            }
        }

        private void CreateMusicSource()
        {
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            _musicSource.outputAudioMixerGroup = _musicGroup;
            _musicSource.volume = DbToLinear(MusicSourceVolumeDb);
        }

        private void CreateSfxPool()
        {
            int size = Mathf.Max(1, _sfxPoolSize);
            _sfxPool = new AudioSource[size];
            for (int i = 0; i < size; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f; // non-positional — see CreateMusicSource's comment.
                source.outputAudioMixerGroup = _sfxGroup;
                _sfxPool[i] = source;
            }
        }

        // ==================== PUBLIC API ====================

        /// <summary>
        /// Play a sound effect using the SFX enum (pre-cached clip, round-robin pooled source — see
        /// class doc "self-freeing one-shot players").
        /// </summary>
        public void PlaySFX(SFX sfx)
        {
            EnsureInitialized();
            if (_sfxPool == null || _sfxPool.Length == 0)
                return;

            if (!_sfxCache.TryGetValue(sfx, out AudioClip clip) || clip == null)
            {
                Debug.Log($"[AudioManager] SFX '{sfx}' not found or not registered");
                return;
            }

            AudioSource source = _sfxPool[_nextSfxPoolIndex];
            _nextSfxPoolIndex = (_nextSfxPoolIndex + 1) % _sfxPool.Length;

            // Explicit != null — see StopBackgroundMusic's comment on why ?. is unsafe here.
            if (source == null)
                return;

            source.Stop();
            source.clip = clip;
            source.Play();
        }

        public void PlayBackgroundMusic()
        {
            EnsureInitialized();
            if (!MusicEnabled)
                return;

            if (_musicSource == null)
                return;

            if (_musicClip == null)
            {
                Debug.Log("[AudioManager] Background music not loaded — add a clip to Assets/CapySwarm/Content/Audio/Music/");
                return;
            }

            _musicSource.clip = _musicClip;
            _musicSource.Play();
        }

        public void StopBackgroundMusic()
        {
            EnsureInitialized();
            // Explicit != null (NOT the ?. null-conditional operator): ?. lowers to a raw reference
            // check that bypasses UnityEngine.Object's overloaded == / != "fake-null" detection for a
            // destroyed native object, so a genuinely-destroyed _musicSource would throw
            // MissingReferenceException right past a `_musicSource?.Stop()` guard. Verified the hard
            // way — this exact pattern crashed cross-fixture in the EditMode suite once AudioManager
            // started actually lazily initializing (see EnsureInitialized's doc).
            if (_musicSource != null)
                _musicSource.Stop();
        }

        public void SetMusicEnabled(bool enabled)
        {
            EnsureInitialized();
            MusicEnabled = enabled;
            ApplyMixerMute(_musicGroup, _musicVolumeParam, enabled);
            if (!enabled)
                StopBackgroundMusic();
        }

        public void SetSoundsEnabled(bool enabled)
        {
            EnsureInitialized();
            SoundsEnabled = enabled;
            ApplyMixerMute(_sfxGroup, _sfxVolumeParam, enabled);
        }

        // ==================== helpers ====================

        /// <summary>Pure mapping from enabled-state to the mixer dB value to apply — the
        /// headless-testable seam for mute logic (no live AudioMixer/AudioSource required).</summary>
        public static float MuteDb(bool enabled) => enabled ? UnmuteVolumeDb : MuteVolumeDb;

        private static void ApplyMixerMute(AudioMixerGroup group, string exposedParam, bool enabled)
        {
            if (group == null || string.IsNullOrEmpty(exposedParam))
                return;

            AudioMixer mixer = group.audioMixer;
            if (mixer == null)
                return;

            mixer.SetFloat(exposedParam, MuteDb(enabled));
        }

        private static float DbToLinear(float db) => Mathf.Pow(10f, db / 20f);
    }
}
