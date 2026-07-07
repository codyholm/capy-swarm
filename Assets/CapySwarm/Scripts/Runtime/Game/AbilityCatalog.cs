using System.Collections.Generic;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public static class AbilityCatalog
    {
        public static readonly IReadOnlyDictionary<AbilityId, AbilityDefinition> Definitions
            = new Dictionary<AbilityId, AbilityDefinition>
            {
                [AbilityId.SnackToss] = new()
                {
                    Id = AbilityId.SnackToss,
                    Name = "Snack Toss",
                    Description = "Toss targeted snacks at nearby enemies.",
                    Category = AbilityCategory.Offensive,
                    MaxTier = 5,
                    Weight = 1.0f,
                    Tiers = new[]
                    {
                        new AbilityTierDefinition { Tier = 1, Summary = "Throw 1 snack", CooldownSeconds = 4.5f, Damage = 1f, ProjectileCount = 1, ProjectileSpeed = 360f },
                        new AbilityTierDefinition { Tier = 2, Summary = "Faster throws", CooldownSeconds = 4.0f, Damage = 1f, ProjectileCount = 1, ProjectileSpeed = 360f },
                        new AbilityTierDefinition { Tier = 3, Summary = "Throw 2 snacks", CooldownSeconds = 4.0f, Damage = 1f, ProjectileCount = 2, ProjectileSpeed = 360f },
                        new AbilityTierDefinition { Tier = 4, Summary = "Harder hits", CooldownSeconds = 4.0f, Damage = 2f, ProjectileCount = 2, ProjectileSpeed = 360f },
                        new AbilityTierDefinition { Tier = 5, Summary = "Throw 3 snacks", CooldownSeconds = 4.0f, Damage = 2f, ProjectileCount = 3, ProjectileSpeed = 360f, MaxActiveEffects = 3 },
                    },
                },
                [AbilityId.MudPuddle] = new()
                {
                    Id = AbilityId.MudPuddle,
                    Name = "Mud Puddle",
                    Description = "Drop damaging mud zones that slow enemies.",
                    Category = AbilityCategory.Offensive,
                    MaxTier = 5,
                    Weight = 1.0f,
                    Tiers = new[]
                    {
                        new AbilityTierDefinition { Tier = 1, Summary = "Drop damaging mud", CooldownSeconds = 10f, Radius = 72f, DurationSeconds = 4f, TickSeconds = 1.25f, Damage = 1f, MaxActiveEffects = 2 },
                        new AbilityTierDefinition { Tier = 2, Summary = "Larger puddle", CooldownSeconds = 10f, Radius = 88f, DurationSeconds = 4f, TickSeconds = 1.25f, Damage = 1f, MaxActiveEffects = 2 },
                        new AbilityTierDefinition { Tier = 3, Summary = "Lasts longer", CooldownSeconds = 10f, Radius = 88f, DurationSeconds = 5f, TickSeconds = 1.25f, Damage = 1f, MaxActiveEffects = 2 },
                        new AbilityTierDefinition { Tier = 4, Summary = "Slows enemies", CooldownSeconds = 10f, Radius = 88f, DurationSeconds = 5f, TickSeconds = 1.25f, Damage = 1f, MaxActiveEffects = 2, SlowMultiplier = 0.75f },
                        new AbilityTierDefinition { Tier = 5, Summary = "3 active puddles", CooldownSeconds = 10f, Radius = 88f, DurationSeconds = 6f, TickSeconds = 1.25f, Damage = 1f, MaxActiveEffects = 3, SlowMultiplier = 0.75f },
                    },
                },
                [AbilityId.ThunderLash] = new()
                {
                    Id = AbilityId.ThunderLash,
                    Name = "Thunder Lash",
                    Description = "Strike forward with a directional lightning lash.",
                    Category = AbilityCategory.Offensive,
                    MaxTier = 5,
                    Weight = 1.0f,
                    Tiers = new[]
                    {
                        new AbilityTierDefinition { Tier = 1, Summary = "Lash forward", CooldownSeconds = 6f, Range = 220f, Radius = 34f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 2, Summary = "Faster lash", CooldownSeconds = 5.2f, Range = 220f, Radius = 34f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 3, Summary = "Longer range", CooldownSeconds = 5.2f, Range = 270f, Radius = 34f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 4, Summary = "Harder lash", CooldownSeconds = 5.2f, Range = 270f, Radius = 34f, Damage = 2f },
                        new AbilityTierDefinition { Tier = 5, Summary = "Second lash", CooldownSeconds = 5.2f, Range = 270f, Radius = 34f, Damage = 2f, ExtraCastDelaySeconds = 0.18f },
                    },
                },
                [AbilityId.PicnicPatch] = new()
                {
                    Id = AbilityId.PicnicPatch,
                    Name = "Picnic Patch",
                    Description = "Create a feeding patch that harms enemies.",
                    Category = AbilityCategory.Support,
                    MaxTier = 5,
                    Weight = 1.0f,
                    Tiers = new[]
                    {
                        new AbilityTierDefinition { Tier = 1, Summary = "Feed every 8s", MaxActiveEffects = 1, Radius = 80f, PatchRelocateSeconds = 30f, PlayerFeedCooldownSeconds = 8f, TickSeconds = 3f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 2, Summary = "Larger patch", MaxActiveEffects = 1, Radius = 96f, PatchRelocateSeconds = 30f, PlayerFeedCooldownSeconds = 8f, TickSeconds = 3f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 3, Summary = "Feeds every 5s", MaxActiveEffects = 1, Radius = 96f, PatchRelocateSeconds = 45f, PlayerFeedCooldownSeconds = 5f, TickSeconds = 3f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 4, Summary = "Bonus every other feed", MaxActiveEffects = 1, Radius = 96f, PatchRelocateSeconds = 45f, PlayerFeedCooldownSeconds = 5f, TickSeconds = 3f, Damage = 1f, EveryOtherFeedBonus = 1 },
                        new AbilityTierDefinition { Tier = 5, Summary = "Bigger lasting patch", MaxActiveEffects = 1, Radius = 112f, PatchRelocateSeconds = 60f, PlayerFeedCooldownSeconds = 5f, TickSeconds = 3f, Damage = 1f, EveryOtherFeedBonus = 1 },
                    },
                },
                [AbilityId.BubbleGuard] = new()
                {
                    Id = AbilityId.BubbleGuard,
                    Name = "Bubble Guard",
                    Description = "Store shield charges that absorb danger.",
                    Category = AbilityCategory.Defensive,
                    MaxTier = 5,
                    Weight = 1.0f,
                    Tiers = new[]
                    {
                        new AbilityTierDefinition { Tier = 1, Summary = "1 shield charge", MaxCharges = 1, RechargeSeconds = 30f },
                        new AbilityTierDefinition { Tier = 2, Summary = "2 shield charges", MaxCharges = 2, RechargeSeconds = 25f },
                        new AbilityTierDefinition { Tier = 3, Summary = "Faster recharge", MaxCharges = 2, RechargeSeconds = 22f },
                        new AbilityTierDefinition { Tier = 4, Summary = "3 shield charges", MaxCharges = 3, RechargeSeconds = 22f },
                        new AbilityTierDefinition { Tier = 5, Summary = "Break pop", MaxCharges = 3, RechargeSeconds = 18f },
                    },
                },
                [AbilityId.HerdRoar] = new()
                {
                    Id = AbilityId.HerdRoar,
                    Name = "Herd Roar",
                    Description = "Pulse outward to shove enemies away.",
                    Category = AbilityCategory.Defensive,
                    MaxTier = 5,
                    Weight = 1.0f,
                    Tiers = new[]
                    {
                        new AbilityTierDefinition { Tier = 1, Summary = "Push enemies back", CooldownSeconds = 14f, Radius = 110f, KnockbackDistance = 90f, Damage = 0f },
                        new AbilityTierDefinition { Tier = 2, Summary = "Larger pulse", CooldownSeconds = 14f, Radius = 135f, KnockbackDistance = 90f, Damage = 0f },
                        new AbilityTierDefinition { Tier = 3, Summary = "Faster pulse", CooldownSeconds = 11f, Radius = 135f, KnockbackDistance = 90f, Damage = 0f },
                        new AbilityTierDefinition { Tier = 4, Summary = "Shrinks enemies", CooldownSeconds = 11f, Radius = 135f, KnockbackDistance = 90f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 5, Summary = "Stronger roar", CooldownSeconds = 11f, Radius = 155f, KnockbackDistance = 125f, Damage = 1f },
                    },
                },
            };
    }
}
