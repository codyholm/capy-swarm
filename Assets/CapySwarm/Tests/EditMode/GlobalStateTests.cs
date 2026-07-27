namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.Types;
    using CapySwarm.UI;

    [TestFixture]
    public class GlobalStateTests
    {
        private string _tempDir;
        private GameObject _go;
        private GlobalState _state;

        [SetUp]
        public void SetUp()
        {
            // Defensive: other EditMode fixtures (e.g. BootstrapSceneTests, which additively opens
            // Bootstrap.unity's real GlobalState) may leave a stale singleton around — Unity's
            // scene-close/destroy timing for objects outside a real Play Mode session isn't
            // guaranteed synchronous, so OnDestroy nulling GlobalState.Instance can lag behind a
            // scene close. Best-effort destroy any live leftover, then unconditionally reset the
            // static field via the test seam regardless of whether the destroy above actually ran
            // in time.
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SaveService.ResetDelegates();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_globalstate_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) UnityEngine.Object.DestroyImmediate(_go);
            // Belt-and-suspenders symmetric to SetUp's defensive clear (see its comment).
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            SaveService.ResetDelegates();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private GlobalState CreateGlobalState()
        {
            _go = new GameObject("GlobalState");
            _state = _go.AddComponent<GlobalState>();
            // Force lazy init deterministically (see GlobalState.State's doc comment): Unity's
            // headless batchmode EditMode test runner does not reliably invoke Awake() for a
            // freshly AddComponent'd MonoBehaviour, so touch the State getter now rather than
            // assume Awake already ran.
            _ = _state.State;
            return _state;
        }

        // ==================== Awake / load ====================

        [Test]
        public void Awake_NoSaveFile_UsesFreshDefaults()
        {
            var gs = CreateGlobalState();

            Assert.IsTrue(SavePathProvider.HasRuntimeDefault,
                "GlobalState must install the persistent-data path provider before its first load.");
            Assert.IsTrue(SaveService.HasRuntimeDefault,
                "GlobalState must install the Runtime error callback before its first load.");
            Assert.AreEqual(0, gs.State.Coins);
            Assert.AreEqual(0, gs.State.BestScore);
            Assert.IsTrue(gs.State.Skins.First(s => s.Id == "default").Unlocked);
        }

        [Test]
        public void Awake_ExistingSaveFile_LoadsItsValues()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"saveVersion\": 1, \"coins\": 777 }");

            var gs = CreateGlobalState();

            Assert.AreEqual(777, gs.State.Coins);
        }

        // ==================== AddCoins / SpendCoins ====================

        [Test]
        public void AddCoins_IncreasesCoins_SavesAndFiresCoinsChanged()
        {
            var gs = CreateGlobalState();
            int? fired = null;
            gs.CoinsChanged += c => fired = c;

            gs.AddCoins(50);

            Assert.AreEqual(50, gs.State.Coins);
            Assert.AreEqual(50, fired);
            Assert.AreEqual(50, SaveService.Load().Coins, "AddCoins must persist through the temp-dir seam");
        }

        [Test]
        public void SpendCoins_SufficientFunds_DeductsSavesAndFiresEvent_ReturnsTrue()
        {
            var gs = CreateGlobalState();
            gs.AddCoins(100);
            int? fired = null;
            gs.CoinsChanged += c => fired = c;

            bool result = gs.SpendCoins(40);

            Assert.IsTrue(result);
            Assert.AreEqual(60, gs.State.Coins);
            Assert.AreEqual(60, fired);
            Assert.AreEqual(60, SaveService.Load().Coins);
        }

        [Test]
        public void SpendCoins_InsufficientFunds_ReturnsFalse_NoEventNoMutation()
        {
            var gs = CreateGlobalState();
            gs.AddCoins(10);
            bool fired = false;
            gs.CoinsChanged += _ => fired = true;

            bool result = gs.SpendCoins(20);

            Assert.IsFalse(result);
            Assert.AreEqual(10, gs.State.Coins);
            Assert.IsFalse(fired);
        }

        // SpendCoins(-n) must not grant coins.
        [Test]
        public void SpendCoins_NegativeAmount_ReturnsFalse_DoesNotGrantCoins_NoEvent()
        {
            var gs = CreateGlobalState();
            gs.AddCoins(10);
            bool fired = false;
            gs.CoinsChanged += _ => fired = true;

            bool result = gs.SpendCoins(-500);

            Assert.IsFalse(result, "SpendCoins with a negative amount must fail, not grant coins.");
            Assert.AreEqual(10, gs.State.Coins);
            Assert.IsFalse(fired);
        }

        [Test]
        public void AddCoins_NegativeAmount_IsANoOp_NoEventNoMutation()
        {
            var gs = CreateGlobalState();
            gs.AddCoins(10);
            bool fired = false;
            gs.CoinsChanged += _ => fired = true;

            gs.AddCoins(-5);

            Assert.AreEqual(10, gs.State.Coins);
            Assert.IsFalse(fired);
        }

        // ==================== UpdateBestScore ====================

        [Test]
        public void UpdateBestScore_HigherScore_UpdatesSavesAndFiresEvent_ReturnsTrue()
        {
            var gs = CreateGlobalState();
            int? fired = null;
            gs.BestScoreChanged += s => fired = s;

            bool result = gs.UpdateBestScore(500);

            Assert.IsTrue(result);
            Assert.AreEqual(500, gs.State.BestScore);
            Assert.AreEqual(500, fired);
            Assert.AreEqual(500, SaveService.Load().BestScore);
        }

        [Test]
        public void UpdateBestScore_LowerOrEqualScore_ReturnsFalse_NoEvent()
        {
            var gs = CreateGlobalState();
            gs.UpdateBestScore(500);
            bool fired = false;
            gs.BestScoreChanged += _ => fired = true;

            bool result = gs.UpdateBestScore(500);

            Assert.IsFalse(result);
            Assert.IsFalse(fired);
            Assert.AreEqual(500, gs.State.BestScore);
        }

        // ==================== UpdateArenaHighScore ====================

        [Test]
        public void UpdateArenaHighScore_Improvement_UpdatesSavesAndFiresEvent_ReturnsTrue()
        {
            var gs = CreateGlobalState();
            (ArenaId arena, int score)? fired = null;
            gs.ArenaHighScoreChanged += (a, s) => fired = (a, s);

            bool result = gs.UpdateArenaHighScore(ArenaId.Mall, 300);

            Assert.IsTrue(result);
            Assert.AreEqual(300, gs.State.ArenaHighScores[ArenaId.Mall]);
            Assert.AreEqual((ArenaId.Mall, 300), fired);
            Assert.AreEqual(300, SaveService.Load().ArenaHighScores[ArenaId.Mall]);
        }

        [Test]
        public void UpdateArenaHighScore_ImprovementAlsoBeatsGlobalBest_FiresBestScoreChangedToo()
        {
            var gs = CreateGlobalState();
            int? bestFired = null;
            gs.BestScoreChanged += s => bestFired = s;

            gs.UpdateArenaHighScore(ArenaId.Mall, 400);

            Assert.AreEqual(400, gs.State.BestScore);
            Assert.AreEqual(400, bestFired);
            Assert.AreEqual(400, SaveService.Load().BestScore);
        }

        [Test]
        public void UpdateArenaHighScore_NoImprovement_ReturnsFalse_NoEvent()
        {
            var gs = CreateGlobalState();
            gs.UpdateArenaHighScore(ArenaId.Mall, 300);
            bool fired = false;
            gs.ArenaHighScoreChanged += (_, __) => fired = true;

            bool result = gs.UpdateArenaHighScore(ArenaId.Mall, 100);

            Assert.IsFalse(result);
            Assert.IsFalse(fired);
            Assert.AreEqual(300, gs.State.ArenaHighScores[ArenaId.Mall]);
        }

        // ==================== UnlockArena ====================

        [Test]
        public void UnlockArena_NewArena_AddsSavesAndFiresEvent()
        {
            var gs = CreateGlobalState();
            ArenaId? fired = null;
            gs.ArenaUnlocked += a => fired = a;

            gs.UnlockArena(ArenaId.Ohio);

            Assert.IsTrue(gs.State.UnlockedArenaIds.Contains(ArenaId.Ohio));
            Assert.AreEqual(ArenaId.Ohio, fired);
            Assert.IsTrue(SaveService.Load().UnlockedArenaIds.Contains(ArenaId.Ohio));
        }

        [Test]
        public void UnlockArena_AlreadyUnlocked_NoDuplicateNoEvent()
        {
            var gs = CreateGlobalState();
            gs.UnlockArena(ArenaId.Ohio);
            bool fired = false;
            gs.ArenaUnlocked += _ => fired = true;

            gs.UnlockArena(ArenaId.Ohio);

            Assert.IsFalse(fired);
            Assert.AreEqual(1, gs.State.UnlockedArenaIds.Count(id => id == ArenaId.Ohio));
        }

        // ==================== PurchaseSkin ====================

        [Test]
        public void PurchaseSkin_EnoughCoinsLockedSkin_UnlocksDeductsSavesAndFiresCoinsChanged()
        {
            var gs = CreateGlobalState();
            gs.AddCoins(200);
            int? fired = null;
            gs.CoinsChanged += c => fired = c;

            bool result = gs.PurchaseSkin("banana");

            Assert.IsTrue(result);
            Assert.IsTrue(gs.State.Skins.First(s => s.Id == "banana").Unlocked);
            Assert.AreEqual(0, gs.State.Coins);
            Assert.AreEqual(0, fired);
            Assert.IsTrue(SaveService.Load().Skins.First(s => s.Id == "banana").Unlocked);
        }

        [Test]
        public void PurchaseSkin_InsufficientCoins_ReturnsFalseNoMutation()
        {
            var gs = CreateGlobalState();

            bool result = gs.PurchaseSkin("banana");

            Assert.IsFalse(result);
            Assert.IsFalse(gs.State.Skins.First(s => s.Id == "banana").Unlocked);
            Assert.AreEqual(0, gs.State.Coins);
        }

        [Test]
        public void PurchaseSkin_AlreadyUnlocked_ReturnsFalse()
        {
            // Fund with plenty of headroom (500, banana costs 200) so the second
            // purchase attempt has more than enough coins - the ONLY thing that can reject it is the
            // already-Unlocked guard. Previously funding with exactly 200 left 0 coins after the
            // first purchase, so a broken/deleted Unlocked check would have been masked by the
            // insufficient-funds check instead, letting this test pass for the wrong reason.
            var gs = CreateGlobalState();
            gs.AddCoins(500);
            gs.PurchaseSkin("banana");

            bool result = gs.PurchaseSkin("banana");

            Assert.IsFalse(result);
            Assert.AreEqual(300, gs.State.Coins, "the rejected second purchase must not deduct coins again");
        }

        [Test]
        public void PurchaseSkin_UnknownId_ReturnsFalse()
        {
            var gs = CreateGlobalState();
            gs.AddCoins(1000);

            bool result = gs.PurchaseSkin("not-a-real-skin");

            Assert.IsFalse(result);
            Assert.AreEqual(1000, gs.State.Coins);
        }

        // ==================== SelectSkin ====================

        [Test]
        public void SelectSkin_UnlockedSkin_UpdatesSavesAndFiresSkinChanged()
        {
            var gs = CreateGlobalState();
            gs.AddCoins(200);
            gs.PurchaseSkin("banana");
            string fired = null;
            gs.SkinChanged += id => fired = id;

            bool result = gs.SelectSkin("banana");

            Assert.IsTrue(result);
            Assert.AreEqual("banana", gs.State.SelectedSkinId);
            Assert.AreEqual("banana", fired);
            Assert.AreEqual("banana", SaveService.Load().SelectedSkinId);
        }

        [Test]
        public void SelectSkin_LockedSkin_ReturnsFalseNoMutation()
        {
            var gs = CreateGlobalState();

            bool result = gs.SelectSkin("banana");

            Assert.IsFalse(result);
            Assert.AreEqual("default", gs.State.SelectedSkinId);
        }

        [Test]
        public void SelectSkin_UnknownId_ReturnsFalse()
        {
            var gs = CreateGlobalState();

            bool result = gs.SelectSkin("not-a-real-skin");

            Assert.IsFalse(result);
        }

        // ==================== Settings ====================

        [Test]
        public void SetMusicEnabled_UpdatesSavesAndFiresSettingsChanged()
        {
            var gs = CreateGlobalState();
            bool fired = false;
            gs.SettingsChanged += () => fired = true;

            gs.SetMusicEnabled(false);

            Assert.IsFalse(gs.State.MusicEnabled);
            Assert.IsTrue(fired);
            Assert.IsFalse(SaveService.Load().MusicEnabled);
        }

        [Test]
        public void SetSoundEnabled_UpdatesSavesAndFiresSettingsChanged()
        {
            var gs = CreateGlobalState();
            bool fired = false;
            gs.SettingsChanged += () => fired = true;

            gs.SetSoundEnabled(false);

            Assert.IsFalse(gs.State.SoundEnabled);
            Assert.IsTrue(fired);
            Assert.IsFalse(SaveService.Load().SoundEnabled);
        }

        [Test]
        public void SetHapticsEnabled_UpdatesSavesAndFiresSettingsChanged()
        {
            var gs = CreateGlobalState();
            bool fired = false;
            gs.SettingsChanged += () => fired = true;

            gs.SetHapticsEnabled(false);

            Assert.IsFalse(gs.State.HapticsEnabled);
            Assert.IsTrue(fired);
            Assert.IsFalse(SaveService.Load().HapticsEnabled);
        }

        [Test]
        public void SetReducedMotionMode_UpdatesSavesAndFiresSettingsChanged()
        {
            var gs = CreateGlobalState();
            bool fired = false;
            gs.SettingsChanged += () => fired = true;

            gs.SetReducedMotionMode(true);

            Assert.IsTrue(gs.State.ReducedMotionMode);
            Assert.IsTrue(fired);
            Assert.IsTrue(SaveService.Load().ReducedMotionMode);
        }

        [Test]
        public void MarkInGameOnboardingSeen_SetsFlagAndSaves_IdempotentOnSecondCall()
        {
            var gs = CreateGlobalState();

            gs.MarkInGameOnboardingSeen();
            Assert.IsTrue(gs.State.HasSeenInGameOnboarding);
            Assert.IsTrue(SaveService.Load().HasSeenInGameOnboarding);

            Assert.DoesNotThrow(() => gs.MarkInGameOnboardingSeen());
            Assert.IsTrue(gs.State.HasSeenInGameOnboarding);
        }

        // ==================== Joystick ====================

        // SetJoystickSize snaps via SaveLogic.SnapJoystickSize (replacing the old 0.5-1.5
        // continuous clamp) so only the three buckets (0.75/1.0/1.25) ever persist.

        [Test]
        public void SetJoystickSize_BelowSmallBoundary_SnapsToSmall()
        {
            var gs = CreateGlobalState();

            gs.SetJoystickSize(0.1f);

            Assert.AreEqual(0.75f, gs.State.JoystickSize);
        }

        [Test]
        public void SetJoystickSize_AboveLargeBoundary_SnapsToLarge()
        {
            var gs = CreateGlobalState();

            gs.SetJoystickSize(5.0f);

            Assert.AreEqual(1.25f, gs.State.JoystickSize);
        }

        [Test]
        public void SetJoystickSize_MidRangeValue_SnapsToNearestBucket_AndFiresSettingsChanged()
        {
            var gs = CreateGlobalState();
            bool fired = false;
            gs.SettingsChanged += () => fired = true;

            gs.SetJoystickSize(1.1f); // SaveLogic.SnapJoystickSize buckets 1.1 -> Medium.

            Assert.AreEqual(1.0f, gs.State.JoystickSize, 0.0001f);
            Assert.IsTrue(fired);
        }

        [Test]
        public void SetJoystickMode_SetsIntValueAndSaves()
        {
            var gs = CreateGlobalState();

            gs.SetJoystickMode(VirtualJoystickMode.Fixed);

            Assert.AreEqual((int)VirtualJoystickMode.Fixed, gs.State.JoystickMode);
            Assert.AreEqual((int)VirtualJoystickMode.Fixed, SaveService.Load().JoystickMode);
        }

        [Test]
        public void SetJoystickMode_OutOfRangeValue_NormalizesToDynamicBeforePersisting()
        {
            var gs = CreateGlobalState();

            gs.SetJoystickMode((VirtualJoystickMode)99);

            Assert.AreEqual(1, gs.State.JoystickMode);
            Assert.AreEqual(1, SaveService.Load().JoystickMode);
        }

        // ==================== ApplyRoundResults ====================

        [Test]
        public void ApplyRoundResults_NullRound_Throws()
        {
            var gs = CreateGlobalState();

            Assert.Throws<ArgumentNullException>(() => gs.ApplyRoundResults(null));
        }

        [Test]
        public void ApplyRoundResults_RecordsIntoEndlessTable_ForBattleMode()
        {
            var gs = CreateGlobalState();
            var round = BuildRound(ArenaId.Mall, GameMode.Endless, finalScore: 150);

            gs.ApplyRoundResults(round);

            Assert.IsTrue(gs.State.EndlessBestScores.ContainsKey(ArenaId.Mall));
            Assert.Contains(150, gs.State.EndlessBestScores[ArenaId.Mall]);
            Assert.IsFalse(gs.State.ArcadeBestScores.ContainsKey(ArenaId.Mall));
        }

        [Test]
        public void ApplyRoundResults_RecordsIntoArcadeTable_ForArcadeMode()
        {
            var gs = CreateGlobalState();
            var round = BuildRound(ArenaId.Mall, GameMode.Arcade, finalScore: 150);

            gs.ApplyRoundResults(round);

            Assert.IsTrue(gs.State.ArcadeBestScores.ContainsKey(ArenaId.Mall));
            Assert.Contains(150, gs.State.ArcadeBestScores[ArenaId.Mall]);
        }

        [Test]
        public void ApplyRoundResults_AwardsCoins()
        {
            var gs = CreateGlobalState();
            var round = BuildRound(ArenaId.Mall, GameMode.Endless, finalScore: 100);
            round.CoinsCollected = 30;

            gs.ApplyRoundResults(round);

            Assert.AreEqual(30, gs.State.Coins);
            Assert.AreEqual(30, SaveService.Load().Coins);
        }

        [Test]
        public void ApplyRoundResults_FirstScoreInArena_IsNewArenaBestAndTop3()
        {
            var gs = CreateGlobalState();
            var round = BuildRound(ArenaId.Mall, GameMode.Endless, finalScore: 100);

            var summary = gs.ApplyRoundResults(round);

            Assert.IsTrue(summary.IsNewArenaBest);
            Assert.IsTrue(summary.IsTop3);
            Assert.AreEqual(100, summary.FinalScore);
            CollectionAssert.AreEqual(new[] { 100 }, summary.UpdatedTopScores);
        }

        [Test]
        public void ApplyRoundResults_LowerScoreNotInTop3_FlagsFalse()
        {
            var gs = CreateGlobalState();
            gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 500));
            gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 400));
            gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 300));

            var summary = gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 50));

            Assert.IsFalse(summary.IsNewArenaBest);
            Assert.IsFalse(summary.IsTop3);
        }

        [Test]
        public void ApplyRoundResults_NewGlobalBest_FiresBestScoreChanged()
        {
            var gs = CreateGlobalState();
            int? fired = null;
            gs.BestScoreChanged += s => fired = s;

            var summary = gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 200));

            Assert.IsTrue(summary.IsNewGlobalBest);
            Assert.AreEqual(200, fired);
        }

        [Test]
        public void ApplyRoundResults_NoGlobalBestChange_DoesNotFireBestScoreChanged()
        {
            var gs = CreateGlobalState();
            gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 500));
            bool fired = false;
            gs.BestScoreChanged += _ => fired = true;

            var summary = gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 100));

            Assert.IsFalse(summary.IsNewGlobalBest);
            Assert.IsFalse(fired);
        }

        [Test]
        public void ApplyRoundResults_ZeroCoinsCollected_DoesNotFireCoinsChanged()
        {
            var gs = CreateGlobalState();
            bool fired = false;
            gs.CoinsChanged += _ => fired = true;

            var round = BuildRound(ArenaId.Mall, GameMode.Endless, 100);
            round.CoinsCollected = 0;
            gs.ApplyRoundResults(round);

            Assert.IsFalse(fired);
        }

        [Test]
        public void ApplyRoundResults_NonZeroCoinsCollected_FiresCoinsChanged()
        {
            var gs = CreateGlobalState();
            bool fired = false;
            gs.CoinsChanged += _ => fired = true;

            var round = BuildRound(ArenaId.Mall, GameMode.Endless, 100);
            round.CoinsCollected = 5;
            gs.ApplyRoundResults(round);

            Assert.IsTrue(fired);
        }

        [Test]
        public void ApplyRoundResults_ArenaUnlockBoundary_199DoesNotUnlockOhio_200Unlocks()
        {
            var gs = CreateGlobalState();
            var unlocked = new List<ArenaId>();
            gs.ArenaUnlocked += a => unlocked.Add(a);

            var below = gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 199));
            Assert.IsFalse(below.NewlyUnlockedEndlessArenas.Contains(ArenaId.Ohio));
            Assert.IsFalse(unlocked.Contains(ArenaId.Ohio));

            var atThreshold = gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 200));
            Assert.IsTrue(atThreshold.NewlyUnlockedEndlessArenas.Contains(ArenaId.Ohio));
            Assert.IsTrue(unlocked.Contains(ArenaId.Ohio));
        }

        [Test]
        public void ApplyRoundResults_SavesStateThroughTempDirSeam()
        {
            var gs = CreateGlobalState();
            var round = BuildRound(ArenaId.Mall, GameMode.Endless, 250);
            round.CoinsCollected = 12;

            gs.ApplyRoundResults(round);

            var reloaded = SaveService.Load();
            Assert.AreEqual(12, reloaded.Coins);
            Assert.Contains(250, reloaded.EndlessBestScores[ArenaId.Mall]);
        }

        // A zero/negative final score is a legitimate round (e.g. a
        // player who collected coins but never scored) - ProgressionHelper.RecordScore rejects
        // scores <= 0 (no table entry), but coins must still be awarded unconditionally.
        [Test]
        public void ApplyRoundResults_FinalScoreZeroOrNegative_StillAwardsCoinsButCreatesNoTableEntry()
        {
            var gs = CreateGlobalState();
            var round = BuildRound(ArenaId.Mall, GameMode.Endless, finalScore: 0);
            round.CoinsCollected = 15;

            var summary = gs.ApplyRoundResults(round);

            Assert.AreEqual(15, gs.State.Coins);
            Assert.IsFalse(gs.State.EndlessBestScores.ContainsKey(ArenaId.Mall));
            Assert.IsFalse(summary.IsNewArenaBest);
            Assert.IsFalse(summary.IsTop3);
        }

        [Test]
        public void ApplyRoundResults_NegativeFinalScore_StillAwardsCoinsButCreatesNoTableEntry()
        {
            var gs = CreateGlobalState();
            var round = BuildRound(ArenaId.Mall, GameMode.Endless, finalScore: -50);
            round.CoinsCollected = 8;

            gs.ApplyRoundResults(round);

            Assert.AreEqual(8, gs.State.Coins);
            Assert.IsFalse(gs.State.EndlessBestScores.ContainsKey(ArenaId.Mall));
        }

        // Arena unlocks are derived from best scores via
        // ProgressionHelper - ApplyRoundResults never touches the
        // legacy explicit UnlockedArenaIds list (that's UnlockArena's job, a separate producer -
        // see ArenaUnlocked's doc comment).
        [Test]
        public void ApplyRoundResults_DoesNotTouchUnlockedArenaIdsList()
        {
            var gs = CreateGlobalState();
            var before = new List<ArenaId>(gs.State.UnlockedArenaIds);

            gs.ApplyRoundResults(BuildRound(ArenaId.Mall, GameMode.Endless, 200));

            CollectionAssert.AreEqual(before, gs.State.UnlockedArenaIds);
        }

        // ==================== Duplicate instance ====================

        [Test]
        public void DuplicateInstance_StateDelegatesToRealInstance_NoDataWipe()
        {
            var first = CreateGlobalState();
            first.AddCoins(500);

            var secondGO = new GameObject("GlobalState-duplicate");
            GlobalState second = null;
            try
            {
                second = secondGO.AddComponent<GlobalState>();

                // Touching the duplicate's State must NOT return blank field-initializer defaults -
                // it must delegate to the real (first) instance's already-loaded data.
                Assert.AreEqual(500, second.State.Coins,
                    "a duplicate instance's State must delegate to the real instance's data, not blank defaults");

                // Mutating through the duplicate must flow through to the real instance's data
                // rather than silently operating on (and persisting) a throwaway blank state.
                second.AddCoins(10);

                Assert.AreEqual(510, first.State.Coins,
                    "mutating via a duplicate must flow through to the real instance's state");
                Assert.AreEqual(510, SaveService.Load().Coins,
                    "mutation via a duplicate must persist the REAL data, not overwrite the save file with defaults");
            }
            finally
            {
                if (secondGO != null) UnityEngine.Object.DestroyImmediate(secondGO);
            }
        }

        // ==================== DevFlags seam ====================

        [Test]
        public void Awake_PublishesItselfAsTheProgressionHelperDevFlagsSeam()
        {
            var gs = CreateGlobalState();

            Assert.AreSame(gs, ProgressionHelper.DevFlags);
        }

        // Guards the fixture-order hazard this class doc warns about: without the OnDestroy
        // restore, the static would keep pointing at a destroyed GlobalState after this test
        // (or any other fixture) tears its instance down, so the seam would keep serving that
        // torn-down instance's last ShowSpriteShowcase value instead of falling back to off —
        // which would break SpriteShowcaseArenaAuthoringTests' _ByDefaultDevFlags tests depending
        // on run order.
        //
        // The headless batchmode EditMode runner does not reliably invoke OnDestroy for a
        // script-built GameObject on DestroyImmediate — the same hazard this fixture's SetUp/
        // TearDown comments document, and the one GameControllerPlayerSpeedEffectLifecycleTests
        // works around by invoking the private lifecycle method directly. This test does the
        // same: drive the production OnDestroy restore explicitly, so the assertions exercise
        // the real restore (not the test-only ResetForTests seam). Production code is unchanged;
        // the restore is correct and is the Play Mode / scene-teardown mechanism invoked here by
        // reflection because the engine callback is not.
        [Test]
        public void OnDestroy_RestoresTheDefaultDevFlagsSeam()
        {
            var gs = CreateGlobalState();
            Assert.AreSame(gs, ProgressionHelper.DevFlags);

            // Dev-enable the flag so the restore has a real value to zero out — the defect is a
            // torn-down instance left serving a modified (ON) flag rather than the default off.
            gs.ShowSpriteShowcase = true;
            Assert.IsTrue(ProgressionHelper.DevFlags.ShowSpriteShowcase);

            InvokeOnDestroy(gs);

            Assert.IsNull(GlobalState.Instance);
            Assert.IsInstanceOf<DefaultDevFlags>(ProgressionHelper.DevFlags);
            Assert.IsFalse(ProgressionHelper.DevFlags.ShowSpriteShowcase);
        }

        // Drives a MonoBehaviour's private OnDestroy directly, working around the headless EditMode
        // runner not invoking the engine callback for a script-built GameObject on DestroyImmediate
        // (mirrors GameControllerPlayerSpeedEffectLifecycleTests.InvokePrivateLifecycle). Today
        // GlobalState.OnDestroy only mutates the static Instance + ProgressionHelper.DevFlags seam,
        // so invoking it while the object is still alive is behaviorally identical to the real
        // callback; this comment flags that for any future maintainer who adds native-state work.
        private static void InvokeOnDestroy(GlobalState target)
        {
            MethodInfo method = typeof(GlobalState).GetMethod(
                "OnDestroy",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "GlobalState must define OnDestroy for the seam restore.");
            method.Invoke(target, null);
        }

        // This is A4's automated half: it proves the showcase card's Play button actually goes
        // live off the published seam, not just that the seam holds a reference.
        [Test]
        public void ShowSpriteShowcase_DrivesTheShowcaseUnlockPredicate_ThroughThePublishedSeam()
        {
            var gs = CreateGlobalState();
            var state = new GamePersistentState();

            Assert.IsFalse(ProgressionHelper.IsEndlessArenaUnlocked(state, ArenaId.SpriteShowcase));
            Assert.IsFalse(ProgressionHelper.IsArcadeArenaUnlocked(state, ArenaId.SpriteShowcase));

            gs.ShowSpriteShowcase = true;

            Assert.IsTrue(ProgressionHelper.IsEndlessArenaUnlocked(state, ArenaId.SpriteShowcase));
            Assert.IsTrue(ProgressionHelper.IsArcadeArenaUnlocked(state, ArenaId.SpriteShowcase));
        }

        private static RoundState BuildRound(ArenaId arenaId, GameMode mode, int finalScore)
        {
            return new RoundState
            {
                ArenaId = arenaId,
                Mode = mode,
                FinalScore = finalScore,
                MaxHerdSize = 0,
                BotsDefeated = 0,
                CoinsCollected = 0,
            };
        }
    }
}
