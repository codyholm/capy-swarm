using System.Collections;
using System.Text.Json;
using NUnit.Framework;
using UnityEngine.TestTools;
using CapySwarm.Config;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Pins <c>GameController.SpawnDemoFlaggedEnemies</c>:
    /// wiring <c>--demo_spawn_all_enemies</c>/<c>--demo_spawn_enemy</c>/<c>--demo_spawn_enemy_count</c>
    /// to <see cref="CapySwarm.Game.BotManager"/>'s pre-existing <c>SpawnEnemyRoster</c>/
    /// <c>SpawnEnemyType</c>. Each case is a single seeded demo run (not a two-run determinism
    /// probe — that proof lives in the PR description via two independent gameplay_suite.sh
    /// invocations compared byte-for-byte).
    /// </summary>
    [TestFixture]
    public sealed class DemoSpawnFlagsPlayModeTests
    {
        [UnityTest]
        public IEnumerator NoSpawnFlags_SpriteShowcaseStaysAtItsHardCodedZeroBots()
        {
            string reportPath = GameplayHarnessSupport.TempReportPath("spawnflags-off");
            string rawArgs = "--demo --demo_arena=sprite_showcase --demo_mode=endless --demo_run_seconds=1 " +
                             $"--demo_seed=42 --demo_report_path={reportPath} --demo_no_screenshots";

            var result = new GameplayHarnessSupport.HarnessRunResult();
            yield return GameplayHarnessSupport.RunSeededDemoOnce(rawArgs, 1, reportPath, result);

            using JsonDocument doc = JsonDocument.Parse(result.ReportJson);
            int botCount = doc.RootElement.GetProperty("final_bot_count").GetInt32();
            Assert.AreEqual(0, botCount,
                "sprite_showcase without any --demo_spawn_* flag should stay at its hard-coded zero " +
                "starting bots (BotManager.GetInitialBotCountForState) — SpawnDemoFlaggedEnemies must " +
                "be a no-op when none of the flags are set.");

            GameplayHarnessSupport.DeleteIfExists(reportPath);
        }

        [UnityTest]
        public IEnumerator SpawnAllEnemies_SpawnsOneBotPerConfiguredEnemyType()
        {
            string reportPath = GameplayHarnessSupport.TempReportPath("spawnflags-all");
            string rawArgs = "--demo --demo_arena=sprite_showcase --demo_mode=endless --demo_run_seconds=1 " +
                             $"--demo_seed=42 --demo_report_path={reportPath} --demo_no_screenshots " +
                             "--demo_spawn_all_enemies";

            var result = new GameplayHarnessSupport.HarnessRunResult();
            yield return GameplayHarnessSupport.RunSeededDemoOnce(rawArgs, 1, reportPath, result);

            using JsonDocument doc = JsonDocument.Parse(result.ReportJson);
            int botCount = doc.RootElement.GetProperty("final_bot_count").GetInt32();
            Assert.AreEqual(EnemyTypes.Configs.Count, botCount,
                "--demo_spawn_all_enemies should spawn exactly one bot per configured EnemyType " +
                "(BotManager.SpawnEnemyRoster).");

            GameplayHarnessSupport.DeleteIfExists(reportPath);
        }

        [UnityTest]
        public IEnumerator SpawnEnemyWithCount_SpawnsExactlyThatManyOfOneType()
        {
            string reportPath = GameplayHarnessSupport.TempReportPath("spawnflags-one");
            string rawArgs = "--demo --demo_arena=sprite_showcase --demo_mode=endless --demo_run_seconds=1 " +
                             $"--demo_seed=42 --demo_report_path={reportPath} --demo_no_screenshots " +
                             "--demo_spawn_enemy=Lion --demo_spawn_enemy_count=5";

            var result = new GameplayHarnessSupport.HarnessRunResult();
            yield return GameplayHarnessSupport.RunSeededDemoOnce(rawArgs, 1, reportPath, result);

            using JsonDocument doc = JsonDocument.Parse(result.ReportJson);
            int botCount = doc.RootElement.GetProperty("final_bot_count").GetInt32();
            Assert.AreEqual(5, botCount,
                "--demo_spawn_enemy=Lion --demo_spawn_enemy_count=5 should spawn exactly 5 bots " +
                "(BotManager.SpawnEnemyType).");

            GameplayHarnessSupport.DeleteIfExists(reportPath);
        }
    }
}
