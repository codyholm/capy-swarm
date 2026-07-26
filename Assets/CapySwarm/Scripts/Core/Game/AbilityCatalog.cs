using System.Collections.Generic;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public static class AbilityCatalog
    {
        // Snack Toss is the only offensive ability that throws a screen-crossing projectile (Thunder
        // Lash is a directional melee-range strike; Mud Puddle/Herd Roar are self-centred zones), so
        // its reach is tuned against the camera's own worst-case framing rather than an arbitrary
        // distance. The responsive "expand" camera fit pins the arena's design WIDTH on every phone,
        // so the visible half-width stays ~405 gameplay px on any aspect, while the half-height grows
        // with the phone's own aspect ratio. The furthest an enemy can sit and still be on screen is
        // therefore the corner of the tallest panel: ~826 px at the 9:16 design aspect, ~967 px on a
        // typical 19.5:9 phone, ~1028 px at 21:9, and ~1070 px at an extreme 22:9. The reach has to
        // clear the TALLEST of those, not the common case, or the throw still dies short on exactly
        // the phones that show the most arena.
        //
        // 1200 gameplay px clears every one of them with room to spare, so a snack thrown at an enemy
        // visible near the screen edge reliably reaches it instead of visibly vanishing partway there.
        // At the unchanged 360 px/s throw speed that is a 3.33s flight, comfortably inside the
        // shortest cooldown (4.0s), so a throw is never still in the air when the next one is due.
        public const float SnackTossReachPx = 1200f;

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
                        new AbilityTierDefinition { Tier = 1, Summary = "Throw 1 snack", CooldownSeconds = 4.5f, Damage = 1f, ProjectileCount = 1, ProjectileSpeed = 360f, ProjectileRangePx = SnackTossReachPx },
                        new AbilityTierDefinition { Tier = 2, Summary = "Faster throws", CooldownSeconds = 4.0f, Damage = 1f, ProjectileCount = 1, ProjectileSpeed = 360f, ProjectileRangePx = SnackTossReachPx },
                        new AbilityTierDefinition { Tier = 3, Summary = "Throw 2 snacks", StageName = "Snack Volley", CooldownSeconds = 4.0f, Damage = 1f, ProjectileCount = 2, ProjectileSpeed = 360f, ProjectileRangePx = SnackTossReachPx },
                        new AbilityTierDefinition { Tier = 4, Summary = "Harder hits", StageName = "Snack Volley", CooldownSeconds = 4.0f, Damage = 2f, ProjectileCount = 2, ProjectileSpeed = 360f, ProjectileRangePx = SnackTossReachPx },
                        new AbilityTierDefinition { Tier = 5, Summary = "Throw 3 snacks", StageName = "Buffet Barrage", CooldownSeconds = 4.0f, Damage = 2f, ProjectileCount = 3, ProjectileSpeed = 360f, MaxActiveEffects = 3, ProjectileRangePx = SnackTossReachPx },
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
                        new AbilityTierDefinition { Tier = 3, Summary = "Lasts longer", StageName = "Swamp Patch", CooldownSeconds = 10f, Radius = 88f, DurationSeconds = 5f, TickSeconds = 1.25f, Damage = 1f, MaxActiveEffects = 2 },
                        new AbilityTierDefinition { Tier = 4, Summary = "Slows enemies", StageName = "Swamp Patch", CooldownSeconds = 10f, Radius = 88f, DurationSeconds = 5f, TickSeconds = 1.25f, Damage = 1f, MaxActiveEffects = 2, SlowMultiplier = 0.75f },
                        new AbilityTierDefinition { Tier = 5, Summary = "3 active puddles", StageName = "Quagmire", CooldownSeconds = 10f, Radius = 88f, DurationSeconds = 6f, TickSeconds = 1.25f, Damage = 1f, MaxActiveEffects = 3, SlowMultiplier = 0.75f },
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
                        new AbilityTierDefinition { Tier = 3, Summary = "Longer range", StageName = "Storm Lash", CooldownSeconds = 5.2f, Range = 270f, Radius = 34f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 4, Summary = "Harder lash", StageName = "Storm Lash", CooldownSeconds = 5.2f, Range = 270f, Radius = 34f, Damage = 2f },
                        new AbilityTierDefinition { Tier = 5, Summary = "Second lash", StageName = "Twin Tempest", CooldownSeconds = 5.2f, Range = 270f, Radius = 34f, Damage = 2f, ExtraCastDelaySeconds = 0.18f },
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
                        new AbilityTierDefinition { Tier = 3, Summary = "Feeds every 5s", StageName = "Garden Patch", MaxActiveEffects = 1, Radius = 96f, PatchRelocateSeconds = 45f, PlayerFeedCooldownSeconds = 5f, TickSeconds = 3f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 4, Summary = "Bonus every other feed", StageName = "Garden Patch", MaxActiveEffects = 1, Radius = 96f, PatchRelocateSeconds = 45f, PlayerFeedCooldownSeconds = 5f, TickSeconds = 3f, Damage = 1f, EveryOtherFeedBonus = 1 },
                        new AbilityTierDefinition { Tier = 5, Summary = "Bigger lasting patch", StageName = "Grand Picnic", MaxActiveEffects = 1, Radius = 112f, PatchRelocateSeconds = 60f, PlayerFeedCooldownSeconds = 5f, TickSeconds = 3f, Damage = 1f, EveryOtherFeedBonus = 1 },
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
                        new AbilityTierDefinition { Tier = 3, Summary = "Faster recharge", StageName = "Bubble Wall", MaxCharges = 2, RechargeSeconds = 22f },
                        new AbilityTierDefinition { Tier = 4, Summary = "3 shield charges", StageName = "Bubble Wall", MaxCharges = 3, RechargeSeconds = 22f },
                        new AbilityTierDefinition { Tier = 5, Summary = "Break pop", StageName = "Fortress Pop", MaxCharges = 3, RechargeSeconds = 18f },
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
                        new AbilityTierDefinition { Tier = 3, Summary = "Faster pulse", StageName = "Battle Cry", CooldownSeconds = 11f, Radius = 135f, KnockbackDistance = 90f, Damage = 0f },
                        new AbilityTierDefinition { Tier = 4, Summary = "Shrinks enemies", StageName = "Battle Cry", CooldownSeconds = 11f, Radius = 135f, KnockbackDistance = 90f, Damage = 1f },
                        new AbilityTierDefinition { Tier = 5, Summary = "Stronger roar", StageName = "Stampede Roar", CooldownSeconds = 11f, Radius = 155f, KnockbackDistance = 125f, Damage = 1f },
                    },
                },
            };
    }
}
