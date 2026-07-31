using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Services;
using CapySwarm.Types;
using CapySwarm.UI;

namespace CapySwarm.Game
{
    /// <summary>
    /// Owns persistent player state, current arena and mode selection, round-result progression,
    /// and the events that keep menu presentation synchronized with those values.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GlobalState : MonoBehaviour, IDevFlags
    {
        public static GlobalState Instance { get; private set; }

        // ==================== round-start selection ====================
        public ArenaId SelectedArenaId { get; set; } = ArenaId.Mall;

        public GameMode SelectedMode { get; set; } = GameMode.Endless;

        // ==================== dev flags (IDevFlags; runtime only, never persisted) ====================
        public bool ShowSpriteShowcase { get; set; }

        // ==================== persistent state (real IO; the earlier in-memory-only stub is gone) ====================
        //
        // EnsureInitialized() gate mirrors HerdView's lazy-init convention
        // (Assets/CapySwarm/Scripts/Runtime/Game/HerdView.cs:149-153). Root cause: Awake() DOES fire for a freshly
        // `AddComponent`'d MonoBehaviour in EditMode tests — a diagnostic Debug.LogError proved
        // that. What actually
        // happened: Awake() called DontDestroyOnLoad(gameObject) unconditionally, which throws
        // InvalidOperationException ("...cannot be part of an editor script") for a script-built
        // GameObject outside Play Mode. That exception aborted the REST of Awake() silently (no
        // visible test failure — Unity's own Awake dispatch swallowed it), leaving Instance/State at
        // their pre-Awake defaults. Scene-loaded Awake (BootstrapSceneTests' additive
        // EditorSceneManager.OpenScene) never hit this — Unity tolerates DontDestroyOnLoad for an
        // object that came from a real scene load. Fixed below by guarding DontDestroyOnLoad with
        // Application.isPlaying. EnsureInitialized() is still called from both Awake() AND lazily
        // from State's getter (belt-and-suspenders): the getter path also covers a duplicate
        // instance delegating to the real one (see EnsureInitialized's doc).
        public GamePersistentState State
        {
            get
            {
                EnsureInitialized();

                // A duplicate instance (Instance already owned by someone else)
                // never loads its own state — delegating here means any caller that still holds a
                // reference to a duplicate (e.g. mid-destroy in Play Mode, where Destroy() is
                // deferred a frame) reads/writes the REAL owner's data instead of silently reading
                // blank field-initializer defaults and, if mutated, saving those defaults over the
                // real save file.
                return (Instance != null && Instance != this) ? Instance.State : _state;
            }
        }
        private GamePersistentState _state = new GamePersistentState();
        private bool _initialized;

        public event Action<int> CoinsChanged;
        public event Action<int> BestScoreChanged;
        public event Action<string> SkinChanged;
        public event Action SettingsChanged;

        /// <summary>
        /// Fires once per newly-unlocked arena — either from <see cref="UnlockArena"/> (the legacy
        /// explicit <see cref="GamePersistentState.UnlockedArenaIds"/> list) or from
        /// <see cref="ApplyRoundResults"/>'s derived-progression diff. These are two
        /// DIFFERENT producers that do not keep each other in sync: firing this event does NOT
        /// imply the arena is (or was just added to) <c>State.UnlockedArenaIds</c> —
        /// <see cref="ApplyRoundResults"/> never touches that list, since arena unlocks are derived
        /// from best scores via <c>ProgressionHelper</c>, not stored there. Treat this purely as a
        /// "show an unlock announcement for this arena" notification, not as a state-membership
        /// guarantee.
        /// </summary>
        public event Action<ArenaId> ArenaUnlocked;
        public event Action<ArenaId, int> ArenaHighScoreChanged;

        private void Awake()
        {
            EnsureInitialized();
        }

        /// <summary>
        /// Idempotent: registers the singleton (destroying this GameObject if another instance
        /// already owns it — mirrors the existing duplicate-instance guard) and loads persisted state via
        /// <see cref="SaveService.Load"/> exactly once. Safe to call from <see cref="Awake"/> or
        /// lazily from <see cref="State"/>'s getter, whichever runs first.
        /// </summary>
        private void EnsureInitialized()
        {
            SavePathProvider.ConfigureRuntimeDefault(() => Application.persistentDataPath);
            SaveService.ConfigureRuntimeDefault(Debug.LogError);

            if (_initialized) return;

            // Set the guard BEFORE the destroy branch below: a duplicate
            // instance's State getter re-enters this method on every access. Without this, each
            // access would re-attempt Destroy/DestroyImmediate on an already-destroyed GameObject —
            // in Edit Mode that means calling `gameObject` on a destroyed Component, which throws
            // MissingReferenceException. One attempt is enough; the delegation in State's getter
            // handles every subsequent access safely.
            _initialized = true;

            if (Instance != null && Instance != this)
            {
                // Destroy() (deferred, Play Mode only) throws InvalidOperationException in Edit
                // Mode the same way DontDestroyOnLoad does below — use DestroyImmediate there.
                if (Application.isPlaying)
                    Destroy(gameObject);
                else
                    DestroyImmediate(gameObject);
                return;
            }

            Instance = this;

            // Publish self into the DevFlags seam right after taking ownership, before the
            // Application.isPlaying guard below — an EditMode instance never goes through
            // DontDestroyOnLoad but still needs to publish, since EditMode tests are exactly
            // where a scene without a GameController (Arena Select) needs the seam wired.
            ProgressionHelper.DevFlags = this;

            // Application.isPlaying guard: DontDestroyOnLoad throws InvalidOperationException
            // ("...cannot be part of an editor script") when invoked outside Play Mode UNLESS the
            // GameObject came from a legitimately-loaded scene (Unity tolerates it there — that's
            // why BootstrapSceneTests' EditorSceneManager.OpenScene-driven Awake never hit this).
            // EditMode tests that build a GlobalState via plain
            // `new GameObject().AddComponent<GlobalState>()` are NOT in Play Mode and are NOT a
            // scene load, so this throws every time without the guard — confirmed empirically
            // before this fix.
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            _state = SaveService.Load();

            // AudioManager already exists; ReducedMotionMode/JoystickSize/JoystickMode are read
            // directly from State by their Unity consumers (SettingsModal wires all three; the
            // Results count-up and AmbientParticlesUI read State.ReducedMotionMode directly)
            // rather than needing a mirrored static class.
            if (AudioManager.Instance != null) AudioManager.Instance.SetMusicEnabled(_state.MusicEnabled);
            if (AudioManager.Instance != null) AudioManager.Instance.SetSoundsEnabled(_state.SoundEnabled);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;

                // Restore the safe default so the seam can never keep serving a torn-down
                // instance's last flag value — without this, ProgressionHelper.DevFlags would
                // still point at this (destroyed) object, so a dev-enabled ON flag would outlive
                // the GlobalState that set it, leaking into whichever EditMode fixture runs next.
                ProgressionHelper.DevFlags = new DefaultDevFlags();
            }
        }

