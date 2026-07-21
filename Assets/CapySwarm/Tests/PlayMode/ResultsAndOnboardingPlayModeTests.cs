using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Services;
using CapySwarm.Types;
using CapySwarm.UI;

namespace CapySwarm.Tests
{
    public abstract class ResultsAndOnboardingPlayModeTestBase
    {
        protected const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        protected const int DeterminismSeed = 36036;
        protected const int MeasuredFixedSteps = 60;
        protected const float SnapshotFloatTolerance = 1e-4f;

        protected static T FindRequired<T>() where T : UnityEngine.Object
        {
            T instance = UnityEngine.Object.FindFirstObjectByType<T>();
            Assert.IsNotNull(instance, $"the loaded Game scene must contain {typeof(T).Name}.");
            return instance;
        }

        protected static void AssertFreshGateOwnsRound(GameController controller, TouchJoystick joystick)
        {
            Assert.IsNotNull(controller.OnboardingOverlay, "GameController must have onboarding wired.");
            Assert.IsTrue(controller.OnboardingOverlay.IsShown, "fresh-save onboarding must actually be visible.");
            Assert.IsTrue(controller.IsRoundStartGateActive,
                "only successful automatic presentation may own the round-start gate.");
            Assert.IsTrue(controller.IsPaused, "round-start guidance must freeze controller simulation.");
            Assert.AreEqual(0f, controller.Context.State.ElapsedTime, "round time must remain zero while gated.");
            AssertInitialBotsPresentAndHidden(controller);
            AssertInitialPickupsPresentAndHidden(controller);
            Assert.IsFalse(joystick.IsEligible, "gameplay input must remain ineligible while gated.");
        }

        /// <summary>The gated round is fully built: the initial enemies exist at their real count and
        /// keep their simulation state, and guidance suppresses only their renderers.</summary>
        protected static void AssertInitialBotsPresentAndHidden(GameController controller)
        {
            Assert.AreEqual(
                BotManager.GetInitialBotCountForState(controller.Context.State),
                controller.Context.BotManager.Count,
                "the gated round must build its normal initial enemy set.");
            foreach (HerdView bot in controller.Context.BotManager.Bots)
            {
                Assert.IsFalse(bot.Visible,
                    "guidance must hide every initial enemy until the player releases the round.");
            }
        }

        protected static void AssertInitialBotsVisible(GameController controller, string scenario)
        {
            Assert.AreEqual(
                BotManager.GetInitialBotCountForState(controller.Context.State),
                controller.Context.BotManager.Count,
                $"{scenario}: releasing the gate must not change the initial enemy count.");
            foreach (HerdView bot in controller.Context.BotManager.Bots)
                Assert.IsTrue(bot.Visible, $"{scenario}: every initial enemy must be revealed.");
        }

        /// <summary>The gated round already spawned its initial pickups (e.g. up to
        /// GameConstants.InitialFoodCount food) before the gate arms; guidance suppresses only their
        /// renderers, same as the bots above. Asserting a non-empty set first means a silently-empty
        /// pool can never make the visibility assertion below vacuously pass.</summary>
        protected static void AssertInitialPickupsPresentAndHidden(GameController controller)
        {
            Assert.Greater(controller.Context.Pickups.Active.Count, 0,
                "precondition: the gated round must have already spawned pickups to hide.");
            foreach (Pickup pickup in controller.Context.Pickups.Active)
            {
                Assert.IsFalse(pickup.Visible,
                    "guidance must hide every active pickup until the player releases the round.");
            }
        }

        protected static void AssertInitialPickupsVisible(GameController controller, string scenario)
        {
            Assert.Greater(controller.Context.Pickups.Active.Count, 0,
                $"{scenario}: precondition: the round must still have active pickups after release.");
            foreach (Pickup pickup in controller.Context.Pickups.Active)
                Assert.IsTrue(pickup.Visible, $"{scenario}: every active pickup must be revealed.");
        }

        /// <summary>Guards exactly-once release: the pickups gated behind guidance must still be the
        /// SAME identities at the SAME positions after dismissal, in the SAME order — nothing
        /// respawned or re-created.</summary>
        protected static void AssertPickupsUnchangedSince(PickupSnapshot[] before, GameController controller, string scenario)
        {
            PickupSnapshot[] after = controller.Context.Pickups.Active.Select(CapturePickup).ToArray();
            Assert.AreEqual(before.Length, after.Length,
                $"{scenario}: dismissal must not respawn or drop any pickup.");
            for (int i = 0; i < before.Length; i++)
            {
                Assert.AreEqual(before[i].AcquisitionId, after[i].AcquisitionId,
                    $"{scenario}: Pickups[{i}].AcquisitionId must be unchanged — dismissal must not respawn pickups.");
                AssertVector(before[i].Position, after[i].Position, $"{scenario}: Pickups[{i}].Position");
            }
        }

        protected static void AssertFailOpenRound(
            GameController controller,
            GlobalState globalState,
            string scenario)
        {
            Assert.IsFalse(globalState.State.HasSeenInGameOnboarding, $"{scenario}: failed presentation must not mark seen.");
            Assert.IsFalse(controller.IsRoundStartGateActive, $"{scenario}: failed presentation must not claim ownership.");
            Assert.IsFalse(controller.OnboardingOverlay.IsShown, $"{scenario}: failed presentation must remain hidden.");
            Assert.IsFalse(controller.IsPaused, $"{scenario}: gameplay must start unpaused.");
            Assert.AreEqual(BotManager.GetInitialBotCountForState(controller.Context.State), controller.Context.BotManager.Count,
                $"{scenario}: the normal initial enemy set must spawn synchronously.");
        }

