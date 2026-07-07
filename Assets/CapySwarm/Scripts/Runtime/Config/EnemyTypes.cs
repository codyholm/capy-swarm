using System.Collections.Generic;
using CapySwarm.Types;

namespace CapySwarm.Config
{
    public static class EnemyTypes
    {
        public static readonly Dictionary<EnemyType, EnemyTypeConfig> Configs = new()
        {
            // Default enemy formation is tuned for capy proportions; most enemy silhouettes are wider,
            // so we give each enemy an explicit profile to reduce within-herd stacking.

            [EnemyType.Hedgehog] = new()
            {
                Type = EnemyType.Hedgehog,
                SideFacesRight = false,
                Formation = new() { TemplateId = FormationTemplateId.Legacy3Flank, RowSpacingMult = 0.44f, LateralSpacingMult = 1.45f },
            },

            [EnemyType.Koala] = new()
            {
                Type = EnemyType.Koala,
                SideFacesRight = false,
                Formation = new() { TemplateId = FormationTemplateId.Trailing3, RowSpacingMult = 0.58f, LateralSpacingMult = 1.85f },
            },

            [EnemyType.Beaver] = new()
            {
                Type = EnemyType.Beaver,
                SideFacesRight = false,
                Formation = new() { TemplateId = FormationTemplateId.Trailing3, RowSpacingMult = 0.55f, LateralSpacingMult = 1.75f },
            },

            [EnemyType.RedPanda] = new()
            {
                Type = EnemyType.RedPanda,
                SideFacesRight = false,
                Formation = new() { TemplateId = FormationTemplateId.Trailing3, RowSpacingMult = 0.52f, LateralSpacingMult = 1.70f },
            },

            // Larger/wider silhouettes benefit from trailing-only front rows + wider lane/row spacing.
            [EnemyType.Otter] = new()
            {
                Type = EnemyType.Otter,
                SideFacesRight = false,
                Formation = new() { TemplateId = FormationTemplateId.Trailing3, RowSpacingMult = 0.72f, LateralSpacingMult = 2.20f },
            },
            [EnemyType.Bear] = new()
            {
                Type = EnemyType.Bear,
                SideFacesRight = false,
                Formation = new() { TemplateId = FormationTemplateId.Trailing3, RowSpacingMult = 0.80f, LateralSpacingMult = 2.35f },
            },
            [EnemyType.Lion] = new()
            {
                Type = EnemyType.Lion,
                SideFacesRight = false,
                Formation = new() { TemplateId = FormationTemplateId.Trailing3, RowSpacingMult = 0.75f, LateralSpacingMult = 2.25f },
            },
            [EnemyType.Tiger] = new()
            {
                Type = EnemyType.Tiger,
                SideFacesRight = false,
                Formation = new() { TemplateId = FormationTemplateId.Trailing3, RowSpacingMult = 0.72f, LateralSpacingMult = 2.15f },
            },
            [EnemyType.Zebra] = new()
            {
                Type = EnemyType.Zebra,
                SideFacesRight = false,
                Formation = new() { TemplateId = FormationTemplateId.Trailing3, RowSpacingMult = 0.68f, LateralSpacingMult = 2.05f },
            },
        };

        public static EnemyTypeConfig GetConfig(EnemyType type)
            => Configs.TryGetValue(type, out var config) ? config : new() { Type = type };

        public static bool SideFacesRight(EnemyType type)
            => GetConfig(type).SideFacesRight;
    }
}