        /// <summary>
        /// Test-only seam (mirrors <see cref="SavePathProvider.ResetForTests"/>): unconditionally
        /// clears both statics this class owns — the singleton and, since this class became the
        /// DevFlags seam's sole publisher, <see cref="ProgressionHelper.DevFlags"/> too. EditMode
        /// tests that build ad-hoc GlobalState GameObjects call this in SetUp/TearDown rather than
        /// relying solely on <see cref="OnDestroy"/> firing in time — Unity's scene-close/destroy
        /// timing for objects created outside a real Play Mode session is not guaranteed
        /// synchronous (observed via <c>EditorSceneManager.CloseScene</c> in BootstrapSceneTests
        /// leaving a stale reference that <c>Instance != null</c> reported as gone via Unity's
        /// fake-null operator overload while a plain <c>Assert.IsNull</c> still saw the dangling
        /// reference).
        /// </summary>
        internal static void ResetForTests()
        {
            Instance = null;
            ProgressionHelper.DevFlags = new DefaultDevFlags();
        }

        // ==================== coins ====================

        public void AddCoins(int amount)
        {
            if (amount < 0) return;

            State.Coins += amount;
            SaveService.Save(State);
            CoinsChanged?.Invoke(State.Coins);
        }

        /// <summary>See <see cref="AddCoins"/>'s doc for the rationale — a negative
        /// amount here would otherwise grant coins instead of spending them.</summary>
        public bool SpendCoins(int amount)
        {
            if (amount < 0) return false;
            if (State.Coins < amount) return false;

            State.Coins -= amount;
            SaveService.Save(State);
            CoinsChanged?.Invoke(State.Coins);
            return true;
        }

