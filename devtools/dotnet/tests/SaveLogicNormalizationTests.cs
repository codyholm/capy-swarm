namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using CapySwarm.Config;
    using CapySwarm.Services;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class SaveLogicNormalizationTests
    {
        // ==================== NormalizeBestScores ====================

        [TestCase]
        public void NormalizeBestScores_SortsDescendingAndClampsToTop3()
        {
            var state = new GamePersistentState
            {
                ArcadeBestScores = new Dictionary<ArenaId, List<int>>
                {
                    [ArenaId.Mall] = new List<int> { 10, 50, 30, 40, 20 }
                }
            };

            SaveLogic.NormalizeBestScores(state);

            var list = state.ArcadeBestScores[ArenaId.Mall];
            AssertInt(list.Count).IsEqual(3);
            AssertInt(list[0]).IsEqual(50);
            AssertInt(list[1]).IsEqual(40);
            AssertInt(list[2]).IsEqual(30);
        }

        [TestCase]
        public void NormalizeBestScores_NullTables_InitializesEmptyDictionaries()
        {
            var state = new GamePersistentState
            {
                ArcadeBestScores = null,
                EndlessBestScores = null
            };

            SaveLogic.NormalizeBestScores(state);

            NUnit.Framework.Assert.IsNotNull(state.ArcadeBestScores);
            NUnit.Framework.Assert.IsNotNull(state.EndlessBestScores);
        }

        [TestCase]
        public void NormalizeBestScores_NullEntryList_BecomesEmptyList()
        {
            var state = new GamePersistentState
            {
                ArcadeBestScores = new Dictionary<ArenaId, List<int>> { [ArenaId.Mall] = null }
            };

            SaveLogic.NormalizeBestScores(state);

            NUnit.Framework.Assert.IsNotNull(state.ArcadeBestScores[ArenaId.Mall]);
            AssertInt(state.ArcadeBestScores[ArenaId.Mall].Count).IsEqual(0);
        }

        [TestCase]
        public void NormalizeBestScores_RecomputesBestScoreFromArcadeAndEndless()
        {
            var state = new GamePersistentState
            {
                BestScore = 0,
                ArcadeBestScores = new Dictionary<ArenaId, List<int>> { [ArenaId.Mall] = new List<int> { 300 } },
                EndlessBestScores = new Dictionary<ArenaId, List<int>> { [ArenaId.Ohio] = new List<int> { 500 } }
            };

            SaveLogic.NormalizeBestScores(state);

            AssertInt(state.BestScore).IsEqual(500);
        }

        [TestCase]
        public void NormalizeBestScores_NeverLowersExistingBestScore()
        {
            var state = new GamePersistentState
            {
                BestScore = 999,
                ArcadeBestScores = new Dictionary<ArenaId, List<int>> { [ArenaId.Mall] = new List<int> { 50 } },
                EndlessBestScores = new Dictionary<ArenaId, List<int>>()
            };

            SaveLogic.NormalizeBestScores(state);

            AssertInt(state.BestScore).IsEqual(999);
        }

        // ==================== RecomputeGlobalBest ====================

        [TestCase]
        public void RecomputeGlobalBest_EmptyTables_ReturnsExistingBestScore()
        {
            var state = new GamePersistentState
            {
                BestScore = 42,
                ArcadeBestScores = new Dictionary<ArenaId, List<int>>(),
                EndlessBestScores = new Dictionary<ArenaId, List<int>>()
            };

            AssertInt(SaveLogic.RecomputeGlobalBest(state)).IsEqual(42);
        }

        [TestCase]
        public void RecomputeGlobalBest_TakesMaxAcrossAllArenasAndModes()
        {
            var state = new GamePersistentState
            {
                BestScore = 0,
                ArcadeBestScores = new Dictionary<ArenaId, List<int>>
                {
                    [ArenaId.Mall] = new List<int> { 100 },
                    [ArenaId.Ohio] = new List<int> { 250 }
                },
                EndlessBestScores = new Dictionary<ArenaId, List<int>>
                {
                    [ArenaId.PoolParty] = new List<int> { 180 }
                }
            };

            AssertInt(SaveLogic.RecomputeGlobalBest(state)).IsEqual(250);
        }

        [TestCase]
        public void RecomputeGlobalBest_IgnoresNullOrEmptyLists()
        {
            var state = new GamePersistentState
            {
                BestScore = 10,
                ArcadeBestScores = new Dictionary<ArenaId, List<int>>
                {
                    [ArenaId.Mall] = null,
                    [ArenaId.Ohio] = new List<int>()
                },
                EndlessBestScores = new Dictionary<ArenaId, List<int>>()
            };

            AssertInt(SaveLogic.RecomputeGlobalBest(state)).IsEqual(10);
        }

        // ==================== ReconcileSkins ====================

        [TestCase]
        public void ReconcileSkins_DefaultSkinAlwaysUnlocked_EvenWithEmptyIds()
        {
            var skins = SaveLogic.ReconcileSkins(new List<string>());

            var defaultSkin = skins.First(s => s.Id == "default");
            AssertBool(defaultSkin.Unlocked).IsTrue();
        }

        [TestCase]
        public void ReconcileSkins_UnlockedIds_MarksMatchingSkinsUnlocked()
        {
            var unlockedId = Skins.DefaultSkins.First(s => s.Id != "default").Id;

            var skins = SaveLogic.ReconcileSkins(new List<string> { unlockedId });

            AssertBool(skins.First(s => s.Id == unlockedId).Unlocked).IsTrue();
        }

        [TestCase]
        public void ReconcileSkins_UnknownSavedId_SilentlyDropped()
        {
            var skins = SaveLogic.ReconcileSkins(new List<string> { "totally-not-a-real-skin-id" });

            AssertInt(skins.Count).IsEqual(Skins.DefaultSkins.Count);
            AssertThat(skins.Any(s => s.Id == "totally-not-a-real-skin-id")).IsEqual(false);
        }

        [TestCase]
        public void ReconcileSkins_SkinNotInSavedIds_AppearsLocked()
        {
            var skins = SaveLogic.ReconcileSkins(new List<string>());

            var otherSkins = skins.Where(s => s.Id != "default");
            AssertBool(otherSkins.All(s => !s.Unlocked)).IsTrue();
        }

        [TestCase]
        public void ReconcileSkins_NullIds_ReturnsFullDefaultSkinRosterWithOnlyDefaultUnlocked()
        {
            var skins = SaveLogic.ReconcileSkins(null);

            AssertInt(skins.Count).IsEqual(Skins.DefaultSkins.Count);
            AssertBool(skins.First(s => s.Id == "default").Unlocked).IsTrue();
            AssertBool(skins.Where(s => s.Id != "default").All(s => !s.Unlocked)).IsTrue();
        }

        [TestCase]
        public void ReconcileSkins_OldOwnedIdsStayOwnedAndNewAbsentIdsStayLocked()
        {
            string[] existingPaidIds = { "frog", "banana", "party", "sunglasses", "crown" };
            var skins = SaveLogic.ReconcileSkins(existingPaidIds);

            AssertBool(skins.Where(s => s.Id == "default" || existingPaidIds.Contains(s.Id))
                .All(s => s.Unlocked)).IsTrue();
            AssertBool(skins.Where(s =>
                    s.Id == "fighter_hair" || s.Id == "bee" ||
                    s.Id == "frog_suit" || s.Id == "astronaut")
                .All(s => !s.Unlocked)).IsTrue();
        }

        [TestCase]
        public void NewSkin_CanBePurchasedAndSelected()
        {
            var state = new GamePersistentState
            {
                Coins = 600,
                SelectedSkinId = "default",
                Skins = SaveLogic.ReconcileSkins(new List<string>())
            };

            AssertBool(SaveLogic.TryPurchaseSkin(state, "fighter_hair")).IsTrue();
            AssertInt(state.Coins).IsEqual(0);
            AssertBool(state.Skins.Single(s => s.Id == "fighter_hair").Unlocked).IsTrue();
            AssertBool(SaveLogic.TrySelectSkin(state, "fighter_hair")).IsTrue();
            AssertString(state.SelectedSkinId).IsEqual("fighter_hair");
        }

        // ==================== ReconcileSelectedSkin ====================

        [TestCase]
        public void ReconcileSelectedSkin_UnlockedSkin_PassesThrough()
        {
            var skins = SaveLogic.ReconcileSkins(new List<string> { "banana" });

            var result = SaveLogic.ReconcileSelectedSkin("banana", skins);

            AssertString(result).IsEqual("banana");
        }

        [TestCase]
        public void ReconcileSelectedSkin_LockedSkin_FallsBackToDefault()
        {
            // "banana" exists but is NOT in the unlocked-ids list -> locked.
            var skins = SaveLogic.ReconcileSkins(new List<string>());

            var result = SaveLogic.ReconcileSelectedSkin("banana", skins);

            AssertString(result).IsEqual("default");
        }

        [TestCase]
        public void ReconcileSelectedSkin_UnknownSkinId_FallsBackToDefault()
        {
            var skins = SaveLogic.ReconcileSkins(new List<string>());

            var result = SaveLogic.ReconcileSelectedSkin("not-a-real-skin-id", skins);

            AssertString(result).IsEqual("default");
        }

        [TestCase]
        public void ReconcileSelectedSkin_NullOrEmptySelectedId_FallsBackToDefault()
        {
            var skins = SaveLogic.ReconcileSkins(new List<string>());

            AssertString(SaveLogic.ReconcileSelectedSkin(null, skins)).IsEqual("default");
            AssertString(SaveLogic.ReconcileSelectedSkin(string.Empty, skins)).IsEqual("default");
        }

        [TestCase]
        public void ReconcileSelectedSkin_NullSkinsList_FallsBackToDefault()
        {
            AssertString(SaveLogic.ReconcileSelectedSkin("banana", null)).IsEqual("default");
        }

        [TestCase]
        public void ReconcileSelectedSkin_DefaultSelected_AlwaysPassesThrough()
        {
            var skins = SaveLogic.ReconcileSkins(new List<string>());

            AssertString(SaveLogic.ReconcileSelectedSkin("default", skins)).IsEqual("default");
        }
    }
}
