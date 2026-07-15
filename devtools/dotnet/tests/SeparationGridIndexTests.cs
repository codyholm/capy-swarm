namespace CapySwarm.Tests
{
    using System;
    using CapySwarm.Types;
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class SeparationGridIndexTests
    {
        [TestCase]
        public void MakeGridKey_PacksRowAndColCorrectly()
        {
            // Test basic packing
            int key00 = HerdFormationMath.MakeGridKey(0, 0);
            int key01 = HerdFormationMath.MakeGridKey(0, 1);
            int key10 = HerdFormationMath.MakeGridKey(1, 0);
            int key11 = HerdFormationMath.MakeGridKey(1, 1);

            // Each coordinate should produce a unique key
            AssertThat(key00).IsNotEqual(key01);
            AssertThat(key00).IsNotEqual(key10);
            AssertThat(key01).IsNotEqual(key10);

            // Same coordinates should produce same key
            AssertThat(HerdFormationMath.MakeGridKey(0, 0)).IsEqual(key00);
            AssertThat(HerdFormationMath.MakeGridKey(1, 1)).IsEqual(key11);
        }

        [TestCase]
        public void MakeGridKey_HandlesLargerCoordinates()
        {
            // Test with larger row/col values that would be typical in gameplay
            int key100_50 = HerdFormationMath.MakeGridKey(100, 50);
            int key50_100 = HerdFormationMath.MakeGridKey(50, 100);

            // Should be different
            AssertThat(key100_50).IsNotEqual(key50_100);

            // Verify symmetry doesn't produce collisions
            AssertThat(HerdFormationMath.MakeGridKey(1, 2)).IsNotEqual(HerdFormationMath.MakeGridKey(2, 1));
        }

        [TestCase]
        public void MakeGridKey_ProducesUniqueKeysForAdjacentCells()
        {
            // All 8 neighbors plus center should have unique keys
            int center = HerdFormationMath.MakeGridKey(10, 10);
            int n = HerdFormationMath.MakeGridKey(9, 10);
            int ne = HerdFormationMath.MakeGridKey(9, 11);
            int e = HerdFormationMath.MakeGridKey(10, 11);
            int se = HerdFormationMath.MakeGridKey(11, 11);
            int s = HerdFormationMath.MakeGridKey(11, 10);
            int sw = HerdFormationMath.MakeGridKey(11, 9);
            int w = HerdFormationMath.MakeGridKey(10, 9);
            int nw = HerdFormationMath.MakeGridKey(9, 9);

            // All should be unique
            int[] keys = { center, n, ne, e, se, s, sw, w, nw };
            for (int i = 0; i < keys.Length; i++)
            {
                for (int j = i + 1; j < keys.Length; j++)
                {
                    AssertThat(keys[i]).IsNotEqual(keys[j])
                        .OverrideFailureMessage($"Keys at indices {i} and {j} should be unique");
                }
            }
        }

        [TestCase]
        public void ComputeFollowerGridPosition_Legacy3Flank_AdjacencyMatchesExpectedNeighbors()
        {
            // For Legacy3Flank with 3 columns, follower 3 should be at row 1, col 1
            // Its neighbors in the 8 adjacent cells would be:
            // - Row 0: followers 0 (col 0), 1 (col 2) - but only col 0 is adjacent
            // - Row 1: followers 2 (col 0), 4 (col 2) - both adjacent
            // - Row 2: no followers yet
            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Legacy3Flank, 3, 3, out int row, out int col);
            AssertThat(row).IsEqual(1);
            AssertThat(col).IsEqual(1);

            // Follower 2 should be at row 1, col 0 (adjacent left to follower 3)
            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Legacy3Flank, 2, 3, out int r2, out int c2);
            AssertThat(Math.Abs(r2 - row) <= 1).IsTrue();
            AssertThat(Math.Abs(c2 - col) <= 1).IsTrue();

            // Follower 0 should be at row 0, col 0 (adjacent diagonally to follower 3)
            HerdFormationMath.ComputeFollowerGridPosition(FormationTemplateId.Legacy3Flank, 0, 3, out int r0, out int c0);
            AssertThat(Math.Abs(r0 - row) <= 1).IsTrue();
            AssertThat(Math.Abs(c0 - col) <= 1).IsTrue();
        }

        [TestCase]
        public void GridKeyDictionary_LookupSimulatesNeighborFinding()
        {
            // Simulate building a grid index like HerdController does
            var gridIndex = new System.Collections.Generic.Dictionary<int, int>();

            // Add followers at their grid positions (simulating a 3-column Legacy3Flank formation)
            // Follower 0 at row 0, col 0 (left flank)
            // Follower 1 at row 0, col 2 (right flank)
            // Follower 2 at row 1, col 0
            // Follower 3 at row 1, col 1
            // Follower 4 at row 1, col 2
            gridIndex[HerdFormationMath.MakeGridKey(0, 0)] = 0;
            gridIndex[HerdFormationMath.MakeGridKey(0, 2)] = 1;
            gridIndex[HerdFormationMath.MakeGridKey(1, 0)] = 2;
            gridIndex[HerdFormationMath.MakeGridKey(1, 1)] = 3;
            gridIndex[HerdFormationMath.MakeGridKey(1, 2)] = 4;

            // Simulate looking up neighbors for follower at row 1, col 1 (follower 3)
            int foundNeighbors = 0;
            for (int dr = -1; dr <= 1; dr++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;

                    int nRow = 1 + dr;
                    int nCol = 1 + dc;

                    // Skip negative coordinates
                    if (nRow < 0 || nCol < 0) continue;

                    int key = HerdFormationMath.MakeGridKey(nRow, nCol);
                    if (gridIndex.TryGetValue(key, out int neighborIndex))
                    {
                        foundNeighbors++;
                        // Verify found neighbor is actually adjacent
                        AssertThat(Math.Abs(nRow - 1) <= 1).IsTrue();
                        AssertThat(Math.Abs(nCol - 1) <= 1).IsTrue();
                    }
                }
            }

            // Follower 3 at (1,1) should find neighbors at:
            // (0,0)=follower0 (diagonal), (0,2)=follower1 (row above, not adjacent column)
            // Actually (0,2) is 2 columns away, so not found via the 8-cell check
            // (1,0)=follower2 (left), (1,2)=follower4 (right)
            // That's 3 neighbors (follower 0, 2, and 4)
            // Note: follower 1 at (0,2) is not adjacent to (1,1) - it's at column distance 1, row distance 1,
            // so it IS diagonally adjacent. Let me recalculate: (0,2) row diff=1, col diff=1, so yes it's adjacent.
            // So neighbors are: (0,0), (0,2), (1,0), (1,2) = 4 neighbors
            AssertThat(foundNeighbors).IsEqual(4);
        }
    }
}