        // ==================== score ====================

        public bool UpdateBestScore(int score)
        {
            if (score <= State.BestScore) return false;

            State.BestScore = score;
            SaveService.Save(State);
            BestScoreChanged?.Invoke(State.BestScore);
            return true;
        }

        public RoundResultSummary ApplyRoundResults(RoundState round)
        {
            if (round == null) throw new ArgumentNullException(nameof(round));

            int finalScore = round.FinalScore ?? GameConstants.CalculateScore(round.MaxHerdSize, round.BotsDefeated);
            round.FinalScore = finalScore;

            var summary = new RoundResultSummary
            {
                ArenaId = round.ArenaId,
                Mode = round.Mode,
                FinalScore = finalScore
            };

            var beforeArcade = new HashSet<ArenaId>(ProgressionHelper.GetUnlockedArenas(State, GameMode.Arcade));
            var beforeEndless = new HashSet<ArenaId>(ProgressionHelper.GetUnlockedArenas(State, GameMode.Endless));

            var beforeTopScores = GetTopScoresFor(round.ArenaId, round.Mode);
            int beforeBest = beforeTopScores.Count > 0 ? beforeTopScores[0] : 0;
            int beforeGlobalBest = State.BestScore;

            bool changed = ProgressionHelper.RecordScore(State, round.ArenaId, round.Mode, finalScore);
            var afterTopScores = GetTopScoresFor(round.ArenaId, round.Mode);

            summary.UpdatedTopScores = new List<int>(afterTopScores);
            summary.IsTop3 = changed && afterTopScores.Contains(finalScore);
            summary.IsNewArenaBest = changed && afterTopScores.Count > 0 && afterTopScores[0] == finalScore && finalScore > beforeBest;

            // Coins are earned in-round and applied once on round completion.
            State.Coins += round.CoinsCollected;

            // Keep legacy BestScore consistent as "best ever" across modes (reuses the same helper
            // SaveService.Load's normalization pass uses — SaveLogic.RecomputeGlobalBest).
            State.BestScore = SaveLogic.RecomputeGlobalBest(State);
            summary.IsNewGlobalBest = State.BestScore > beforeGlobalBest;

            var afterArcade = new HashSet<ArenaId>(ProgressionHelper.GetUnlockedArenas(State, GameMode.Arcade));
            var afterEndless = new HashSet<ArenaId>(ProgressionHelper.GetUnlockedArenas(State, GameMode.Endless));

            summary.NewlyUnlockedArcadeArenas = Diff(afterArcade, beforeArcade);
            summary.NewlyUnlockedEndlessArenas = Diff(afterEndless, beforeEndless);

            SaveService.Save(State);

            if (round.CoinsCollected != 0)
                CoinsChanged?.Invoke(State.Coins);
            if (State.BestScore != beforeGlobalBest)
                BestScoreChanged?.Invoke(State.BestScore);

            foreach (var arenaId in summary.NewlyUnlockedArcadeArenas)
                ArenaUnlocked?.Invoke(arenaId);
            foreach (var arenaId in summary.NewlyUnlockedEndlessArenas)
                ArenaUnlocked?.Invoke(arenaId);

            return summary;
        }

        // ==================== arena high score / unlock (legacy scalar map + explicit list) ====================

