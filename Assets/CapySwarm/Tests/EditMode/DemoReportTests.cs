namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.Reflection;
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using After = NUnit.Framework.TearDownAttribute;

    [TestSuite]
    public class DemoReportTests
    {
        [After]
        public void Teardown()
        {
            DemoReport.Enable(null);
        }

        [TestCase]
        public void AddSnapshot_KeepsDifficultyLevelAliasForVersion1Reports()
        {
            DemoReport.Enable("memory://demo_report.json");
            DemoReport.Begin("mall", "endless", seed: 42, runSeconds: 35);

            DemoReport.AddSnapshot(
                frame: 30,
                tSeconds: 0.5f,
                playerX: 10f,
                playerY: 20f,
                playerSize: 3,
                botCount: 2,
                battleScore: 60,
                abilitiesChosen: 1,
                nextAbilityScoreThreshold: 110,
                pressureLevel: 4,
                energySpawnRateLevel: 2,
                speedMultiplier: 1.1f);

            var snapshots = GetSnapshots();
            AssertInt(snapshots.Count).IsEqual(1);

            var snapshot = snapshots[0];
            AssertThat(snapshot.ContainsKey("difficulty_level")).IsTrue();
            AssertThat(snapshot.ContainsKey("pressure_level")).IsTrue();
            AssertThat(snapshot.ContainsKey("energy_spawn_rate_level")).IsTrue();
            AssertInt((int)snapshot["difficulty_level"]).IsEqual(4);
            AssertInt((int)snapshot["pressure_level"]).IsEqual(4);
            AssertInt((int)snapshot["energy_spawn_rate_level"]).IsEqual(2);
        }

        private static List<Dictionary<string, object>> GetSnapshots()
        {
            var field = typeof(DemoReport).GetField("_snapshots", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }
    }
}
