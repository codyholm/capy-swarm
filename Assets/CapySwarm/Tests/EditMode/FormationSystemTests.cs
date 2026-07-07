namespace CapySwarm.Tests
{
    using UnityEngine;
    using CapySwarm.Types;
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class FormationSystemTests
    {
        [TestCase]
        public void FormationTemplate_Legacy3Flank_MatchesExpectedSlots()
        {
            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Legacy3Flank, 0, 3, out int r0, out int c0);
            AssertThat(r0).IsEqual(0);
            AssertThat(c0).IsEqual(0);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Legacy3Flank, 1, 3, out int r1, out int c1);
            AssertThat(r1).IsEqual(0);
            AssertThat(c1).IsEqual(2);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Legacy3Flank, 2, 3, out int r2, out int c2);
            AssertThat(r2).IsEqual(1);
            AssertThat(c2).IsEqual(0);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Legacy3Flank, 3, 3, out int r3, out int c3);
            AssertThat(r3).IsEqual(1);
            AssertThat(c3).IsEqual(1);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Legacy3Flank, 4, 3, out int r4, out int c4);
            AssertThat(r4).IsEqual(1);
            AssertThat(c4).IsEqual(2);
        }

        [TestCase]
        public void FormationTemplate_Trailing3_StartsAtRow1()
        {
            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Trailing3, 0, 3, out int r0, out int c0);
            AssertThat(r0).IsEqual(1);
            AssertThat(c0).IsEqual(0);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Trailing3, 3, 3, out int r3, out int c3);
            AssertThat(r3).IsEqual(2);
            AssertThat(c3).IsEqual(0);
        }

        [TestCase]
        public void FormationTemplate_SingleFile_IsOneColumnTrailing()
        {
            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.SingleFile, 0, 1, out int r0, out int c0);
            AssertThat(r0).IsEqual(1);
            AssertThat(c0).IsEqual(0);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.SingleFile, 3, 1, out int r3, out int c3);
            AssertThat(r3).IsEqual(4);
            AssertThat(c3).IsEqual(0);
        }

        [TestCase]
        public void FormationTemplate_Wide5Trailing_FillsRowsOfFiveStartingAtRow1()
        {
            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Wide5Trailing, 0, 5, out int r0, out int c0);
            AssertThat(r0).IsEqual(1);
            AssertThat(c0).IsEqual(0);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Wide5Trailing, 4, 5, out int r4, out int c4);
            AssertThat(r4).IsEqual(1);
            AssertThat(c4).IsEqual(4);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Wide5Trailing, 5, 5, out int r5, out int c5);
            AssertThat(r5).IsEqual(2);
            AssertThat(c5).IsEqual(0);
        }

        [TestCase]
        public void FormationTemplate_WedgeTrailing_GrowsToMaxWidth()
        {
            // With 5 columns, row 1 has width 1 (center), row 2 has width 3, row 3 has width 5.
            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.WedgeTrailing, 0, 5, out int r0, out int c0);
            AssertThat(r0).IsEqual(1);
            AssertThat(c0).IsEqual(2);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.WedgeTrailing, 1, 5, out int r1, out int c1);
            AssertThat(r1).IsEqual(2);
            AssertThat(c1).IsEqual(2);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.WedgeTrailing, 2, 5, out int r2, out int c2);
            AssertThat(r2).IsEqual(2);
            AssertThat(c2).IsEqual(1);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.WedgeTrailing, 3, 5, out int r3, out int c3);
            AssertThat(r3).IsEqual(2);
            AssertThat(c3).IsEqual(3);

            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.WedgeTrailing, 4, 5, out int r4, out int c4);
            AssertThat(r4).IsEqual(3);
            AssertThat(c4).IsEqual(2);
        }

        [TestCase]
        public void TrailArcLength_SamplesAlongPolylineInWorldDistance()
        {
            var path = new Vector2[]
            {
                new(0, 0),
                new(0, 10),
                new(0, 20),
            };

            float[] dist = new float[path.Length];
            TrailArcLength.BuildCumulativeDistances(path, dist, path.Length);

            AssertThat(TrailArcLength.SampleAtDistance(path, dist, path.Length, 0f)).IsEqual(path[0]);
            AssertThat(TrailArcLength.SampleAtDistance(path, dist, path.Length, 5f)).IsEqual(new Vector2(0, 5));
            AssertThat(TrailArcLength.SampleAtDistance(path, dist, path.Length, 15f)).IsEqual(new Vector2(0, 15));
            AssertThat(TrailArcLength.SampleAtDistance(path, dist, path.Length, 999f)).IsEqual(path[^1]);
        }

        [TestCase]
        public void TrailArcLength_HandlesDuplicatePoints()
        {
            var path = new Vector2[]
            {
                new(0, 0),
                new(0, 0),
                new(0, 10),
            };

            float[] dist = new float[path.Length];
            TrailArcLength.BuildCumulativeDistances(path, dist, path.Length);

            AssertThat(TrailArcLength.SampleAtDistance(path, dist, path.Length, 1f)).IsEqual(new Vector2(0, 1));
        }
    }
}
