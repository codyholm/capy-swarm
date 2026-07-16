namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class AbilitiesOrchestratorSpawnProtectionTests
    {
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    Object.DestroyImmediate(_spawned[i]);
            }

            _spawned.Clear();
        }

        [Test]
        public void SnapshotsOmitProtectedBots_AndSnackTargetsNearestUnprotectedBot()
        {
            var manager = BuildBotManager();
            var protectedNear = SpawnBot(manager, new Vector2(36f, 0f), size: 5);
            var unprotectedFar = SpawnBot(manager, new Vector2(180f, 0f), size: 5);
            unprotectedFar.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds);
            var ctx = BuildAbilityContext(manager);

            IReadOnlyList<AbilityBotSnapshot> snapshots = ctx.Abilities.EffectContext.GetBotSnapshots();

            Assert.AreEqual(1, snapshots.Count, "protected bots must not enter ability target scans");
            Assert.AreEqual(1, snapshots[0].Handle.Index, "the remaining snapshot must retain its manager handle");

            int protectedSizeBefore = protectedNear.TotalSize;
            int unprotectedSizeBefore = unprotectedFar.TotalSize;
            GrantAbility(ctx, AbilityId.SnackToss);

            ctx.Abilities.Tick(4.5f); // acquire the nearest eligible target and launch
            ctx.Abilities.Tick(0.1f); // projectile reaches the protected nearer bot
            Assert.AreEqual(0, unprotectedSizeBefore - unprotectedFar.TotalSize,
                "crossing a protected bot must not terminate the projectile");

            ctx.Abilities.Tick(0.4f); // projectile reaches the farther eligible bot

            Assert.AreEqual(protectedSizeBefore, protectedNear.TotalSize);
            Assert.AreEqual(unprotectedSizeBefore - 1, unprotectedFar.TotalSize,
                "Snack Toss must acquire and collide with the nearest unprotected bot");
        }

        [Test]
        public void StoredHandle_CannotMutateRespawnProtectedBot_AndAllReceiversResumeAtExactExpiry()
        {
            var manager = BuildBotManager();
            var bot = SpawnBot(manager, new Vector2(120f, 120f), size: 6);
            bot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds);
            var ctx = BuildAbilityContext(manager);
            AbilityEffectContext effects = ctx.Abilities.EffectContext;
            AbilityBotHandle storedHandle = effects.GetBotSnapshots()[0].Handle;

            manager.RespawnBot(bot, Vector2.zero);
            Assert.IsTrue(bot.IsSpawnProtected, "the reused bot must begin a fresh protection window");
            Assert.AreEqual(0, effects.GetBotSnapshots().Count,
                "a respawn-protected bot must disappear from fresh target scans even when an old handle exists");

            int protectedSize = bot.TotalSize;
            Vector2 protectedPosition = bot.LeaderPosition;
            float protectedSpeed = bot.EffectiveMoveSpeedPx;
            Vector2 nudgeTarget = protectedPosition + new Vector2(25f, 0f);

            AssertReceiversDoNotMutate(effects, storedHandle, bot, protectedSize, protectedPosition, protectedSpeed, nudgeTarget);

            bot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds - 0.01f);
            Assert.IsTrue(bot.IsSpawnProtected);
            AssertReceiversDoNotMutate(effects, storedHandle, bot, protectedSize, protectedPosition, protectedSpeed, nudgeTarget);

            bot.TickSpawnProtection(0.01f);
            Assert.IsFalse(bot.IsSpawnProtected, "protection must expire exactly at the configured duration");
            Assert.AreEqual(1, effects.GetBotSnapshots().Count,
                "fresh target scans must resume at exact protection expiry");

            effects.DamageBotHerd(storedHandle, 1, AbilityId.ThunderLash, bot.LeaderPosition);
            Assert.AreEqual(protectedSize - 1, bot.TotalSize, "damage must resume on exact expiry");

            effects.NudgeBotHerd(storedHandle, nudgeTarget);
            Assert.AreEqual(nudgeTarget, bot.LeaderPosition, "knockback must resume on exact expiry");

            effects.SetBotSpeedMultiplier(storedHandle, 0.5f);
            Assert.AreEqual(protectedSpeed * 0.5f, bot.EffectiveMoveSpeedPx, 0.001f,
                "per-bot slowing must resume on exact expiry");

            effects.GrantTimedBotStagger(storedHandle, 0.25f, 1f);
            Assert.AreEqual(protectedSpeed * 0.25f, bot.EffectiveMoveSpeedPx, 0.001f,
                "stored-handle stagger delivery must resume on exact expiry");
        }

        private static void AssertReceiversDoNotMutate(
            AbilityEffectContext effects,
            AbilityBotHandle handle,
            HerdView bot,
            int expectedSize,
            Vector2 expectedPosition,
            float expectedSpeed,
            Vector2 nudgeTarget)
        {
            effects.DamageBotHerd(handle, 1, AbilityId.ThunderLash, bot.LeaderPosition);
            effects.NudgeBotHerd(handle, nudgeTarget);
            effects.SetBotSpeedMultiplier(handle, 0.5f);
            effects.GrantTimedBotStagger(handle, 0.25f, 1f);

            Assert.AreEqual(expectedSize, bot.TotalSize, "damage must reject a protected stored handle");
            Assert.AreEqual(expectedPosition, bot.LeaderPosition, "nudge must reject a protected stored handle");
            Assert.AreEqual(expectedSpeed, bot.EffectiveMoveSpeedPx, 0.001f,
                "slow and stagger must reject a protected stored handle");
        }

        private GameContext BuildAbilityContext(BotManager manager)
        {
            var ctx = new GameContext
            {
                BotManager = manager,
                BoundsUnits = ArenaDefinition.DefaultWorldBoundsUnits,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ArenaConfig = new ArenaConfig
                    {
                        Id = ArenaId.Mall,
                        Width = 9720f,
                        Height = 9720f,
                        ObstacleConfigs = new List<ObstacleConfig>(),
                    },
                },
            };

            var orchestrator = new AbilitiesOrchestrator(() => GraphicsDeviceType.Null);
            orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
            var effects = GameObject.Find("AbilityEffects");
            if (effects != null)
                _spawned.Add(effects);
            return ctx;
        }

        private BotManager BuildBotManager()
        {
            var botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            Assert.IsNotNull(botPrefab, $"Bot prefab not found at {BotPrefabPath}.");
            var container = new GameObject("Bots");
            _spawned.Add(container);
            var manager = new BotManager(
                botPrefab,
                container.transform,
                (_, _, _, _) => new Vector2(500f, 500f));
            manager.SetBoundsUnits(ArenaDefinition.DefaultWorldBoundsUnits);
            return manager;
        }

        private static HerdView SpawnBot(BotManager manager, Vector2 positionPx, int size)
        {
            manager.SpawnBotAt(positionPx, 1f, 1f, EnemyType.Hedgehog);
            HerdView bot = manager.Bots[manager.Count - 1];
            while (bot.TotalSize > size && bot.FollowerCount > 0)
                bot.Shrink(1);
            while (bot.TotalSize < size)
                bot.Grow(1);
            return bot;
        }

        private static void GrantAbility(GameContext ctx, AbilityId id)
        {
            AbilityChoiceSystem.Apply(ctx.State, id);
            ctx.Abilities.OnAbilityTierChanged(id, AbilityChoiceSystem.GetTier(ctx.State, id));
        }
    }
}
