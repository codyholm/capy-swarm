namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Services;

    /// <summary>
    /// Task #9 (post-#13/#14): the AudioManager↔GlobalState settings-binding split. Two
    /// independently-landed halves that must converge to the SAME correct state regardless of which
    /// singleton wakes first in <c>Bootstrap.unity</c>:
    ///   • PUSH (landed in #13): <see cref="GlobalState"/>'s own <c>EnsureInitialized</c>/
    ///     <c>SetMusicEnabled</c>/<c>SetSoundEnabled</c> call
    ///     <c>AudioManager.Instance?.SetMusicEnabled/SetSoundsEnabled</c>.
    ///   • PULL (this task): <see cref="AudioManager.Awake"/> reads
    ///     <c>GlobalState.Instance?.State.MusicEnabled/SoundEnabled</c> — this is the actual N8 fix:
    ///     before this task, AudioManager's <see cref="AudioManager.MusicEnabled"/>/
    ///     <see cref="AudioManager.SoundsEnabled"/> auto-properties defaulted to true/true and
    ///     Awake never looked at GlobalState at all, so a player who had muted music/sound heard
    ///     both unmuted on every fresh launch (Bootstrap.unity creates GlobalState BEFORE
    ///     AudioManager, so GlobalState's PUSH — which requires AudioManager.Instance to already
    ///     exist — always ran too early to have any effect).
    ///
    /// Uses the same bare-<c>AddComponent</c> + temp-save-dir pattern as
    /// <c>RoundFlowGlobalStateWiringTests</c>/<c>GlobalStateTests</c> — NOT the shared
    /// <c>Assets/CapySwarm/Content/Scenes/Bootstrap.unity</c> (that scene's AudioManager/GlobalState would read the
    /// real default save file, which can't exercise a controlled disabled/enabled state).
    /// </summary>
    [TestFixture]
    public sealed class AudioSettingsBindingTests
    {
        private string _tempDir;
        private GameObject _globalStateGO;
        private GameObject _audioManagerGO;

        [SetUp]
        public void SetUp()
        {
            // Defensive clear, mirrors GlobalStateTests/RoundFlowGlobalStateWiringTests — a stray
            // singleton from another fixture must never leak into this one. ResetForTests()
            // unconditionally nulls the static field (NOT just "if != null, destroy" — this
            // fixture's own diagnostics while building it proved that a destroyed-but-still-
            // referenced AudioManager can otherwise leak into and crash completely unrelated
            // fixtures, since every existing `AudioManager.Instance?.X()` call site in the codebase
            // uses the ?. null-conditional operator, which does NOT see through Unity's
            // "fake-null" for a destroyed native object).
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            if (AudioManager.Instance != null)
                UnityEngine.Object.DestroyImmediate(AudioManager.Instance.gameObject);
            AudioManager.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_audio_settings_binding_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_audioManagerGO != null) UnityEngine.Object.DestroyImmediate(_audioManagerGO);
            AudioManager.ResetForTests();
            if (_globalStateGO != null) UnityEngine.Object.DestroyImmediate(_globalStateGO);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            if (AudioManager.Instance != null)
                UnityEngine.Object.DestroyImmediate(AudioManager.Instance.gameObject);

            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        [Test]
        public void Awake_GetterDoesNotThrow_AndKeepsDefaults()
        {
            Assert.IsNull(GlobalState.Instance, "precondition: no GlobalState instance should exist.");

            _audioManagerGO = new GameObject("AudioManager");
            var audioManager = _audioManagerGO.AddComponent<AudioManager>();

            Assert.IsTrue(audioManager.MusicEnabled, "with no GlobalState to pull from, AudioManager must keep its true default.");
            Assert.IsTrue(audioManager.SoundsEnabled, "with no GlobalState to pull from, AudioManager must keep its true default.");
        }

        [Test]
        public void Awake_PullsAlreadyDisabledSettings_FromGlobalState_N8Regression()
        {
            // Reproduces the exact N8 clobber scenario: GlobalState wakes/loads/mutates FIRST (as it
            // does in Bootstrap.unity), while AudioManager.Instance is still null — GlobalState's own
            // PUSH calls below are no-ops at this point, exactly like the real bug. Before this
            // task's fix, AudioManager's subsequent Awake would still force true/true; this test
            // fails without the pull in AudioManager.Awake.
            _globalStateGO = new GameObject("GlobalState");
            var globalState = _globalStateGO.AddComponent<GlobalState>();
            _ = globalState.State; // force lazy init (loads defaults true/true from the empty temp dir)
            globalState.SetMusicEnabled(false);
            globalState.SetSoundEnabled(false);
            Assert.IsNull(AudioManager.Instance, "AudioManager must not exist yet — GlobalState's push above must have been a no-op, matching the real bug's timing.");

            _audioManagerGO = new GameObject("AudioManager");
            var audioManager = _audioManagerGO.AddComponent<AudioManager>();

            Assert.IsFalse(audioManager.MusicEnabled, "AudioManager.Awake must PULL MusicEnabled=false from the already-loaded GlobalState, not default to true.");
            Assert.IsFalse(audioManager.SoundsEnabled, "AudioManager.Awake must PULL SoundEnabled=false from the already-loaded GlobalState, not default to true.");
        }

        [Test]
        public void Awake_PullsEnabledSettings_FromGlobalState()
        {
            // An earlier version of this test was vacuous — it asserted the
            // true DEFAULT, so it would still pass with the pull deleted entirely. Made non-vacuous
            // by first proving the pull reads GlobalState's FALSE (via a throwaway AudioManager,
            // independent of the one under test below) before flipping GlobalState to true and
            // creating the real subject — so the final true assertion can only be explained by the
            // pull actually reading GlobalState's value, not by coincidentally matching the default.
            _globalStateGO = new GameObject("GlobalState");
            var globalState = _globalStateGO.AddComponent<GlobalState>();
            _ = globalState.State;
            globalState.SetMusicEnabled(false);
            globalState.SetSoundEnabled(false);

            var throwawayGO = new GameObject("AudioManagerThrowaway");
            var throwaway = throwawayGO.AddComponent<AudioManager>();
            Assert.IsFalse(throwaway.MusicEnabled, "sanity: the pull must read GlobalState's false — proves the false case isn't itself the default.");
            Assert.IsFalse(throwaway.SoundsEnabled, "sanity: the pull must read GlobalState's false — proves the false case isn't itself the default.");
            UnityEngine.Object.DestroyImmediate(throwawayGO);
            AudioManager.ResetForTests();

            globalState.SetMusicEnabled(true);
            globalState.SetSoundEnabled(true);

            _audioManagerGO = new GameObject("AudioManager");
            var audioManager = _audioManagerGO.AddComponent<AudioManager>();

            Assert.IsTrue(audioManager.MusicEnabled, "the pull must also correctly read GlobalState's true — non-vacuous given the false case just proved above.");
            Assert.IsTrue(audioManager.SoundsEnabled, "the pull must also correctly read GlobalState's true — non-vacuous given the false case just proved above.");
        }

        [Test]
        public void Push_FromGlobalState_CorrectsAudioManager_WhenAudioManagerWokeFirst()
        {
            // Opposite wake order from the N8 regression test above: AudioManager wakes/Awakes
            // FIRST (with no GlobalState yet, so it defaults true/true), then a FRESH GlobalState
            // wakes second and loads a save file that was already on disk with music/sound
            // disabled — its EnsureInitialized PUSH (landed in #13) must correct the
            // already-existing AudioManager.Instance. Proves the split is order-independent: either
            // half alone only covers one wake order; together they cover both.
            SeedDisabledSettingsOnDisk();

            _audioManagerGO = new GameObject("AudioManager");
            var audioManager = _audioManagerGO.AddComponent<AudioManager>();

            // Force init HERE, as its own explicit statement — not as a side
            // effect of the precondition asserts below. Deleting those asserts must not silently
            // let AudioManager stay uninitialized (Instance still null) until GlobalState exists,
            // which would let AudioManager's OWN pull satisfy the final assertions below instead of
            // GlobalState's push — the exact thing this test is supposed to isolate.
            _ = audioManager.MusicEnabled; // force init before GlobalState exists.

            Assert.IsTrue(audioManager.MusicEnabled, "precondition: AudioManager woke with no GlobalState yet, so it must still be at its true default.");
            Assert.IsTrue(audioManager.SoundsEnabled);

            _globalStateGO = new GameObject("GlobalState");
            var globalState = _globalStateGO.AddComponent<GlobalState>();
            _ = globalState.State; // force lazy init: loads the disabled save from disk and pushes into AudioManager.Instance

            Assert.IsFalse(audioManager.MusicEnabled, "GlobalState's push must correct the already-woken AudioManager to the persisted disabled state.");
            Assert.IsFalse(audioManager.SoundsEnabled, "GlobalState's push must correct the already-woken AudioManager to the persisted disabled state.");
        }

        /// <summary>Writes a music/sound-disabled save to <see cref="_tempDir"/> via a throwaway
        /// GlobalState, then fully tears that instance down — simulating "the player disabled both
        /// in a previous session" without leaving a live singleton behind for the real test body.</summary>
        private void SeedDisabledSettingsOnDisk()
        {
            var seedGO = new GameObject("GlobalStateSeed");
            var seed = seedGO.AddComponent<GlobalState>();
            _ = seed.State;
            seed.SetMusicEnabled(false);
            seed.SetSoundEnabled(false);
            UnityEngine.Object.DestroyImmediate(seedGO);
            GlobalState.ResetForTests();
        }
    }
}
