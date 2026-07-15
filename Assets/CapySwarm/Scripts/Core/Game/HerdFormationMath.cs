using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public static class HerdFormationMath
    {
        internal static float GetRenderedWidthPxOrFallback(float renderedFootprintPx, float collisionScale)
        {
            return renderedFootprintPx > 0f
                ? renderedFootprintPx
                : GameConstants.PlayerBaseline * collisionScale;
        }

        internal static float GetFormationScaleOrFallback(float renderedFootprintPx, float collisionScale)
        {
            return renderedFootprintPx > 0f
                ? (renderedFootprintPx / GameConstants.PlayerBaseline)
                : collisionScale;
        }

        internal static float ComputeSizeAwareSeparationMaxNudge(float baseMaxNudge, float formationScale)
        {
            float scaled = baseMaxNudge * formationScale;
            return Mathf.Clamp(scaled, baseMaxNudge, baseMaxNudge * 3f);
        }

        /// <summary>
        /// Get grid position (row, col) for a follower index.
        /// Mirrors the assignment logic in HerdController.ComputeFollowerPosition.
        /// </summary>
        internal static void ComputeFollowerGridPosition(FormationTemplateId templateId, int followerIndex, int columns, out int row, out int col)
        {
            columns = Mathf.Max(1, columns);
            followerIndex = Mathf.Max(0, followerIndex);

            // Legacy 3-wide formation: first two followers flank hero, then fill rows behind.
            if (templateId == FormationTemplateId.Legacy3Flank && columns == 3)
            {
                if (followerIndex == 0) { row = 0; col = 0; }
                else if (followerIndex == 1) { row = 0; col = 2; }
                else
                {
                    int idx = followerIndex - 2;
                    row = 1 + (idx / 3);
                    col = idx % 3;
                }
                return;
            }

            // Trailing 3-wide formation: no row 0 followers.
            if (templateId == FormationTemplateId.Trailing3 && columns == 3)
            {
                row = 1 + (followerIndex / 3);
                col = followerIndex % 3;
                return;
            }

            if (templateId == FormationTemplateId.SingleFile)
            {
                row = 1 + followerIndex;
                col = 0;
                return;
            }

            if (templateId == FormationTemplateId.WedgeTrailing)
            {
                // Rows grow in width until they hit the max column count.
                int remaining = followerIndex;
                row = 1;
                while (true)
                {
                    int width = Mathf.Min(columns, 1 + (row - 1) * 2); // 1,3,5,...
                    if (remaining < width)
                        break;

                    remaining -= width;
                    row++;

                    if (row > 1024)
                        break; // Safety against pathological inputs.
                }

                int center = (columns - 1) / 2;
                int offsetIndex = remaining;

                int laneOffset = 0;
                if (offsetIndex == 0)
                {
                    laneOffset = 0;
                }
                else
                {
                    int step = (offsetIndex + 1) / 2;
                    laneOffset = (offsetIndex % 2 == 1) ? -step : step;
                }

                col = Mathf.Clamp(center + laneOffset, 0, columns - 1);
                return;
            }

            // Generic grid fill.
            bool trailing = templateId != FormationTemplateId.Legacy3Flank;
            int startRow = trailing ? 1 : 0;
            row = startRow + (followerIndex / columns);
            col = followerIndex % columns;
        }

        internal static void ComputeFollowerGridPosition(int followerIndex, int columns, out int row, out int col)
            => ComputeFollowerGridPosition(FormationTemplateId.Legacy3Flank, followerIndex, columns, out row, out col);

        /// <summary>
        /// Packs a grid cell coordinate (row, col) into a single int key for dictionary lookup.
        /// Uses 16 bits for each coordinate (row in high bits, col in low bits).
        /// </summary>
        internal static int MakeGridKey(int row, int col)
        {
            // Pack: row in high 16 bits, col in low 16 bits (treating col as unsigned for range)
            return (row << 16) | (col & 0xFFFF);
        }

        internal static float ComputeSkinNormalizationFactor(bool isPlayer, float heroFootprintPx, float followerFootprintPx)
        {
            if (!isPlayer || heroFootprintPx <= 0f || followerFootprintPx <= 0f)
                return 1.0f;
            if (heroFootprintPx <= followerFootprintPx)
                return 1.0f;
            return followerFootprintPx / heroFootprintPx;
        }
    }
}