        public bool UpdateArenaHighScore(ArenaId arenaId, int score)
        {
            int currentBest = State.ArenaHighScores.TryGetValue(arenaId, out var existing) ? existing : 0;
            if (score <= currentBest) return false;

            State.ArenaHighScores[arenaId] = score;

            bool bestScoreImproved = score > State.BestScore;
            if (bestScoreImproved)
                State.BestScore = score;

            SaveService.Save(State);

            ArenaHighScoreChanged?.Invoke(arenaId, score);
            if (bestScoreImproved)
                BestScoreChanged?.Invoke(State.BestScore);

            return true;
        }

        public void UnlockArena(ArenaId arenaId)
        {
            if (State.UnlockedArenaIds.Contains(arenaId)) return;

            State.UnlockedArenaIds.Add(arenaId);
            SaveService.Save(State);
            ArenaUnlocked?.Invoke(arenaId);
        }

        // ==================== skins ====================

        public bool PurchaseSkin(string skinId)
        {
            if (!SaveLogic.TryPurchaseSkin(State, skinId)) return false;

            SaveService.Save(State);
            CoinsChanged?.Invoke(State.Coins);
            return true;
        }

        public bool SelectSkin(string skinId)
        {
            if (!SaveLogic.TrySelectSkin(State, skinId)) return false;

            SaveService.Save(State);
            SkinChanged?.Invoke(skinId);
            return true;
        }

        // ==================== settings ====================

        public void SetMusicEnabled(bool enabled)
        {
            State.MusicEnabled = enabled;
            SaveService.Save(State);
            if (AudioManager.Instance != null) AudioManager.Instance.SetMusicEnabled(enabled);
            SettingsChanged?.Invoke();
        }

        public void SetSoundEnabled(bool enabled)
        {
            State.SoundEnabled = enabled;
            SaveService.Save(State);
            if (AudioManager.Instance != null) AudioManager.Instance.SetSoundsEnabled(enabled);
            SettingsChanged?.Invoke();
        }

        public void SetHapticsEnabled(bool enabled)
        {
            State.HapticsEnabled = enabled;
            SaveService.Save(State);
            SettingsChanged?.Invoke();
        }

        public void SetReducedMotionMode(bool enabled)
        {
            State.ReducedMotionMode = enabled;
            SaveService.Save(State);
            SettingsChanged?.Invoke();
        }

        public void MarkInGameOnboardingSeen()
        {
            if (State.HasSeenInGameOnboarding) return;

            State.HasSeenInGameOnboarding = true;
            SaveService.Save(State);
        }

        /// <summary>Snaps to the same three buckets <see cref="SaveService.LoadFromDict"/> already
        /// normalizes to on load (replacing the old 0.5-1.5 continuous clamp), so only
        /// 0.75/1.0/1.25 ever persist.</summary>
        public void SetJoystickSize(float size)
        {
            State.JoystickSize = SaveLogic.SnapJoystickSize(size);
            SaveService.Save(State);
            SettingsChanged?.Invoke();
        }

        /// <summary>Normalizes out-of-range values before persisting (mirrors
        /// <see cref="SaveService.LoadFromDict"/>'s own load-time normalization) -- a caller passing
        /// an invalid underlying int cast to <see cref="VirtualJoystickMode"/> can never persist an
        /// out-of-{0,1} value.</summary>
        public void SetJoystickMode(VirtualJoystickMode mode)
        {
            State.JoystickMode = SaveLogic.NormalizeJoystickMode((int)mode);
            SaveService.Save(State);
            SettingsChanged?.Invoke();
        }


        private List<int> GetTopScoresFor(ArenaId arenaId, GameMode mode)
        {
            var dict = mode == GameMode.Arcade ? State.ArcadeBestScores : State.EndlessBestScores;
            if (dict != null && dict.TryGetValue(arenaId, out var list) && list != null)
                return list;
            return new List<int>();
        }

        private static List<ArenaId> Diff(HashSet<ArenaId> after, HashSet<ArenaId> before)
        {
            var list = new List<ArenaId>();
            foreach (var arenaId in after)
            {
                if (!before.Contains(arenaId))
                    list.Add(arenaId);
            }
            list.Sort((a, b) => ((int)a).CompareTo((int)b));
            return list;
        }
    }
}