        protected static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} must exist for this lifecycle test.");
            return (T)field.GetValue(target);
        }

        protected static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} must exist for this presentation test.");
            field.SetValue(target, value);
        }

        protected static void InvokePrivateMethod(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, $"{target.GetType().Name}.{methodName} must exist for this lifecycle test.");
            method.Invoke(target, null);
        }

        protected static RoundGateSnapshot CaptureRoundGateSnapshot(GameController controller)
        {
            GameContext context = controller.Context;
            RoundState state = context.State;
            return new RoundGateSnapshot
            {
                ArenaId = state.ArenaId,
                Mode = state.Mode,
                ElapsedTime = state.ElapsedTime,
                RoundDuration = state.RoundDuration,
                IsGameOver = state.IsGameOver,
                FinalScore = state.FinalScore,
                MaxHerdSize = state.MaxHerdSize,
                BotsDefeated = state.BotsDefeated,
                CoinPickupsCollected = state.CoinPickupsCollected,
                CoinsCollected = state.CoinsCollected,
                LivesRemaining = state.LivesRemaining,
                PressureLevel = state.PressureLevel,
                LastPressureRampTime = state.LastPressureRampTime,
                EnergySpawnRateLevel = state.EnergySpawnRateLevel,
                LastEnergySpawnRateRampTime = state.LastEnergySpawnRateRampTime,
                LastEnergySpawnTime = state.LastEnergySpawnTime,
                LastBotSpawnTime = state.LastBotSpawnTime,
                LastSpeedIncreaseTime = state.LastSpeedIncreaseTime,
                CurrentSpeedMultiplier = state.CurrentSpeedMultiplier,
                HasActiveShield = state.HasActiveShield,
                ShieldExpiresAt = state.ShieldExpiresAt,
                LastObstacleHitTime = state.LastObstacleHitTime,
                LastBotBattleTime = state.LastBotBattleTime,
                NextAbilityScoreThreshold = state.NextAbilityScoreThreshold,
                AbilitiesChosen = state.AbilitiesChosen,
                AbilityTiers = state.AbilityTiers
                    .OrderBy(pair => pair.Key)
                    .Select(pair => new AbilityTierSnapshot(pair.Key, pair.Value))
                    .ToArray(),
                Player = CaptureHerd(context.PlayerHerd),
                Bots = context.BotManager.Bots
                    .OrderBy(bot => bot.State.HerdId)
                    .Select(CaptureBot)
                    .ToArray(),
                Pickups = context.Pickups.Active
                    .OrderBy(pickup => pickup.AcquisitionId)
                    .Select(CapturePickup)
                    .ToArray(),
            };
        }

        protected static HerdSnapshot CaptureHerd(HerdView herd)
        {
            return new HerdSnapshot(
                herd.State.HerdId,
                herd.LeaderPosition,
                herd.TargetDirection,
                herd.TotalSize,
                herd.EffectiveMoveSpeedPx);
        }

        protected static BotSnapshot CaptureBot(HerdView bot)
        {
            return new BotSnapshot(
                bot.State.HerdId,
                bot.EnemyType,
                bot.Visible,
                bot.LeaderPosition,
                bot.TargetDirection,
                bot.TotalSize,
                bot.EffectiveMoveSpeedPx,
                bot.IsSpawnProtected);
        }

        protected static PickupSnapshot CapturePickup(Pickup pickup)
        {
            return new PickupSnapshot(
                pickup.AcquisitionId,
                pickup.Type,
                pickup.Source,
                pickup.Visible,
                pickup.PositionPx,
                pickup.AgeSeconds);
        }

        protected static void AssertRoundGateSnapshotsEqual(RoundGateSnapshot expected, RoundGateSnapshot actual)
        {
            Assert.AreEqual(expected.ArenaId, actual.ArenaId, "RoundState.ArenaId");
            Assert.AreEqual(expected.Mode, actual.Mode, "RoundState.Mode");
            AssertFloat(expected.ElapsedTime, actual.ElapsedTime, "RoundState.ElapsedTime");
            AssertFloat(expected.RoundDuration, actual.RoundDuration, "RoundState.RoundDuration");
            Assert.AreEqual(expected.IsGameOver, actual.IsGameOver, "RoundState.IsGameOver");
            Assert.AreEqual(expected.FinalScore, actual.FinalScore, "RoundState.FinalScore");
            Assert.AreEqual(expected.MaxHerdSize, actual.MaxHerdSize, "RoundState.MaxHerdSize");
            Assert.AreEqual(expected.BotsDefeated, actual.BotsDefeated, "RoundState.BotsDefeated");
            Assert.AreEqual(expected.CoinPickupsCollected, actual.CoinPickupsCollected, "RoundState.CoinPickupsCollected");
            Assert.AreEqual(expected.CoinsCollected, actual.CoinsCollected, "RoundState.CoinsCollected");
            Assert.AreEqual(expected.LivesRemaining, actual.LivesRemaining, "RoundState.LivesRemaining");
            Assert.AreEqual(expected.PressureLevel, actual.PressureLevel, "RoundState.PressureLevel");
            AssertFloat(expected.LastPressureRampTime, actual.LastPressureRampTime, "RoundState.LastPressureRampTime");
            Assert.AreEqual(expected.EnergySpawnRateLevel, actual.EnergySpawnRateLevel, "RoundState.EnergySpawnRateLevel");
            AssertFloat(expected.LastEnergySpawnRateRampTime, actual.LastEnergySpawnRateRampTime,
                "RoundState.LastEnergySpawnRateRampTime");
            AssertFloat(expected.LastEnergySpawnTime, actual.LastEnergySpawnTime, "RoundState.LastEnergySpawnTime");
            AssertFloat(expected.LastBotSpawnTime, actual.LastBotSpawnTime, "RoundState.LastBotSpawnTime");
            AssertFloat(expected.LastSpeedIncreaseTime, actual.LastSpeedIncreaseTime, "RoundState.LastSpeedIncreaseTime");
            AssertFloat(expected.CurrentSpeedMultiplier, actual.CurrentSpeedMultiplier, "RoundState.CurrentSpeedMultiplier");
            Assert.AreEqual(expected.HasActiveShield, actual.HasActiveShield, "RoundState.HasActiveShield");
            AssertFloat(expected.ShieldExpiresAt, actual.ShieldExpiresAt, "RoundState.ShieldExpiresAt");
            AssertFloat(expected.LastObstacleHitTime, actual.LastObstacleHitTime, "RoundState.LastObstacleHitTime");
            AssertFloat(expected.LastBotBattleTime, actual.LastBotBattleTime, "RoundState.LastBotBattleTime");
            Assert.AreEqual(expected.NextAbilityScoreThreshold, actual.NextAbilityScoreThreshold,
                "RoundState.NextAbilityScoreThreshold");
            Assert.AreEqual(expected.AbilitiesChosen, actual.AbilitiesChosen, "RoundState.AbilitiesChosen");

            Assert.AreEqual(expected.AbilityTiers.Length, actual.AbilityTiers.Length, "AbilityTiers.Count");
            for (int i = 0; i < expected.AbilityTiers.Length; i++)
            {
                Assert.AreEqual(expected.AbilityTiers[i].AbilityId, actual.AbilityTiers[i].AbilityId,
                    $"AbilityTiers[{i}].AbilityId");
                Assert.AreEqual(expected.AbilityTiers[i].Tier, actual.AbilityTiers[i].Tier,
                    $"AbilityTiers[{i}].Tier");
            }

            AssertHerdSnapshotsEqual(expected.Player, actual.Player, "Player");

            Assert.AreEqual(expected.Bots.Length, actual.Bots.Length, "Bots.Count");
            for (int i = 0; i < expected.Bots.Length; i++)
            {
                BotSnapshot expectedBot = expected.Bots[i];
                BotSnapshot actualBot = actual.Bots[i];
                string path = $"Bots[{i}]";
                Assert.AreEqual(expectedBot.HerdId, actualBot.HerdId, path + ".HerdId");
                Assert.AreEqual(expectedBot.EnemyType, actualBot.EnemyType, path + ".EnemyType");
                Assert.AreEqual(expectedBot.Visible, actualBot.Visible, path + ".Visible");
                AssertVector(expectedBot.LeaderPosition, actualBot.LeaderPosition, path + ".LeaderPosition");
                AssertVector(expectedBot.TargetDirection, actualBot.TargetDirection, path + ".TargetDirection");
                Assert.AreEqual(expectedBot.TotalSize, actualBot.TotalSize, path + ".TotalSize");
                AssertFloat(expectedBot.EffectiveMoveSpeedPx, actualBot.EffectiveMoveSpeedPx,
                    path + ".EffectiveMoveSpeedPx");
                Assert.AreEqual(expectedBot.IsSpawnProtected, actualBot.IsSpawnProtected,
                    path + ".IsSpawnProtected");
            }

            Assert.AreEqual(expected.Pickups.Length, actual.Pickups.Length, "Pickups.Count");
            for (int i = 0; i < expected.Pickups.Length; i++)
            {
                PickupSnapshot expectedPickup = expected.Pickups[i];
                PickupSnapshot actualPickup = actual.Pickups[i];
                string path = $"Pickups[{i}]";
                Assert.AreEqual(expectedPickup.AcquisitionId, actualPickup.AcquisitionId, path + ".AcquisitionId");
                Assert.AreEqual(expectedPickup.Type, actualPickup.Type, path + ".Type");
                Assert.AreEqual(expectedPickup.Source, actualPickup.Source, path + ".Source");
                Assert.AreEqual(expectedPickup.Visible, actualPickup.Visible, path + ".Visible");
                AssertVector(expectedPickup.Position, actualPickup.Position, path + ".Position");
                AssertFloat(expectedPickup.Age, actualPickup.Age, path + ".Age");
            }
        }

        protected static void AssertHerdSnapshotsEqual(HerdSnapshot expected, HerdSnapshot actual, string path)
        {
            Assert.AreEqual(expected.HerdId, actual.HerdId, path + ".HerdId");
            AssertVector(expected.LeaderPosition, actual.LeaderPosition, path + ".LeaderPosition");
            AssertVector(expected.TargetDirection, actual.TargetDirection, path + ".TargetDirection");
            Assert.AreEqual(expected.TotalSize, actual.TotalSize, path + ".TotalSize");
            AssertFloat(expected.EffectiveMoveSpeedPx, actual.EffectiveMoveSpeedPx,
                path + ".EffectiveMoveSpeedPx");
        }

        protected static void AssertVector(Vector2 expected, Vector2 actual, string path)
        {
            AssertFloat(expected.x, actual.x, path + ".x");
            AssertFloat(expected.y, actual.y, path + ".y");
        }

        protected static void AssertFloat(float expected, float actual, string path)
        {
            if (float.IsInfinity(expected) || float.IsNaN(expected))
            {
                Assert.AreEqual(expected, actual, path);
                return;
            }

            Assert.That(actual, Is.EqualTo(expected).Within(SnapshotFloatTolerance), path);
        }

        protected sealed class RoundGateSnapshot
        {
            public ArenaId ArenaId;
            public GameMode Mode;
            public float ElapsedTime;
            public float RoundDuration;
            public bool IsGameOver;
            public int? FinalScore;
            public int MaxHerdSize;
            public int BotsDefeated;
            public int CoinPickupsCollected;
            public int CoinsCollected;
            public int LivesRemaining;
            public int PressureLevel;
            public float LastPressureRampTime;
            public int EnergySpawnRateLevel;
            public float LastEnergySpawnRateRampTime;
            public float LastEnergySpawnTime;
            public float LastBotSpawnTime;
            public float LastSpeedIncreaseTime;
            public float CurrentSpeedMultiplier;
            public bool HasActiveShield;
            public float ShieldExpiresAt;
            public float LastObstacleHitTime;
            public float LastBotBattleTime;
            public int NextAbilityScoreThreshold;
            public int AbilitiesChosen;
            public AbilityTierSnapshot[] AbilityTiers = Array.Empty<AbilityTierSnapshot>();
            public HerdSnapshot Player;
            public BotSnapshot[] Bots = Array.Empty<BotSnapshot>();
            public PickupSnapshot[] Pickups = Array.Empty<PickupSnapshot>();
        }

        protected sealed class AbilityTierSnapshot
        {
            public readonly AbilityId AbilityId;
            public readonly int Tier;

            public AbilityTierSnapshot(AbilityId abilityId, int tier)
            {
                AbilityId = abilityId;
                Tier = tier;
            }
        }

        protected sealed class HerdSnapshot
        {
            public readonly int HerdId;
            public readonly Vector2 LeaderPosition;
            public readonly Vector2 TargetDirection;
            public readonly int TotalSize;
            public readonly float EffectiveMoveSpeedPx;

            public HerdSnapshot(
                int herdId,
                Vector2 leaderPosition,
                Vector2 targetDirection,
                int totalSize,
                float effectiveMoveSpeedPx)
            {
                HerdId = herdId;
                LeaderPosition = leaderPosition;
                TargetDirection = targetDirection;
                TotalSize = totalSize;
                EffectiveMoveSpeedPx = effectiveMoveSpeedPx;
            }
        }

        protected sealed class BotSnapshot
        {
            public readonly int HerdId;
            public readonly EnemyType? EnemyType;
            public readonly bool Visible;
            public readonly Vector2 LeaderPosition;
            public readonly Vector2 TargetDirection;
            public readonly int TotalSize;
            public readonly float EffectiveMoveSpeedPx;
            public readonly bool IsSpawnProtected;

            public BotSnapshot(
                int herdId,
                EnemyType? enemyType,
                bool visible,
                Vector2 leaderPosition,
                Vector2 targetDirection,
                int totalSize,
                float effectiveMoveSpeedPx,
                bool isSpawnProtected)
            {
                HerdId = herdId;
                EnemyType = enemyType;
                Visible = visible;
                LeaderPosition = leaderPosition;
                TargetDirection = targetDirection;
                TotalSize = totalSize;
                EffectiveMoveSpeedPx = effectiveMoveSpeedPx;
                IsSpawnProtected = isSpawnProtected;
            }
        }

        protected sealed class PickupSnapshot
        {
            public readonly int AcquisitionId;
            public readonly PickupType Type;
            public readonly PickupSource Source;
            public readonly bool Visible;
            public readonly Vector2 Position;
            public readonly float Age;

            public PickupSnapshot(
                int acquisitionId,
                PickupType type,
                PickupSource source,
                bool visible,
                Vector2 position,
                float age)
            {
                AcquisitionId = acquisitionId;
                Type = type;
                Source = source;
                Visible = visible;
                Position = position;
                Age = age;
            }
        }
    }

    [TestFixture]
    public sealed class ResultsAndOnboardingPlayModeTests : ResultsAndOnboardingPlayModeTestBase
    {
        private string _tempDir;
        private GameObject _globalStateGO;

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            Time.timeScale = 1f;
            GameplayHarnessSupport.ResetHarnessStatics();
            GlobalState.ResetForTests();
            _tempDir = Path.Combine(Path.GetTempPath(), "capy_results_onboarding_playmode_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            Time.timeScale = 1f;

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid())
                yield return SceneManager.UnloadSceneAsync(scene);

            if (GlobalState.Instance != null)
                UnityEngine.Object.Destroy(GlobalState.Instance.gameObject);
            else if (_globalStateGO != null)
                UnityEngine.Object.Destroy(_globalStateGO);
            yield return null;
            _globalStateGO = null;
            GlobalState.ResetForTests();

            SavePathProvider.ResetForTests();
            GameplayHarnessSupport.ResetHarnessStatics();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private static IEnumerator LoadGameScene()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ResultsOverlay_SyntheticSummary_PopulatesDisplay()
        {
            GlobalState globalState = CreateGlobalState(
                hasSeenOnboarding: true,
                objectName: "ResultsProjection_GlobalState");
            globalState.State.BestScore = 2900;

            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null; // let GameController.Start() -> StartRound run

            var overlay = UnityEngine.Object.FindFirstObjectByType<ResultsOverlay>();
            Assert.IsNotNull(overlay, "the loaded Game scene must contain a ResultsOverlay.");

            GameObject topScoresRoot =
                GetPrivateField<GameObject>(overlay, "_topScoresRoot");
            Image topScoresFrame = topScoresRoot.GetComponent<Image>();
            LayoutElement topScoresLayout = topScoresRoot.GetComponent<LayoutElement>();
            TextMeshProUGUI topScoresHeading =
                GetPrivateField<TextMeshProUGUI>(overlay, "_topScoresHeading");
            ResultsTopScoreRowView[] topScoreRows =
                GetPrivateField<ResultsTopScoreRowView[]>(overlay, "_topScoreRows");
            Assert.IsNotNull(topScoresFrame);
            Assert.IsNotNull(topScoresLayout);
            float authoredTopScoresMinHeight = topScoresLayout.minHeight;
            float authoredTopScoresPreferredHeight = topScoresLayout.preferredHeight;
            Assert.Greater(authoredTopScoresMinHeight, 0f);
            Assert.Greater(authoredTopScoresPreferredHeight, 0f);

            GameObject unlocksRoot =
                GetPrivateField<GameObject>(overlay, "_unlocksRoot");
            Image unlocksFrame = unlocksRoot.GetComponent<Image>();
            LayoutElement unlocksLayout = unlocksRoot.GetComponent<LayoutElement>();
            TextMeshProUGUI unlocksText =
                GetPrivateField<TextMeshProUGUI>(overlay, "_unlocksText");
            Assert.IsNotNull(unlocksFrame);
            Assert.IsNotNull(unlocksLayout);
            float authoredUnlocksMinHeight = unlocksLayout.minHeight;
            float authoredUnlocksPreferredHeight = unlocksLayout.preferredHeight;
            Assert.Greater(authoredUnlocksMinHeight, 0f);
            Assert.Greater(authoredUnlocksPreferredHeight, 0f);

            var state = new RoundState
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                FinalScore = 980,
                MaxHerdSize = 7,
                BotsDefeated = 4,
                CoinsCollected = 30,
            };
            var summary = new RoundResultSummary
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                FinalScore = 980,
                IsNewArenaBest = true,
                IsTop3 = true,
                IsNewGlobalBest = true,
                UpdatedTopScores = new List<int> { 1240, 980, 610 },
            };

            // Test-only entry point (mirrors the GlobalState.ResetForTests convention) — drives the
            // same handler a real RoundEnded event invokes, so this test can populate the overlay
            // from a synthetic summary without scripting real gameplay down to a specific
            // badge/score condition.
            overlay.ApplyRoundResultsForTests(state, summary);
            yield return null; // let Update() tick the count-up at least once

            Assert.IsTrue(overlay.IsShown, "the results panel should be shown after a round-ended signal.");
            Assert.AreEqual("+30 coins", overlay.CoinsTextValue);
            Assert.AreEqual("Max Herd: 7", overlay.MaxHerdTextValue);
            Assert.AreEqual("Bots Defeated: 4", overlay.BotsDefeatedTextValue);
            Assert.AreEqual("NEW PERSONAL BEST!", overlay.BadgeCalloutTextValue);

            RankBadge rankBadge = GetPrivateField<RankBadge>(overlay, "_rankBadge");
            Assert.IsTrue(rankBadge.gameObject.activeSelf);
            Assert.AreEqual(
                "IX",
                GetPrivateField<TextMeshProUGUI>(rankBadge, "_tierNumeral").text);
            Assert.AreEqual(
                "MYTHIC CAPY",
                GetPrivateField<TextMeshProUGUI>(rankBadge, "_rankName").text);
            Assert.AreEqual(
                0.5f,
                GetPrivateField<Image>(rankBadge, "_progressFill").fillAmount,
                0.0001f);

            Assert.IsTrue(
                topScoresRoot.activeSelf,
                "a populated top-scores card must remain an active layout child.");
            Assert.IsTrue(topScoresFrame.enabled, "a populated top-scores card must show its frame.");
            Assert.AreEqual(
                authoredTopScoresMinHeight,
                topScoresLayout.minHeight,
                0.001f);
            Assert.AreEqual(
                authoredTopScoresPreferredHeight,
                topScoresLayout.preferredHeight,
                0.001f);
            Assert.IsTrue(topScoresHeading.gameObject.activeSelf);
            Assert.AreEqual(
                "BATTLE TOP SCORES",
                topScoresHeading.text);
            Assert.AreEqual(3, topScoreRows.Length);
            int[] expectedScores = { 1240, 980, 610 };
            for (int index = 0; index < topScoreRows.Length; index++)
            {
                ResultsTopScoreRowView row = topScoreRows[index];
                Assert.IsTrue(row.Root.activeSelf, $"score row {index + 1} must be visible.");
                Assert.AreEqual($"#{index + 1}", row.PositionText.text);
                Assert.AreEqual(expectedScores[index].ToString(), row.ScoreText.text);
                Assert.AreEqual("THIS RUN", row.FinishedMarkerText.text);
                Assert.AreEqual(
                    index == 1,
                    row.FinishedMarkerText.gameObject.activeSelf,
                    "only the finished middle score may show the row marker.");
            }

            Assert.IsTrue(
                unlocksRoot.activeSelf,
                "an empty unlocks card must remain an active layout child for first-pass measurement.");
            Assert.IsFalse(unlocksFrame.enabled, "an empty unlocks card must not render its frame.");
            Assert.AreEqual(0f, unlocksLayout.minHeight, 0.001f);
            Assert.AreEqual(0f, unlocksLayout.preferredHeight, 0.001f);
            Assert.IsFalse(unlocksText.gameObject.activeSelf);

            summary.NewlyUnlockedEndlessArenas.Add(ArenaId.Ohio);
            overlay.ApplyRoundResultsForTests(state, summary);
            Assert.IsTrue(
                unlocksRoot.activeSelf,
                "a populated unlocks card must remain an active layout child.");
            Assert.IsTrue(unlocksFrame.enabled, "a populated unlocks card must restore its frame.");
            Assert.AreEqual(
                authoredUnlocksMinHeight,
                unlocksLayout.minHeight,
                0.001f);
            Assert.AreEqual(
                authoredUnlocksPreferredHeight,
                unlocksLayout.preferredHeight,
                0.001f);
            Assert.IsTrue(unlocksText.gameObject.activeSelf);
            Assert.AreEqual("Unlocked (Battle): Ohio Streets", unlocksText.text);

            summary.NewlyUnlockedEndlessArenas.Clear();
            overlay.ApplyRoundResultsForTests(state, summary);
            Assert.IsTrue(
                unlocksRoot.activeSelf,
                "clearing unlocks must collapse the card without removing its active layout root.");
            Assert.IsFalse(unlocksFrame.enabled, "clearing unlocks must hide the card frame.");
            Assert.AreEqual(0f, unlocksLayout.minHeight, 0.001f);
            Assert.AreEqual(0f, unlocksLayout.preferredHeight, 0.001f);
            Assert.IsFalse(unlocksText.gameObject.activeSelf);

            state.CoinsCollected = 0;
            summary.UpdatedTopScores.Clear();
            overlay.ApplyRoundResultsForTests(state, summary);
            yield return null;

            Assert.IsTrue(
                topScoresRoot.activeSelf,
                "zero scores must collapse TopScoresCard without removing its active layout root.");
            Assert.IsFalse(topScoresFrame.enabled, "zero scores must hide the top-scores frame.");
            Assert.AreEqual(0f, topScoresLayout.minHeight, 0.001f);
            Assert.AreEqual(0f, topScoresLayout.preferredHeight, 0.001f);
            Assert.IsFalse(
                topScoresHeading.gameObject.activeSelf,
                "zero scores must hide the top-scores heading.");
            foreach (ResultsTopScoreRowView row in topScoreRows)
            {
                Assert.IsFalse(row.Root.activeSelf, "zero scores must hide every authored score row.");
                Assert.IsFalse(
                    row.FinishedMarkerText.gameObject.activeSelf,
                    "zero scores must hide every finished-run marker.");
            }

            Transform missionsContainer =
                GetPrivateField<Transform>(overlay, "_missionsContainer");
            Transform achievementsContainer =
                GetPrivateField<Transform>(overlay, "_achievementsContainer");
            Assert.AreEqual(1, missionsContainer.childCount);
            Assert.AreEqual(
                "No missions completed",
                missionsContainer.GetComponentInChildren<TextMeshProUGUI>(true).text);
            Assert.AreEqual(1, achievementsContainer.childCount);
            Assert.AreEqual(
                "No achievements earned",
                achievementsContainer.GetComponentInChildren<TextMeshProUGUI>(true).text);

            TextMeshProUGUI nextGoalText =
                GetPrivateField<TextMeshProUGUI>(overlay, "_nextGoalText");
            Assert.IsTrue(
                nextGoalText.gameObject.activeSelf,
                "the arena next-goal row must remain active when both optional cards collapse.");

            Button[] resultsActions =
            {
                GetPrivateField<Button>(overlay, "_playAgainButton"),
                GetPrivateField<Button>(overlay, "_changeArenaButton"),
                GetPrivateField<Button>(overlay, "_homeButton"),
                GetPrivateField<Button>(overlay, "_shopButton"),
            };
            foreach (Button actionButton in resultsActions)
            {
                Assert.IsTrue(
                    actionButton.gameObject.activeInHierarchy,
                    $"{actionButton.name} must remain active after both optional cards collapse.");
            }

            CappedScrollPanel cappedPanel =
                overlay.GetComponentInChildren<CappedScrollPanel>(true);
            Assert.IsNotNull(cappedPanel);
            RectTransform scrollContent =
                GetPrivateField<RectTransform>(cappedPanel, "_scrollContent");
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContent);
            RectTransform lowestAction = (RectTransform)resultsActions[^1].transform;
            Bounds contentBounds =
                CappedScrollPanel.CalculateOwnRectBounds(scrollContent, scrollContent);
            Bounds lowestActionBounds =
                CappedScrollPanel.CalculateOwnRectBounds(scrollContent, lowestAction);
            Assert.LessOrEqual(
                lowestActionBounds.max.y,
                contentBounds.max.y + 0.5f,
                "ShopButton's top edge must remain inside the measured Results scroll content.");
            Assert.GreaterOrEqual(
                lowestActionBounds.min.y,
                contentBounds.min.y - 0.5f,
                "ShopButton's bottom edge must remain inside the measured Results scroll content.");

            // The count-up is the flagship of the Results screen and had zero
            // coverage of ever actually reaching the final score. Wait past the 1s unscaled count-up
            // duration (real time, since WaitForSecondsRealtime tracks unscaled time same as Update's
            // Time.unscaledDeltaTime) and assert it lands on the exact final value.
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.AreEqual("Score: 980", overlay.ScoreTextValue, "the count-up must reach the exact final score.");

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator RealRoundEnd_FiresGameControllerRoundEndedEvent_PopulatesResultsOverlay()
        {
            // Drives a round to end through the REAL GameController.RoundEnded
            // wiring (RoundFlowOrchestrator.CheckGameConditions -> EndRound -> RoundEnded), not the
            // ApplyRoundResultsForTests test hook - proves the scene's ResultsOverlay._controller
            // reference is genuinely wired, so an unwired controller can't ship green.
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null; // let GameController.Start() -> StartRound run

            var controller = UnityEngine.Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(controller, "the loaded Game scene must contain a GameController.");
            var overlay = UnityEngine.Object.FindFirstObjectByType<ResultsOverlay>();
            Assert.IsNotNull(overlay, "the loaded Game scene must contain a ResultsOverlay.");

            Assert.IsFalse(overlay.IsShown, "precondition: the results panel should not be visible before the round ends.");
            Assert.AreEqual(GameMode.Endless, controller.Context.State.Mode,
                "precondition: Battle (Endless) mode ends on out-of-lives (CheckGameConditions).");

            // No GlobalState exists in this test (deliberately, to isolate the RoundEnded wiring
            // itself) - RoundFlowOrchestrator.EndRound correctly logs a warning for that case,
            // plus its own unconditional "Game Over" info log
            // (score varies with this test's real gameplay values, so match by pattern) -
            // whitelist both rather than let them fail the test.
            LogAssert.Expect(LogType.Warning, "[RoundFlow] No GlobalState — round results not persisted");
            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(@"^\[RoundFlow\] Game Over"));

            controller.Context.State.LivesRemaining = 0;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(controller.Context.State.IsGameOver,
                "the round should have ended - CheckGameConditions detects LivesRemaining <= 0 in Endless mode every FixedUpdate.");
            Assert.IsTrue(overlay.IsShown,
                "the results panel must be shown once the REAL RoundEnded event fires through GameController's scene wiring.");

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_GatedRoundRejectsDemoLabMutationsUntilDismissed()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => string.Empty);
            Assert.IsFalse(DemoMode.IsEnabled(), "precondition: onboarding regression must run outside demo mode.");

            GlobalState globalState = CreateGlobalState(
                hasSeenOnboarding: false,
                objectName: "GatedDemoLab_GlobalState");
            globalState.SelectedArenaId = ArenaId.SpriteShowcase;
            globalState.SelectedMode = GameMode.Endless;

            yield return LoadGameScene();

            GameController controller = FindRequired<GameController>();
            TouchJoystick joystick = FindRequired<TouchJoystick>();
            Assert.AreEqual(ArenaId.SpriteShowcase, controller.Context.State.ArenaId,
                "precondition: the real scene must start the selected zero-bot dev arena.");
            Assert.AreEqual(GameMode.Endless, controller.Context.State.Mode,
                "precondition: DemoLab mutations are available only in Endless rounds.");
            Assert.IsFalse(controller.Context.DemoModeEnabled,
                "precondition: the loaded round must preserve the explicit non-demo argument provider.");
            AssertFreshGateOwnsRound(controller, joystick);

            Assert.IsFalse(controller.RequestDemoAbilityOffer(),
                "the round-start gate must reject a dev ability offer.");
            Assert.IsFalse(controller.RequestDemoSpawnAllEnemies(),
                "the round-start gate must reject dev enemy spawning.");
            Assert.IsFalse(controller.Abilities.IsChoosingAbility,
                "a rejected offer must not create ability-choice ownership.");
            Assert.IsFalse(controller.AbilityOverlay.IsVisible,
                "a rejected offer must not show the ability overlay behind onboarding.");
            Assert.AreEqual(0, controller.Context.BotManager.Count,
                "a rejected spawn request must add no enemies to this zero-enemy showcase arena.");
            Assert.IsTrue(controller.IsRoundStartGateActive,
                "rejected DemoLab mutations must leave onboarding gate ownership intact.");
            Assert.IsTrue(controller.IsPaused,
                "rejected DemoLab mutations must leave the round frozen for onboarding.");

            controller.OnboardingOverlay.Dismiss();
            Assert.IsFalse(controller.IsRoundStartGateActive,
                "dismissing onboarding must release round-start gate ownership.");
            Assert.IsFalse(controller.IsPaused,
                "the zero-bot SpriteShowcase round must resume after onboarding dismissal.");

            Assert.IsTrue(controller.RequestDemoAbilityOffer(),
                "the same dev ability offer must succeed after onboarding releases the round.");
            Assert.IsTrue(controller.Abilities.IsChoosingAbility,
                "a successful offer must transfer pause ownership to the ability choice.");
            Assert.IsTrue(controller.AbilityOverlay.IsVisible,
                "a successful offer must show the ability overlay.");
            Assert.IsTrue(controller.IsPaused,
                "the controller must remain paused while the ability choice owns the screen.");

            AbilityId picked = controller.Abilities.CurrentChoices[0];
            controller.PickAbility(picked);
            Assert.IsFalse(controller.Abilities.IsChoosingAbility,
                "resolving the test choice must release ability ownership before teardown.");
            Assert.IsFalse(controller.AbilityOverlay.IsVisible,
                "resolving the test choice must hide the ability overlay before teardown.");
            Assert.IsFalse(controller.IsPaused,
                "resolving the test choice must resume the round before teardown.");

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_RoundEndWhileGated_LeavesGuidanceUnseenAndShowsResults()
        {
            CreateGlobalState(hasSeenOnboarding: false, objectName: "RoundEndGate_GlobalState");
            yield return LoadGameScene();

            GameController controller = FindRequired<GameController>();
            ResultsOverlay results = FindRequired<ResultsOverlay>();
            AssertFreshGateOwnsRound(controller, FindRequired<TouchJoystick>());
            RoundFlowOrchestrator roundFlow = GetPrivateField<RoundFlowOrchestrator>(controller, "_roundFlow");

            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(@"^\[RoundFlow\] Game Over"));
            roundFlow.EndRound(controller.Context);

            Assert.IsTrue(controller.Context.State.IsGameOver, "the real round-flow collaborator must end the round.");
            Assert.IsFalse(controller.IsRoundStartGateActive, "round end must cancel onboarding ownership.");
            Assert.IsFalse(controller.OnboardingOverlay.IsShown, "round end must hide onboarding guidance.");
            Assert.IsFalse(controller.IsPaused, "ordinary round-end cancellation must release global pause.");
            Assert.IsFalse(GlobalState.Instance.State.HasSeenInGameOnboarding,
                "a round that ended before guidance was dismissed must not consume it.");
            AssertInitialBotsPresentAndHidden(controller);
            Assert.IsTrue(results.IsShown, "Results must remain able to own the screen after gate cancellation.");

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_ControllerDestruction_ReleasesGlobalPauseWithoutRearmingJoystick()
        {
            CreateGlobalState(hasSeenOnboarding: false, objectName: "DestructionGate_GlobalState");
            yield return LoadGameScene();

            GameController controller = FindRequired<GameController>();
            TouchJoystick joystick = FindRequired<TouchJoystick>();
            AssertFreshGateOwnsRound(controller, joystick);
            Assert.IsFalse(joystick.IsEligible, "precondition: the gated joystick is ineligible.");

            controller.enabled = false;
            InvokePrivateMethod(controller, "OnDestroy");

            Assert.IsFalse(controller.IsRoundStartGateActive, "destruction must clear gate ownership.");
            Assert.IsFalse(controller.OnboardingOverlay.IsShown, "destruction must hide guidance.");
            Assert.IsFalse(controller.IsPaused, "destruction must clear the controller pause flag.");
            Assert.AreEqual(1f, Time.timeScale, "destruction must normalize the process-global time scale.");
            Assert.IsFalse(joystick.IsEligible,
                "destruction release must not invoke the live-round resume path or re-arm child input.");

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            Assert.IsTrue(scene.IsValid(), "precondition: scene objects remain observable before unload.");
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_SameSeedDifferentDismissalWallTimes_ProducesEquivalentPostReleaseState()
        {
            RoundGateSnapshot shortDelaySnapshot = null;
            RoundGateSnapshot longDelaySnapshot = null;

            yield return RunSeededGateSubrun("short", 0.10f, snapshot => shortDelaySnapshot = snapshot);
            yield return RunSeededGateSubrun("long", 0.75f, snapshot => longDelaySnapshot = snapshot);

            Assert.IsNotNull(shortDelaySnapshot, "the short-delay seeded subrun must produce a snapshot.");
            Assert.IsNotNull(longDelaySnapshot, "the long-delay seeded subrun must produce a snapshot.");
            AssertRoundGateSnapshotsEqual(shortDelaySnapshot, longDelaySnapshot);

            LogAssert.NoUnexpectedReceived();
        }

        private GlobalState CreateGlobalState(bool hasSeenOnboarding, string objectName)
        {
            Assert.IsNull(GlobalState.Instance, "each fixture run must begin without a live GlobalState singleton.");
            _globalStateGO = new GameObject(objectName);
            GlobalState globalState = _globalStateGO.AddComponent<GlobalState>();
            _ = globalState.State;
            globalState.State.HasSeenInGameOnboarding = hasSeenOnboarding;
            return globalState;
        }

        private IEnumerator RunSeededGateSubrun(
            string label,
            float preDismissDelaySeconds,
            Action<RoundGateSnapshot> capture)
        {
            GameplayHarnessSupport.ResetHarnessStatics();
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => string.Empty);
            DemoRng.Initialize(DeterminismSeed);
            Assert.IsFalse(DemoMode.IsEnabled(), "seeded onboarding comparison must remain a non-demo run.");

            string subrunSaveDir = Path.Combine(_tempDir, "seeded_" + label);
            Directory.CreateDirectory(subrunSaveDir);
            SavePathProvider.SetOverrideDirectoryForTests(subrunSaveDir);
            CreateGlobalState(
                hasSeenOnboarding: false,
                objectName: "SeededGate_" + label + "_GlobalState");

            TouchJoystick joystick = null;
            try
            {
                yield return LoadGameScene();
                GameController controller = FindRequired<GameController>();
                joystick = FindRequired<TouchJoystick>();
                AssertFreshGateOwnsRound(controller, joystick);

                yield return new WaitForSecondsRealtime(preDismissDelaySeconds);
                Assert.AreEqual(0f, controller.Context.State.ElapsedTime,
                    $"{label} delay must not advance deterministic round time before dismissal.");
                AssertInitialBotsPresentAndHidden(controller);

                joystick.SetPressedStateForTests(true, Vector2.zero);
                controller.OnboardingOverlay.Dismiss();
                for (int i = 0; i < MeasuredFixedSteps; i++)
                    yield return new WaitForFixedUpdate();

                Assert.That(
                    controller.Context.State.ElapsedTime,
                    Is.EqualTo(MeasuredFixedSteps * Time.fixedDeltaTime).Within(SnapshotFloatTolerance),
                    $"{label} subrun must execute exactly {MeasuredFixedSteps} post-dismissal fixed steps.");
                capture(CaptureRoundGateSnapshot(controller));
            }
            finally
            {
                if (joystick != null)
                    joystick.SetPressedStateForTests(false, Vector2.zero);
                Time.timeScale = 1f;
            }

            yield return UnloadGameSceneAndGlobalState();
        }

        private IEnumerator UnloadGameSceneAndGlobalState()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid())
                yield return SceneManager.UnloadSceneAsync(scene);

            if (GlobalState.Instance != null)
                UnityEngine.Object.Destroy(GlobalState.Instance.gameObject);
            else if (_globalStateGO != null)
                UnityEngine.Object.Destroy(_globalStateGO);
            yield return null;

            _globalStateGO = null;
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            DemoMode.ArgsProvider = null;
        }

    }

    [TestFixture]
    public sealed class InGameOnboardingSharedScenePlayModeTests : ResultsAndOnboardingPlayModeTestBase
    {
        private string _tempDir;
        private string _caseDir;
        private GameObject _globalStateGO;
        private GlobalState _globalState;
        private GameController _controller;
        private TouchJoystick _joystick;
        private PauseMenu _pauseMenu;
        private ResultsOverlay _results;
        private InGameOnboardingOverlay _onboarding;
        private GameObject _panelRoot;
        private Transform _panelParent;
        private int _panelSiblingIndex;
        private bool _panelWasActive;
        private bool _onboardingWasEnabled;

        [UnityOneTimeSetUp]
        public IEnumerator UnityOneTimeSetUp()
        {
            Time.timeScale = 1f;
            GameplayHarnessSupport.ResetHarnessStatics();
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(
                Path.GetTempPath(),
                "capy_results_onboarding_shared_playmode_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);

            _globalStateGO = new GameObject("SharedOnboarding_GlobalState");
            _globalState = _globalStateGO.AddComponent<GlobalState>();
            _ = _globalState.State;
            _globalState.SelectedArenaId = ArenaId.Mall;
            _globalState.SelectedMode = GameMode.Endless;
            _globalState.ShowSpriteShowcase = false;
            _globalState.State.HasSeenInGameOnboarding = true;

            AsyncOperation load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null;

            _controller = FindRequired<GameController>();
            _joystick = FindRequired<TouchJoystick>();
            _pauseMenu = FindRequired<PauseMenu>();
            _results = FindRequired<ResultsOverlay>();
            _onboarding = _controller.OnboardingOverlay;
            Assert.IsNotNull(_onboarding, "GameController must have onboarding wired.");
            Assert.AreEqual(ArenaId.Mall, _controller.Context.State.ArenaId,
                "shared fixture must bootstrap the default Mall arena.");
            Assert.AreEqual(GameMode.Endless, _controller.Context.State.Mode,
                "shared fixture must bootstrap Endless mode.");
            Assert.IsFalse(_results.IsShown, "shared fixture must start with Results hidden.");
            Assert.IsFalse(_controller.Abilities.IsChoosingAbility,
                "shared fixture must start without an ability choice.");
            Assert.IsFalse(_controller.AbilityOverlay.IsVisible,
                "shared fixture must start without an ability overlay.");
            Assert.IsFalse(_pauseMenu.IsOpen, "shared fixture must start without the pause menu.");
            Assert.IsFalse(_controller.IsRoundStartGateActive,
                "seen onboarding must not own the initial shared round.");
            Assert.IsFalse(_controller.IsPaused, "seen onboarding must not pause the initial shared round.");
            Assert.AreEqual(1f, Time.timeScale, "shared fixture must start with normalized process time.");

            _panelRoot = GetPrivateField<GameObject>(_onboarding, "_panelRoot");
            Assert.IsNotNull(_panelRoot, "shared fixture must capture the onboarding panel root.");
            _panelParent = _panelRoot.transform.parent;
            _panelSiblingIndex = _panelRoot.transform.GetSiblingIndex();
            _panelWasActive = _panelRoot.activeSelf;
            _onboardingWasEnabled = _onboarding.enabled;
        }

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            Time.timeScale = 1f;
            GameplayHarnessSupport.ResetHarnessStaticsPreservingLiveHerdIds();

            _caseDir = Path.Combine(_tempDir, "case_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_caseDir);
            SavePathProvider.SetOverrideDirectoryForTests(_caseDir);

            SetPrivateField(_globalState, "_state", new GamePersistentState());
            _globalState.SelectedArenaId = ArenaId.Mall;
            _globalState.SelectedMode = GameMode.Endless;
            _globalState.ShowSpriteShowcase = false;

            Assert.IsNotNull(_controller, "shared fixture controller must remain alive.");
            Assert.IsTrue(SceneManager.GetSceneByPath(ScenePath).isLoaded,
                "shared fixture Game scene must remain loaded.");
            Assert.AreEqual(ArenaId.Mall, _controller.Context.State.ArenaId,
                "shared fixture must remain on Mall between cases.");
            Assert.AreEqual(GameMode.Endless, _controller.Context.State.Mode,
                "shared fixture must remain in Endless mode between cases.");
            Assert.IsFalse(_results.IsShown, "Results must be closed before a shared case.");
            Assert.IsFalse(_controller.Abilities.IsChoosingAbility,
                "ability choice must be closed before a shared case.");
            Assert.IsFalse(_controller.AbilityOverlay.IsVisible,
                "ability overlay must be hidden before a shared case.");
            Assert.IsFalse(_pauseMenu.IsOpen, "pause menu must be closed before a shared case.");
            Assert.IsFalse(_controller.IsPaused, "controller must be unpaused before a shared case.");
            Assert.AreEqual(1f, Time.timeScale, "process time must be normalized before a shared case.");
            yield return null;
        }

        private GlobalState ConfigureSharedCaseState(bool hasSeenOnboarding, string objectName)
        {
            _globalStateGO.name = objectName;
            SetPrivateField(_globalState, "_state", new GamePersistentState());
            _globalState.SelectedArenaId = ArenaId.Mall;
            _globalState.SelectedMode = GameMode.Endless;
            _globalState.ShowSpriteShowcase = false;
            _globalState.State.HasSeenInGameOnboarding = hasSeenOnboarding;
            return _globalState;
        }

        private IEnumerator BeginSharedRound()
        {
            Assert.IsNotNull(_controller, "shared fixture controller must remain alive.");
            Assert.IsTrue(SceneManager.GetSceneByPath(ScenePath).isLoaded,
                "shared fixture Game scene must remain loaded.");
            Assert.AreEqual(ArenaId.Mall, _controller.Context.State.ArenaId,
                "shared fixture round must remain on Mall.");
            Assert.AreEqual(GameMode.Endless, _controller.Context.State.Mode,
                "shared fixture round must remain in Endless mode.");
            Assert.IsFalse(_results.IsShown, "Results must be closed before restarting a shared round.");
            Assert.IsFalse(_controller.Abilities.IsChoosingAbility,
                "ability choice must be closed before restarting a shared round.");
            Assert.IsFalse(_controller.AbilityOverlay.IsVisible,
                "ability overlay must be hidden before restarting a shared round.");
            Assert.IsFalse(_pauseMenu.IsOpen, "pause menu must be closed before restarting a shared round.");
            Assert.IsFalse(_controller.IsPaused, "controller must be unpaused before restarting a shared round.");
            Assert.AreEqual(1f, Time.timeScale, "process time must be normalized before restarting a shared round.");

            _controller.RestartRound();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            try
            {
                if (_onboarding != null && _panelRoot != null)
                    SetPrivateField(_onboarding, "_panelRoot", _panelRoot);

                if (_onboarding != null &&
                    (_onboarding.IsShown || (_controller != null && _controller.IsRoundStartGateActive)))
                    _onboarding.Dismiss();

                if (_controller != null)
                    _controller.SetPaused(false);
                Time.timeScale = 1f;

                if (_onboarding != null)
                {
                    _onboarding.enabled = _onboardingWasEnabled;
                    if (_panelRoot != null)
                    {
                        _panelRoot.transform.SetParent(_panelParent, false);
                        _panelRoot.transform.SetSiblingIndex(_panelSiblingIndex);
                        _panelRoot.SetActive(_panelWasActive);
                    }
                }

                Assert.IsFalse(_results.IsShown, "shared case teardown must leave Results hidden.");
                Assert.IsFalse(_controller.Abilities.IsChoosingAbility,
                    "shared case teardown must leave ability choice closed.");
                Assert.IsFalse(_controller.AbilityOverlay.IsVisible,
                    "shared case teardown must leave ability overlay hidden.");
                Assert.IsFalse(_pauseMenu.IsOpen, "shared case teardown must leave pause menu closed.");
            }
            finally
            {
                Time.timeScale = 1f;
                if (!string.IsNullOrWhiteSpace(_tempDir))
                    SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
                if (!string.IsNullOrWhiteSpace(_caseDir) && Directory.Exists(_caseDir))
                    Directory.Delete(_caseDir, recursive: true);
                _caseDir = null;
            }

            yield return null;
        }

        [UnityOneTimeTearDown]
        public IEnumerator UnityOneTimeTearDown()
        {
            Time.timeScale = 1f;

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(scene);

            if (_globalStateGO != null)
                UnityEngine.Object.Destroy(_globalStateGO);
            else if (GlobalState.Instance != null)
                UnityEngine.Object.Destroy(GlobalState.Instance.gameObject);
            yield return null;

            _globalStateGO = null;
            _globalState = null;
            _controller = null;
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            GameplayHarnessSupport.ResetHarnessStatics();

            if (!string.IsNullOrWhiteSpace(_tempDir) && Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
            _tempDir = null;
            _caseDir = null;
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_FreshRoundOwnsGateUntilDismissal_ThenRevealsOnceAndNeverShowsAgain()
        {
            GlobalState globalState = ConfigureSharedCaseState(
                hasSeenOnboarding: false,
                objectName: "FreshRoundGate_GlobalState");
            Assert.IsFalse(globalState.State.HasSeenInGameOnboarding, "precondition: fresh state has not seen onboarding yet.");

            yield return BeginSharedRound();

            GameController controller = _controller;
            TouchJoystick joystick = _joystick;
            PauseMenu pauseMenu = _pauseMenu;
            AssertFreshGateOwnsRound(controller, joystick);
            Assert.IsFalse(GlobalState.Instance.State.HasSeenInGameOnboarding,
                "presentation alone must not mark onboarding seen — only a real dismissal does.");

            yield return null;
            yield return null;
            Assert.AreEqual(0f, controller.Context.State.ElapsedTime,
                "rendered frames must not advance round time while guidance owns the gate.");
            AssertInitialBotsPresentAndHidden(controller);
            AssertInitialPickupsPresentAndHidden(controller);
            PickupSnapshot[] gatedPickups = controller.Context.Pickups.Active.Select(CapturePickup).ToArray();

            pauseMenu.Toggle();
            Assert.IsFalse(pauseMenu.IsOpen, "the HUD pause route must not replace round-start guidance.");
            Assert.IsTrue(controller.IsRoundStartGateActive,
                "a rejected pause toggle must leave onboarding ownership intact.");
            Assert.IsTrue(controller.IsPaused, "a rejected pause toggle must not release the simulation freeze.");

            controller.OnboardingOverlay.Dismiss();
            Assert.IsFalse(controller.OnboardingOverlay.IsShown, "direct dismissal must hide guidance.");
            Assert.IsFalse(controller.IsRoundStartGateActive, "direct dismissal must release gate ownership.");
            Assert.IsFalse(controller.IsPaused, "direct dismissal must resume the live round.");
            Assert.IsTrue(GlobalState.Instance.State.HasSeenInGameOnboarding,
                "a real dismissal must mark onboarding seen.");

            int expectedInitialBots = BotManager.GetInitialBotCountForState(controller.Context.State);
            AssertInitialBotsVisible(controller, "direct dismissal");
            AssertInitialPickupsVisible(controller, "direct dismissal");
            AssertPickupsUnchangedSince(gatedPickups, controller, "direct dismissal");
            controller.OnboardingOverlay.Dismiss();
            Assert.AreEqual(expectedInitialBots, controller.Context.BotManager.Count,
                "repeated dismissal must not duplicate the initial enemy set.");
            AssertPickupsUnchangedSince(gatedPickups, controller, "repeated dismissal");

            float elapsedBeforeFixedStep = controller.Context.State.ElapsedTime;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.Greater(controller.Context.State.ElapsedTime, elapsedBeforeFixedStep,
                "fixed-step simulation must advance after guidance releases the round.");

            controller.RestartRound();
            yield return null;

            Assert.IsFalse(controller.OnboardingOverlay.IsShown, "the onboarding overlay must never show again once seen.");
            Assert.IsFalse(controller.IsRoundStartGateActive, "the already-seen restart must begin without gate ownership.");
            Assert.IsFalse(controller.IsPaused, "the already-seen restart must begin unpaused.");
            Assert.AreEqual(BotManager.GetInitialBotCountForState(controller.Context.State), controller.Context.BotManager.Count,
                "the already-seen restart must create one normal initial enemy set.");
            AssertInitialPickupsVisible(controller, "already-seen restart");

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_UnscaledDeadline_DismissesAndStartsRoundOnce()
        {
            ConfigureSharedCaseState(
                hasSeenOnboarding: false,
                objectName: "AutoDismissGate_GlobalState");
            yield return BeginSharedRound();

            GameController controller = _controller;
            TouchJoystick joystick = _joystick;
            AssertFreshGateOwnsRound(controller, joystick);

            controller.OnboardingOverlay.TickUnscaled(1f);
            Assert.IsTrue(controller.IsRoundStartGateActive,
                "guidance must remain gated before the unscaled deadline.");
            controller.OnboardingOverlay.TickUnscaled(10f);

            Assert.IsFalse(controller.OnboardingOverlay.IsShown, "the unscaled deadline must dismiss guidance.");
            Assert.IsFalse(controller.IsRoundStartGateActive, "auto-dismiss must release gate ownership.");
            Assert.IsFalse(controller.IsPaused, "auto-dismiss must resume the round.");
            Assert.IsTrue(GlobalState.Instance.State.HasSeenInGameOnboarding,
                "reaching the unscaled deadline counts as a real dismissal and must mark onboarding seen.");
            int expectedInitialBots = BotManager.GetInitialBotCountForState(controller.Context.State);
            AssertInitialBotsVisible(controller, "auto-dismiss");
            AssertInitialPickupsVisible(controller, "auto-dismiss");

            controller.OnboardingOverlay.TickUnscaled(20f);
            controller.OnboardingOverlay.Dismiss();
            Assert.AreEqual(expectedInitialBots, controller.Context.BotManager.Count,
                "later ticks and dismissals must not duplicate enemies after auto-dismiss.");

            float elapsedBeforeFixedStep = controller.Context.State.ElapsedTime;
            yield return new WaitForFixedUpdate();
            Assert.Greater(controller.Context.State.ElapsedTime, elapsedBeforeFixedStep,
                "fixed-step simulation must advance after auto-dismiss resumes the round.");

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_DisabledPresentation_FailsOpenWithoutMarkingSeen()
        {
            GlobalState globalState = ConfigureSharedCaseState(
                hasSeenOnboarding: true,
                objectName: "DisabledPresentation_GlobalState");
            yield return BeginSharedRound();

            GameController controller = _controller;
            InGameOnboardingOverlay overlay = controller.OnboardingOverlay;
            GameObject panelRoot = GetPrivateField<GameObject>(overlay, "_panelRoot");
            bool wasEnabled = overlay.enabled;
            try
            {
                overlay.enabled = false;
                globalState.State.HasSeenInGameOnboarding = false;
                controller.RestartRound();
                yield return null;

                AssertFailOpenRound(controller, globalState,
                    "a disabled onboarding component must fail open");
                Assert.IsFalse(panelRoot.activeSelf,
                    "a disabled presentation attempt must force its reachable panel root inactive.");
            }
            finally
            {
                overlay.enabled = wasEnabled;
            }

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_MissingPanelRoot_FailsOpenWithoutMarkingSeen()
        {
            GlobalState globalState = ConfigureSharedCaseState(
                hasSeenOnboarding: true,
                objectName: "MissingPanelPresentation_GlobalState");
            yield return BeginSharedRound();

            GameController controller = _controller;
            InGameOnboardingOverlay overlay = controller.OnboardingOverlay;
            GameObject realPanelRoot = GetPrivateField<GameObject>(overlay, "_panelRoot");
            try
            {
                SetPrivateField(overlay, "_panelRoot", null);
                globalState.State.HasSeenInGameOnboarding = false;
                controller.RestartRound();
                yield return null;

                AssertFailOpenRound(controller, globalState,
                    "a missing onboarding panel root must fail open");
            }
            finally
            {
                SetPrivateField(overlay, "_panelRoot", realPanelRoot);
            }

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_InactivePanelAncestor_FailsOpenAndRollsBackActivation()
        {
            GlobalState globalState = ConfigureSharedCaseState(
                hasSeenOnboarding: true,
                objectName: "InactiveAncestorPresentation_GlobalState");
            yield return BeginSharedRound();

            GameController controller = _controller;
            InGameOnboardingOverlay overlay = controller.OnboardingOverlay;
            GameObject panelRoot = GetPrivateField<GameObject>(overlay, "_panelRoot");
            Transform originalParent = panelRoot.transform.parent;
            int originalSiblingIndex = panelRoot.transform.GetSiblingIndex();
            bool panelWasActive = panelRoot.activeSelf;
            var inactiveParent = new GameObject("InactiveOnboardingPanelParent", typeof(RectTransform));
            inactiveParent.transform.SetParent(originalParent, false);
            try
            {
                inactiveParent.SetActive(false);
                panelRoot.transform.SetParent(inactiveParent.transform, false);
                Assert.IsTrue(overlay.isActiveAndEnabled,
                    "precondition: only the panel hierarchy is unavailable; the overlay component remains active.");
                globalState.State.HasSeenInGameOnboarding = false;
                controller.RestartRound();
                yield return null;

                AssertFailOpenRound(controller, globalState,
                    "a panel under an inactive ancestor must fail open");
                Assert.IsFalse(panelRoot.activeSelf,
                    "failed hierarchy activation must be rolled back instead of claiming hidden presentation.");
            }
            finally
            {
                panelRoot.transform.SetParent(originalParent, false);
                panelRoot.transform.SetSiblingIndex(originalSiblingIndex);
                panelRoot.SetActive(panelWasActive);
                UnityEngine.Object.Destroy(inactiveParent);
            }

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator InGameOnboarding_RestartWhileGated_LeavesGuidanceUnseenAndRegatesReplacementRound()
        {
            ConfigureSharedCaseState(
                hasSeenOnboarding: false,
                objectName: "RestartGate_GlobalState");
            yield return BeginSharedRound();

            GameController controller = _controller;
            AssertFreshGateOwnsRound(controller, _joystick);

            controller.RestartRound();
            yield return null;

            // Restarting is not finishing: guidance was never dismissed, so the replacement round is
            // still an unseen player's first round and gates again rather than being skipped.
            Assert.IsFalse(GlobalState.Instance.State.HasSeenInGameOnboarding,
                "abandoning guidance by restarting must not consume it.");
            Assert.IsTrue(controller.IsRoundStartGateActive,
                "the replacement round must claim a fresh gate for the still-unseen player.");
            Assert.IsTrue(controller.OnboardingOverlay.IsShown, "the replacement round must present guidance again.");
            Assert.IsTrue(controller.IsPaused, "the replacement round must be frozen behind its own gate.");
            AssertInitialBotsPresentAndHidden(controller);

            // A re-gated round must still be releasable: the second gate of a session owns a world that
            // was hidden, released to the pool, and rented back, so this covers the restart lifecycle
            // end to end rather than only the first gate. It does NOT prove the pool dropped its hidden
            // state — reveal would mask that by setting every active pickup visible regardless. The
            // instance-level guarantee is pinned in PickupPoolTests, where a release-while-hidden and a
            // round reset are both asserted to rent back visible.
            controller.OnboardingOverlay.Dismiss();
            AssertInitialBotsVisible(controller, "replacement round");
            AssertInitialPickupsVisible(controller, "replacement round");

            LogAssert.NoUnexpectedReceived();
        }

    }
}
