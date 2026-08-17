namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using System.Text.Json;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class DemoOrchestratorTests
    {
        private readonly List<string> _lines = new List<string>();
        private readonly List<UnityEngine.Object> _spawned = new List<UnityEngine.Object>();
        private readonly List<string> _tempFiles = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _lines.Clear();
            CapyTestLog.PrintAction = line => _lines.Add(line);
            CapyTestLog.Enable();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    UnityEngine.Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();

            for (int i = 0; i < _tempFiles.Count; i++)
            {
                if (File.Exists(_tempFiles[i]))
                    File.Delete(_tempFiles[i]);
            }
            _tempFiles.Clear();

            DemoReport.Enable(null);
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
        }

        [Test]
        public void Tick_WhenSnapshotCadenceElapses_EmitsSnapshotWithRoundStateFields()
        {
            var ctx = BuildContext(reportPath: "memory://snapshot.json", elapsedTime: 0.5f, runSeconds: 10);
            ctx.DemoSnapshotEverySeconds = 0.5f;
            ctx.BotManager = BuildBotManagerWithOneBot(EnemyType.Lion, out int expectedSegments);
            DemoReport.Enable(ctx.DemoReportPath);
            DemoReport.Begin("mall", "endless", seed: 42, runSeconds: ctx.DemoRunSeconds);

            new DemoOrchestrator().Tick(ctx, 0.5f);

            Assert.AreEqual(1, CountLines(" event=snapshot "));
            var snapshots = GetSnapshots();
            Assert.AreEqual(1, snapshots.Count);
            Assert.AreEqual(1, snapshots[0]["frame"]);
            Assert.AreEqual(0.5f, (float)snapshots[0]["t_seconds"], 1e-6f);
            Assert.AreEqual(120f, (float)snapshots[0]["player_x"], 1e-6f);
            Assert.AreEqual(240f, (float)snapshots[0]["player_y"], 1e-6f);
            Assert.AreEqual(GameConstants.CalculateScore(7, 3), snapshots[0]["battle_score"]);
            Assert.AreEqual(2, snapshots[0]["abilities_chosen"]);
            Assert.AreEqual(130, snapshots[0]["next_ability_score_threshold"]);
            Assert.AreEqual(4, snapshots[0]["pressure_level"]);
            Assert.AreEqual(1, snapshots[0]["energy_spawn_rate_level"]);
            Assert.AreEqual(1.25f, (float)snapshots[0]["speed_multiplier"], 1e-6f);
            Assert.AreEqual(0, snapshots[0]["lives_remaining"]);
            Assert.AreEqual(7, snapshots[0]["max_herd_size"]);
            Assert.AreEqual(3, snapshots[0]["bots_defeated"]);
            Assert.AreEqual(0, snapshots[0]["coin_pickups_collected"]);
            Assert.AreEqual(0, snapshots[0]["coins_collected"]);
            Assert.AreEqual(0, snapshots[0]["food_active"]);
            Assert.AreEqual(0, snapshots[0]["coin_active"]);
            Assert.AreEqual(0, snapshots[0]["shield_active"]);
            Assert.AreEqual(0, snapshots[0]["energy_active"]);

            // bot_metrics is populated (one row per bot) instead of staying absent, per
            // HerdView.ComputeOverlapMetrics.
            // segments/overlap_pairs are asserted structurally rather than pinned to a specific number:
            // SpawnBotAt rolls a random starting follower count (GameConstants.BotStartingSizeMin/Max),
            // so the exact geometry (and therefore overlap_pairs/min_separation_ratio/max_penetration_px)
            // is a function of that roll, not a fixed value this test should predict.
            Assert.IsTrue(snapshots[0].ContainsKey("bot_metrics"), "bot_metrics must be present once bots exist.");
            var botMetrics = (List<Dictionary<string, object>>)snapshots[0]["bot_metrics"];
            Assert.AreEqual(1, botMetrics.Count, "one bot_metrics row per bot.");
            var row = botMetrics[0];
            Assert.AreEqual("lion", row["enemy_type"]);
            Assert.AreEqual(expectedSegments, row["segments"], "segments must equal the bot's actual TotalSize.");
            Assert.GreaterOrEqual((int)row["overlap_pairs"], 0);
            Assert.GreaterOrEqual((float)row["min_separation_ratio"], 0f);
            Assert.GreaterOrEqual((float)row["max_penetration_px"], 0f);
        }

        /// <summary>Builds a real <see cref="BotManager"/> with exactly one spawned bot — the minimum
        /// needed to exercise <see cref="DemoOrchestrator"/>'s new bot_metrics row-building loop. Mirrors
        /// <c>BotManagerTests</c>' own headless construction (a bare GameObject + HerdView stands in for
        /// the bot prefab; <see cref="BotManager.SpawnBotAt"/> is proven EditMode-safe already —
        /// <see cref="BotManager.ClearBots"/>'s doc comment notes StartRound's own EditMode tests already
        /// spawn bots this way with no Play Mode). Returns the spawned bot's actual segment count
        /// (<c>expectedSegments</c>) via <c>out</c> — <see cref="BotManager.SpawnBotAt"/> rolls a random
        /// starting size, so the caller reads it back rather than assuming one.</summary>
        private BotManager BuildBotManagerWithOneBot(EnemyType enemyType, out int expectedSegments)
        {
            var botPrefab = new GameObject("BotPrefab");
            botPrefab.AddComponent<HerdView>();
            _spawned.Add(botPrefab);

            var container = new GameObject("BotsContainer").transform;
            _spawned.Add(container.gameObject);

            var botManager = new BotManager(botPrefab, container, (clearance, avoid, avoidRadius, margin) => Vector2.zero);
            botManager.SpawnBotAt(new Vector2(50f, 50f), speedMultiplier: 1f, arenaBotSpeedMultiplier: 1f, enemyType: enemyType);
            expectedSegments = botManager.Bots[0].TotalSize;
            return botManager;
        }

        [Test]
        public void Tick_WhenRunSecondsReached_EndsRunOnceAndWritesReport()
        {
            string reportPath = TempReportPath("timed");
            var ctx = BuildContext(reportPath, elapsedTime: 1f, runSeconds: 1);
            ctx.DemoSnapshotEverySeconds = 99f;
            DemoReport.Enable(ctx.DemoReportPath);
            DemoReport.Begin("mall", "endless", seed: 42, runSeconds: ctx.DemoRunSeconds);

            var orchestrator = new DemoOrchestrator();
            orchestrator.Tick(ctx, 1f);
            orchestrator.Tick(ctx, 1f);

            Assert.IsTrue(ctx.DemoRunEnded);
            Assert.IsTrue(File.Exists(reportPath), "DemoReport.Write should create the timed-run report file.");
            Assert.AreEqual(1, CountLines(" event=report "));
            Assert.AreEqual(1, CountLines(" event=summary "));

            using (JsonDocument document = JsonDocument.Parse(File.ReadAllText(reportPath)))
            {
                Assert.AreEqual("duration", document.RootElement.GetProperty("end_reason").GetString());
                Assert.IsTrue(document.RootElement.GetProperty("final_summary").TryGetProperty("elapsed_seconds", out _));
                Assert.AreEqual(0, document.RootElement.GetProperty("balance_events").GetArrayLength());
            }
        }

        [Test]
        public void EndRun_WhenArcadeGameIsOverEarly_WritesGameOverMetadata()
        {
            string reportPath = TempReportPath("arcade-game-over");
            var ctx = BuildContext(reportPath, elapsedTime: 12f, runSeconds: 50);
            ctx.State.Mode = GameMode.Arcade;
            ctx.State.IsGameOver = true;
            DemoReport.Enable(ctx.DemoReportPath);
            DemoReport.Begin("mall", "arcade", seed: 42, runSeconds: ctx.DemoRunSeconds);

            Assert.IsTrue(DemoOrchestrator.EndRun(ctx));

            using (JsonDocument document = JsonDocument.Parse(File.ReadAllText(reportPath)))
            {
                Assert.AreEqual("game_over", document.RootElement.GetProperty("end_reason").GetString());
                Assert.AreEqual("arcade", document.RootElement.GetProperty("mode").GetString());
                Assert.AreEqual(12f,
                    document.RootElement.GetProperty("final_summary").GetProperty("elapsed_seconds").GetSingle(),
                    1e-6f);
            }
        }

        private GameContext BuildContext(string reportPath, float elapsedTime, int runSeconds)
        {
            var herdGo = new GameObject("PlayerHerd");
            _spawned.Add(herdGo);
            var herd = herdGo.AddComponent<HerdView>();
            herd.SetLeaderPosition(new Vector2(120f, 240f));

            return new GameContext
            {
                DemoModeEnabled = true,
                DemoRunSeconds = runSeconds,
                DemoReportPath = reportPath,
                PlayerHerd = herd,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ArenaConfig = new ArenaConfig
                    {
                        Id = ArenaId.Mall,
                        Width = 1000f,
                        Height = 1000f,
                    },
                    ElapsedTime = elapsedTime,
                    MaxHerdSize = 7,
                    BotsDefeated = 3,
                    AbilitiesChosen = 2,
                    NextAbilityScoreThreshold = 130,
                    PressureLevel = 4,
                    EnergySpawnRateLevel = 1,
                    CurrentSpeedMultiplier = 1.25f,
                },
            };
        }

        private string TempReportPath(string label)
        {
            string path = Path.Combine(Path.GetTempPath(), $"capy-demo-orchestrator-report-{label}-{Guid.NewGuid():N}.json");
            _tempFiles.Add(path);
            return path;
        }

        private int CountLines(string marker)
        {
            int count = 0;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (_lines[i].Contains(marker))
                    count++;
            }
            return count;
        }

        private static List<Dictionary<string, object>> GetSnapshots()
        {
            var field = typeof(DemoReport).GetField("_snapshots", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }
    }
}
