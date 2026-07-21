namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using CapySwarm.Config;
    using CapySwarm.Services;
    using CapySwarm.Types;
    using Newtonsoft.Json.Linq;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class SaveServiceIOTests
    {
        private string _tempDir;

        [NUnit.Framework.SetUp]
        public void SetUp()
        {
            SavePathProvider.ResetForTests();
            SaveService.ResetDelegates();
            _tempDir = Path.Combine(Path.GetTempPath(), "capy_save_service_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [NUnit.Framework.TearDown]
        public void TearDown()
        {
            SavePathProvider.ResetForTests();
            SaveService.ResetDelegates();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }

        // ==================== Round trip ====================

        [TestCase]
        public void SaveThenLoad_RoundTripsAllScalarFields()
        {
            var state = new GamePersistentState
            {
                Coins = 1234,
                BestScore = 777,
                // "banana" must actually be unlocked for this to be a valid state to round-trip -
                // SaveLogic.ReconcileSelectedSkin resets SelectedSkinId to "default" on load if it
                // points at a locked skin.
                SelectedSkinId = "banana",
                Skins = SaveLogic.ReconcileSkins(new List<string> { "banana" }),
                MusicEnabled = false,
                SoundEnabled = false,
                HapticsEnabled = false,
                JoystickSize = 1.25f,
                JoystickMode = 0,
                HighContrastMode = true,
                ReducedMotionMode = true,
                HasSeenInGameOnboarding = true
            };

            SaveService.Save(state);
            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(1234);
            AssertInt(loaded.BestScore).IsEqual(777);
            AssertString(loaded.SelectedSkinId).IsEqual("banana");
            AssertBool(loaded.MusicEnabled).IsFalse();
            AssertBool(loaded.SoundEnabled).IsFalse();
            AssertBool(loaded.HapticsEnabled).IsFalse();
            AssertFloat(loaded.JoystickSize).IsEqual(1.25f);
            AssertInt(loaded.JoystickMode).IsEqual(0);
            AssertBool(loaded.HighContrastMode).IsTrue();
            AssertBool(loaded.ReducedMotionMode).IsTrue();
            AssertBool(loaded.HasSeenInGameOnboarding).IsTrue();
        }

        [TestCase]
        public void SaveThenLoad_RoundTripsMultipleArenaBestScoreTables()
        {
            var state = new GamePersistentState
            {
                ArcadeBestScores = new Dictionary<ArenaId, List<int>>
                {
                    [ArenaId.Mall] = new List<int> { 300, 200, 100 },
                    [ArenaId.Ohio] = new List<int> { 450 }
                },
                EndlessBestScores = new Dictionary<ArenaId, List<int>>
                {
                    [ArenaId.PoolParty] = new List<int> { 600, 500 },
                    [ArenaId.Backrooms] = new List<int> { 700 }
                }
            };

            SaveService.Save(state);
            var loaded = SaveService.Load();

            AssertInt(loaded.ArcadeBestScores[ArenaId.Mall].Count).IsEqual(3);
            AssertInt(loaded.ArcadeBestScores[ArenaId.Mall][0]).IsEqual(300);
            AssertInt(loaded.ArcadeBestScores[ArenaId.Mall][1]).IsEqual(200);
            AssertInt(loaded.ArcadeBestScores[ArenaId.Mall][2]).IsEqual(100);
            AssertInt(loaded.ArcadeBestScores[ArenaId.Ohio][0]).IsEqual(450);
            AssertInt(loaded.EndlessBestScores[ArenaId.PoolParty][0]).IsEqual(600);
            AssertInt(loaded.EndlessBestScores[ArenaId.PoolParty][1]).IsEqual(500);
            AssertInt(loaded.EndlessBestScores[ArenaId.Backrooms][0]).IsEqual(700);
        }

        [TestCase]
        public void SaveThenLoad_RoundTripsUnlockedArenaIdsAndSkins()
        {
            var state = new GamePersistentState
            {
                UnlockedArenaIds = new List<ArenaId> { ArenaId.Mall, ArenaId.Ohio, ArenaId.PoolParty },
                Skins = SaveLogic.ReconcileSkins(new List<string> { "banana" })
            };

            SaveService.Save(state);
            var loaded = SaveService.Load();

            AssertInt(loaded.UnlockedArenaIds.Count).IsEqual(3);
            AssertBool(loaded.UnlockedArenaIds.Contains(ArenaId.PoolParty)).IsTrue();
            AssertBool(loaded.Skins.First(s => s.Id == "banana").Unlocked).IsTrue();
            AssertBool(loaded.Skins.First(s => s.Id == "default").Unlocked).IsTrue();
        }

        [TestCase]
        public void SaveThenLoad_RoundTripsArenaHighScores()
        {
            var state = new GamePersistentState
            {
                ArenaHighScores = new Dictionary<ArenaId, int> { [ArenaId.Mall] = 555, [ArenaId.Ohio] = 321 }
            };

            SaveService.Save(state);
            var loaded = SaveService.Load();

            AssertInt(loaded.ArenaHighScores[ArenaId.Mall]).IsEqual(555);
            AssertInt(loaded.ArenaHighScores[ArenaId.Ohio]).IsEqual(321);
        }

        // ==================== Missing fields -> defaults ====================

        [TestCase]
        public void Load_MissingFile_ReturnsDefaults()
        {
            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(0);
            AssertInt(loaded.BestScore).IsEqual(0);
            AssertString(loaded.SelectedSkinId).IsEqual("default");
            AssertInt(loaded.UnlockedArenaIds.Count).IsEqual(1);
            AssertBool(loaded.UnlockedArenaIds.Contains(ArenaId.Mall)).IsTrue();
            AssertBool(loaded.MusicEnabled).IsTrue();
            AssertBool(loaded.SoundEnabled).IsTrue();
            AssertBool(loaded.HapticsEnabled).IsTrue();
            AssertFloat(loaded.JoystickSize).IsEqual(1.0f);
            AssertInt(loaded.JoystickMode).IsEqual(1);
            AssertBool(loaded.HighContrastMode).IsFalse();
            AssertBool(loaded.ReducedMotionMode).IsFalse();
            AssertBool(loaded.HasSeenInGameOnboarding).IsFalse();
            AssertBool(loaded.Skins.First(s => s.Id == "default").Unlocked).IsTrue();
        }

        [TestCase]
        public void UnconfiguredPath_LoadsDefaultsAndSaveDoesNotTouchWorkingDirectory()
        {
            SavePathProvider.ResetForTests();

            string workingSave = Path.Combine(Environment.CurrentDirectory, SavePathProvider.SaveFileName);
            string workingBackup = Path.Combine(Environment.CurrentDirectory, SavePathProvider.BackupFileName);
            string workingTemp = Path.Combine(Environment.CurrentDirectory, SavePathProvider.TempFileName);
            NUnit.Framework.Assert.IsFalse(File.Exists(workingSave), "Test requires a clean working-directory save path.");
            NUnit.Framework.Assert.IsFalse(File.Exists(workingBackup), "Test requires a clean working-directory backup path.");
            NUnit.Framework.Assert.IsFalse(File.Exists(workingTemp), "Test requires a clean working-directory temp path.");

            NUnit.Framework.Assert.IsNull(SavePathProvider.Directory);
            NUnit.Framework.Assert.IsNull(SavePathProvider.SaveFilePath);
            NUnit.Framework.Assert.DoesNotThrow(() =>
            {
                var loaded = SaveService.Load();
                AssertInt(loaded.Coins).IsEqual(0);
                SaveService.Save(new GamePersistentState { Coins = 99 });
            });

            AssertBool(File.Exists(workingSave)).IsFalse();
            AssertBool(File.Exists(workingBackup)).IsFalse();
            AssertBool(File.Exists(workingTemp)).IsFalse();
        }

        [TestCase]
        public void RuntimeDefaults_FillEmptySlotsRespectOverridesAndResetCleanly()
        {
            SavePathProvider.ResetForTests();
            SaveService.ResetDelegates();

            SaveService.ErrorAction("fallback-before-configuration");
            NUnit.Framework.Assert.IsNull(SavePathProvider.Directory);

            string runtimeDirectory = Path.Combine(_tempDir, "runtime");
            var configuredErrors = new List<string>();
            SavePathProvider.ConfigureRuntimeDefault(() => runtimeDirectory);
            SaveService.ConfigureRuntimeDefault(configuredErrors.Add);

            AssertBool(SavePathProvider.HasRuntimeDefault).IsTrue();
            AssertBool(SaveService.HasRuntimeDefault).IsTrue();
            AssertString(SavePathProvider.Directory).IsEqual(runtimeDirectory);

            SavePathProvider.ConfigureRuntimeDefault(() => Path.Combine(_tempDir, "replacement"));
            SaveService.ConfigureRuntimeDefault(_ => NUnit.Framework.Assert.Fail("Configured error callback was overwritten."));
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
            AssertString(SavePathProvider.Directory).IsEqual(_tempDir);
            SaveService.ErrorAction("configured");
            NUnit.Framework.Assert.That(configuredErrors, NUnit.Framework.Is.EqualTo(new[] { "configured" }));

            SavePathProvider.SetOverrideDirectoryForTests(string.Empty);
            AssertString(SavePathProvider.Directory).IsEqual(runtimeDirectory);

            SavePathProvider.ResetForTests();
            SaveService.ResetDelegates();
            var explicitErrors = new List<string>();
            SaveService.ErrorAction = explicitErrors.Add;
            SaveService.ConfigureRuntimeDefault(_ => NUnit.Framework.Assert.Fail("Explicit error callback was overwritten."));
            SaveService.ErrorAction("explicit");
            NUnit.Framework.Assert.That(explicitErrors, NUnit.Framework.Is.EqualTo(new[] { "explicit" }));

            SaveService.ResetDelegates();
            AssertBool(SavePathProvider.HasRuntimeDefault).IsFalse();
            AssertBool(SaveService.HasRuntimeDefault).IsFalse();
            NUnit.Framework.Assert.IsNull(SavePathProvider.Directory);
            NUnit.Framework.Assert.DoesNotThrow(() => SaveService.ErrorAction("fallback-after-reset"));
        }

        [TestCase]
        public void Load_FileWithMissingFields_FillsDefaultsForThoseFieldsOnly()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"coins\": 500 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(500);
            AssertInt(loaded.BestScore).IsEqual(0);
            AssertString(loaded.SelectedSkinId).IsEqual("default");
            AssertBool(loaded.MusicEnabled).IsTrue();
        }

        // ==================== Type coercion ====================

        [TestCase]
        public void Load_IntFieldAsString_IsCoerced()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"coins\": \"250\" }");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(250);
        }

        [TestCase]
        public void Load_BoolFieldAsInt_IsCoerced()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"musicEnabled\": 0 }");

            var loaded = SaveService.Load();

            AssertBool(loaded.MusicEnabled).IsFalse();
        }

        [TestCase]
        public void Load_BoolFieldAsFloat_IsCoerced()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"soundEnabled\": 0.5 }");

            var loaded = SaveService.Load();

            AssertBool(loaded.SoundEnabled).IsTrue();
        }

        [TestCase]
        public void Load_FloatFieldAsInt_IsCoerced()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"joystickSize\": 1 }");

            var loaded = SaveService.Load();

            AssertFloat(loaded.JoystickSize).IsEqual(1.0f);
        }

        [TestCase]
        public void Load_StringFieldAsNumber_FallsBackToDefault()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"selectedSkinId\": 5 }");

            var loaded = SaveService.Load();

            AssertString(loaded.SelectedSkinId).IsEqual("default");
        }

        // ==================== Corruption ====================

        [TestCase]
        public void Load_CorruptedJson_ReturnsDefaultsAndWritesBackup()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ this is not valid json ");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(0);
            AssertBool(File.Exists(SavePathProvider.BackupFilePath)).IsTrue();
        }

        [TestCase]
        public void Load_NonObjectJson_ReturnsDefaultsAndWritesBackup()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "[1, 2, 3]");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(0);
            AssertBool(File.Exists(SavePathProvider.BackupFilePath)).IsTrue();
        }

        // ==================== Unknown / current version ====================

        [TestCase]
        public void Load_UnknownFutureVersion_ReturnsDefaultsAndWritesBackup()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"saveVersion\": 999, \"coins\": 42 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(0);
            AssertBool(File.Exists(SavePathProvider.BackupFilePath)).IsTrue();
        }

        [TestCase]
        public void Load_CurrentVersion_LoadsNormallyWithoutBackup()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"saveVersion\": 1, \"coins\": 42 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(42);
            AssertBool(File.Exists(SavePathProvider.BackupFilePath)).IsFalse();
        }

        [TestCase]
        public void Load_MissingVersionField_TreatedAsCurrentVersionWithoutBackup()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"coins\": 42 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(42);
            AssertBool(File.Exists(SavePathProvider.BackupFilePath)).IsFalse();
        }

        // ==================== Save writes current version ====================

        [TestCase]
        public void Save_WritesSaveVersionField()
        {
            var state = new GamePersistentState { Coins = 5 };

            SaveService.Save(state);
            string json = File.ReadAllText(SavePathProvider.SaveFilePath);
            var obj = JObject.Parse(json);

            AssertInt(obj.Value<int>("saveVersion")).IsEqual(1);
        }

        // ==================== Top-3 normalization on load ====================

        [TestCase]
        public void Load_UnsortedFiveEntryList_NormalizesToSortedTop3()
        {
            const string json = "{ \"arcadeBestScores\": { \"Mall\": [10, 90, 30, 70, 50] } }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            AssertInt(loaded.ArcadeBestScores[ArenaId.Mall].Count).IsEqual(3);
            AssertInt(loaded.ArcadeBestScores[ArenaId.Mall][0]).IsEqual(90);
            AssertInt(loaded.ArcadeBestScores[ArenaId.Mall][1]).IsEqual(70);
            AssertInt(loaded.ArcadeBestScores[ArenaId.Mall][2]).IsEqual(50);
        }

        // ==================== Joystick snap on load ====================

        [TestCase]
        public void Load_UnsnappedJoystickSize_SnapsToNearestDiscreteValue()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"joystickSize\": 0.9 }");

            var loaded = SaveService.Load();

            AssertFloat(loaded.JoystickSize).IsEqual(1.0f);
        }

        // ==================== Joystick mode normalization on load ====================

        [TestCase]
        public void Load_JoystickModeRetiredThirdModeValue_NormalizesToDynamic()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"joystickMode\": 2 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.JoystickMode).IsEqual(1);
        }

        [TestCase]
        public void Load_JoystickModeOutOfRange_NormalizesToDynamic()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"joystickMode\": 99 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.JoystickMode).IsEqual(1);
        }

        [TestCase]
        public void Load_JoystickModeFixed_PassesThroughUnchanged()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"joystickMode\": 0 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.JoystickMode).IsEqual(0);
        }

        // ==================== Skins reconciliation on load ====================

        [TestCase]
        public void Load_UnknownSkinId_SilentlyDropped()
        {
            const string json = "{ \"unlockedSkinIds\": [\"banana\", \"not-a-real-skin\"] }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            AssertInt(loaded.Skins.Count).IsEqual(Skins.DefaultSkins.Count);
            AssertBool(loaded.Skins.Any(s => s.Id == "not-a-real-skin")).IsFalse();
            AssertBool(loaded.Skins.First(s => s.Id == "banana").Unlocked).IsTrue();
        }

        [TestCase]
        public void Load_DefaultSkinAlwaysUnlocked_EvenIfNotInUnlockedIds()
        {
            const string json = "{ \"unlockedSkinIds\": [] }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            AssertBool(loaded.Skins.First(s => s.Id == "default").Unlocked).IsTrue();
        }

        [TestCase]
        public void Load_SkinNotInUnlockedIds_AppearsLocked()
        {
            const string json = "{ \"unlockedSkinIds\": [] }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            var nonDefault = loaded.Skins.Where(s => s.Id != "default");
            AssertBool(nonDefault.All(s => !s.Unlocked)).IsTrue();
        }

        // A save file whose selectedSkinId points at a
        // skin that ends up locked (here: "banana" is a real skin but wasn't in unlockedSkinIds,
        // so ReconcileSkins leaves it locked) must fall back to "default" on load rather than
        // silently select an unowned/locked skin.
        [TestCase]
        public void Load_SelectedSkinIsLocked_FallsBackToDefault()
        {
            const string json = "{ \"selectedSkinId\": \"banana\", \"unlockedSkinIds\": [] }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            AssertString(loaded.SelectedSkinId).IsEqual("default");
        }

        [TestCase]
        public void Load_SelectedSkinIsUnknown_FallsBackToDefault()
        {
            const string json = "{ \"selectedSkinId\": \"not-a-real-skin\" }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            AssertString(loaded.SelectedSkinId).IsEqual("default");
        }

        [TestCase]
        public void Load_SelectedSkinIsUnlocked_PassesThrough()
        {
            const string json = "{ \"selectedSkinId\": \"banana\", \"unlockedSkinIds\": [\"banana\"] }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            AssertString(loaded.SelectedSkinId).IsEqual("banana");
        }

        // ==================== Atomic writes ====================

        [TestCase]
        public void Save_OverwritesExistingFile_WithoutLeavingTmpFile()
        {
            var state1 = new GamePersistentState { Coins = 1 };
            SaveService.Save(state1);

            var state2 = new GamePersistentState { Coins = 2 };
            SaveService.Save(state2);

            var loaded = SaveService.Load();
            AssertInt(loaded.Coins).IsEqual(2);
            AssertBool(File.Exists(SavePathProvider.TempFilePath)).IsFalse();
        }

        // ==================== overflow-safe numeric reading regression tests ====================
        //
        // JTokenType.Integer spans long/BigInteger, but every reader used to narrow-
        // cast straight to int/float, so an out-of-Int32-range JSON integer threw an
        // OverflowException that escaped Load() entirely — including for `saveVersion` itself,
        // BEFORE the future-version guard it exists to protect got a chance to run. Fixed by
        // reading wide (TryReadNumeric -> double) and clamping (ClampToInt/ClampToFloat), plus
        // moving the version check + LoadFromDict inside the same try/catch as the JSON parse so
        // any remaining throw is treated as corruption rather than escaping.

        [TestCase]
        public void Load_CoinsOutOfInt32RangeAsLong_ClampsToIntMaxValueWithoutBackup()
        {
            // 3,000,000,000 fits comfortably in Int64/double but overflows Int32.
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"coins\": 3000000000 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(int.MaxValue);
            AssertBool(File.Exists(SavePathProvider.BackupFilePath)).IsFalse();
        }

        [TestCase]
        public void Load_CoinsBigIntegerSizedLiteral_ClampsWithoutThrowOrBackup()
        {
            // Exceeds even UInt64.MaxValue - Newtonsoft parses this as a BigInteger-backed
            // JTokenType.Integer token. Must not throw; must clamp rather than crash Load().
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"coins\": 99999999999999999999999999999999 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(int.MaxValue);
            AssertBool(File.Exists(SavePathProvider.BackupFilePath)).IsFalse();
        }

        [TestCase]
        public void Load_HugeSaveVersion_StillCorrectlyTreatedAsFutureVersion()
        {
            // Before the fix, reading this saveVersion threw OverflowException BEFORE the
            // `version > CurrentSaveVersion` guard ran, so the file was never backed up the way an
            // unknown-future-version file is supposed to be. Now it must clamp to int.MaxValue,
            // compare > CurrentSaveVersion as true, and go through the normal future-version path.
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"saveVersion\": 99999999999999999999, \"coins\": 42 }");

            var loaded = SaveService.Load();

            AssertInt(loaded.Coins).IsEqual(0); // defaults - the huge version discarded the file
            AssertBool(File.Exists(SavePathProvider.BackupFilePath)).IsTrue();
        }

        [TestCase]
        public void Load_JoystickSizeOutOfInt32RangeAsLong_DoesNotThrowAndSnaps()
        {
            // joystickSize is a float field, but the reader's Integer branch used to call
            // token.Value<int>() first — throwing for a JSON integer literal too big for Int32
            // even though the eventual float target could hold it fine.
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"joystickSize\": 5000000000 }");

            var loaded = SaveService.Load();

            // Any value this large snaps to Large (>= 1.125 boundary) - the point is it must not throw.
            AssertFloat(loaded.JoystickSize).IsEqual(1.25f);
        }

        [TestCase]
        public void Load_BestScoreArrayEntryHuge_ClampsWithoutThrow()
        {
            const string json = "{ \"arcadeBestScores\": { \"Mall\": [99999999999999999999999999999999, 10, 20] } }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            AssertInt(loaded.ArcadeBestScores[ArenaId.Mall][0]).IsEqual(int.MaxValue);
            AssertBool(File.Exists(SavePathProvider.BackupFilePath)).IsFalse();
        }

        // Enum.TryParse<ArenaId> alone accepts numeric strings as a raw underlying-value cast
        // (e.g. "99" -> (ArenaId)99, a value with no named member) instead of failing the way a
        // non-numeric garbage string already does. Every arena-id parse site now additionally
        // requires Enum.IsDefined.

        [TestCase]
        public void Load_UnlockedArenaIdsNumericStringNotADefinedArena_IsDropped()
        {
            const string json = "{ \"unlockedArenaIds\": [\"99\", \"Ohio\"] }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            AssertInt(loaded.UnlockedArenaIds.Count).IsEqual(1);
            AssertBool(loaded.UnlockedArenaIds.Contains(ArenaId.Ohio)).IsTrue();
        }

        [TestCase]
        public void Load_ArenaHighScoresNumericKeyNotADefinedArena_IsDropped()
        {
            const string json = "{ \"arenaHighScores\": { \"99\": 500, \"Mall\": 300 } }";
            File.WriteAllText(SavePathProvider.SaveFilePath, json);

            var loaded = SaveService.Load();

            AssertInt(loaded.ArenaHighScores.Count).IsEqual(1);
            AssertInt(loaded.ArenaHighScores[ArenaId.Mall]).IsEqual(300);
        }

        // Save() must never throw - it sits on gameplay paths.

        [TestCase]
        public void Save_NeverThrows_WhenDirectoryCreationFails()
        {
            // Point the save directory at a path that already exists as a plain FILE (not a
            // directory) - Directory.CreateDirectory throws IOException on that path, exercising
            // Save()'s outer try/catch without relying on platform-specific permission tricks.
            string conflictingPath = Path.Combine(Path.GetTempPath(), "capy_save_dir_conflict_" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(conflictingPath, "not a directory");
            SavePathProvider.SetOverrideDirectoryForTests(conflictingPath);
            var errors = new List<string>();
            SaveService.ErrorAction = errors.Add;

            try
            {
                NUnit.Framework.Assert.DoesNotThrow(() => SaveService.Save(new GamePersistentState { Coins = 1 }));
                AssertInt(errors.Count).IsEqual(1);
                NUnit.Framework.StringAssert.StartsWith("SaveService.Save failed: IOException:", errors[0]);
            }
            finally
            {
                File.Delete(conflictingPath);
            }
        }

        // TryParse calls use CultureInfo.InvariantCulture so a device set to a comma-decimal
        // locale still parses save-file numbers correctly.

        [TestCase]
        public void Load_JoystickSizeAsInvariantCultureString_ParsesWithDot()
        {
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"joystickSize\": \"1.25\" }");

            var loaded = SaveService.Load();

            AssertFloat(loaded.JoystickSize).IsEqual(1.25f);
        }
    }
}
