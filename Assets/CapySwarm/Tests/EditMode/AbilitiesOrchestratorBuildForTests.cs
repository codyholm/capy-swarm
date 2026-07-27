namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.Reflection;
    using UnityEngine;
    using UnityEngine.Rendering;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// EditMode coverage for <see cref="AbilitiesOrchestrator.BuildFor"/> that doesn't need a loaded
    /// scene: constructing a minimal <see cref="GameContext"/> by hand is enough to prove the
    /// RNG wiring end-to-end (the ~19 per-callback behavioral tests that DO need live scene objects
    /// live in PlayMode — see AbilitiesOrchestratorWiringTests).
    /// </summary>
    [TestSuite]
    public class AbilitiesOrchestratorBuildForTests
    {
        [TestCase]
        public void BuildFor_WiresContextRng_ToDemoRngSharedWhenInitialized()
        {
            DemoRng.Reset();
            try
            {
                DemoRng.Initialize(7);

                var ctx = new GameContext { State = new RoundState() };
                var orchestrator = new AbilitiesOrchestrator();
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AssertThat(ctx.Abilities).IsNotNull();
                AssertThat(ReferenceEquals(ctx.Abilities.EffectContext.Rng, DemoRng.Shared)).IsTrue();
            }
            finally
            {
                DemoRng.Reset();
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void BuildFor_DoesNotThrow_WithNoLivePlayerOrBotManager()
        {
            // The silent-no-op trap runs both ways: a callback wired against a null-heavy context must
            // degrade to a safe no-op rather than throwing, since GameController itself constructs a
            // fresh GameContext before PlayerHerd/BotManager/Pickups are assigned.
            var ctx = new GameContext { State = new RoundState() };
            var orchestrator = new AbilitiesOrchestrator();

            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AssertThat(ctx.Abilities).IsNotNull();
                AssertThat(ctx.Abilities.EffectContext.GetBotSnapshots()).IsNotNull();
                AssertVector2(ctx.Abilities.EffectContext.GetPlayerLeaderPosition()).IsEqual(Vector2.zero);
            }
            finally
            {
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void BuildFor_DemoModeWithGraphicsDevice_EnablesVisualNodes()
        {
            try
            {
                DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => "--demo");
                var ctx = new GameContext { State = new RoundState() };
                var orchestrator = new AbilitiesOrchestrator(() => GraphicsDeviceType.Metal);
                AssertThat(DemoMode.IsEnabled()).IsTrue();

                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AssertThat(ctx.Abilities.EffectContext.CreateVisualEffectNodes).IsTrue();
            }
            finally
            {
                DemoMode.ArgsProvider = null;
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void BuildFor_NullGraphicsDevice_DisablesVisualNodes()
        {
            var ctx = new GameContext { State = new RoundState() };
            var orchestrator = new AbilitiesOrchestrator(() => GraphicsDeviceType.Null);

            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AssertThat(ctx.Abilities.EffectContext.CreateVisualEffectNodes).IsFalse();
            }
            finally
            {
                CleanUpEffectsContainer();
            }
        }

        // ==================== belt-and-suspenders: Tick's own Mode guard ====================

        [TestCase]
        public void Tick_InArcadeMode_NeverTicksAbilities_EvenIfATierWasSomehowSet()
        {
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Arcade } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                // Equip the ability the SAME way Endless would (Apply + OnAbilityTierChanged), so it is
                // genuinely active/tickable — then prove the Arcade guard blocks the tick that WOULD
                // otherwise happen (a bare SetAbilityTier grant wouldn't tick regardless, a false positive).
                AbilityChoiceSystem.Apply(ctx.State, AbilityId.SnackToss);
                ctx.Abilities.OnAbilityTierChanged(AbilityId.SnackToss, AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss));
                ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState);
                float initialCooldown = runtimeState.CooldownRemaining; // snapshot as a float (runtimeState is a live ref)

                orchestrator.Tick(ctx, 5f); // large dt — would drain the cooldown if the Arcade guard let it tick

                AssertFloat(runtimeState.CooldownRemaining).IsEqual(initialCooldown); // guard blocked the tick
            }
            finally
            {
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void Tick_InEndlessMode_StillTicksAbilities()
        {
            // Positive control for the SF2 Tick guard: in Endless a properly-equipped ability's cooldown
            // MUST still tick down (the guard doesn't regress the normal path). Uses AbilityChoiceSystem.
            // Apply + OnAbilityTierChanged — the same equip path the existing AbilitySystemTests use — so
            // the ability is actually active/tickable (a bare SetAbilityTier grant is not).
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                AbilityChoiceSystem.Apply(ctx.State, AbilityId.SnackToss);
                ctx.Abilities.OnAbilityTierChanged(AbilityId.SnackToss, AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss));
                ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState);
                float initialCooldown = runtimeState.CooldownRemaining; // snapshot as a float (runtimeState is a live ref)

                orchestrator.Tick(ctx, 1.25f);

                AssertFloat(runtimeState.CooldownRemaining).IsEqual(initialCooldown - 1.25f);
            }
            finally
            {
                CleanUpEffectsContainer();
            }
        }

        // ==================== shared AbilityEffectPool reordering bug ====================

        [TestCase]
        public void BuildFor_SecondRound_AfterASelfReleasedEffectInstance_DoesNotThrow()
        {
            // Same root-cause bug the DefeatBurst pool review found, shared by this class's own
            // _effectPool (identical AbilityEffectPool type, identical destroy-container-then-reset
            // pattern): the OLD BuildFor called ReleaseAll() AFTER DestroyImmediate-ing _effectsContainer,
            // which left any already-self-released instance's now-destroyed reference sitting in the
            // pool's _inactive stack forever -- the next round's first Acquire from that stack would
            // then throw MissingReferenceException. Nothing rents from _effectPool through any PUBLIC
            // AbilitiesOrchestrator API yet (visual renting isn't wired up -- see the class doc),
            // so this reaches the private pool via reflection (the project's established
            // private-member test convention) to prove BuildFor's own reordering fix holds too.
            var ctx = new GameContext { State = new RoundState() };
            var orchestrator = new AbilitiesOrchestrator();
            var template = new GameObject("EffectTemplate");
            template.SetActive(false);
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                var pool = GetEffectPool(orchestrator);

                var instance = pool.Acquire(template, Vector3.zero, Quaternion.identity);
                pool.Release(instance); // self-released into _inactive, still parented under round 1's container.

                NUnit.Framework.Assert.DoesNotThrow(
                    () => orchestrator.BuildFor(ctx, new CollisionsOrchestrator()),
                    "BuildFor's second-round teardown must not choke on a pool holding a self-released instance from round 1.");

                var poolAfterRebuild = GetEffectPool(orchestrator);
                GameObject second = null;
                NUnit.Framework.Assert.DoesNotThrow(
                    () => second = poolAfterRebuild.Acquire(template, Vector3.zero, Quaternion.identity),
                    "the first Acquire of round 2 must return a live instance, not a destroyed one from round 1.");
                NUnit.Framework.Assert.IsNotNull(second);
                NUnit.Framework.Assert.IsTrue(second.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(template);
                CleanUpEffectsContainer();
            }
        }

        // ==================== composable player-speed effects ====================

        [TestCase]
        public void GrantTimedPlayerSpeedBuff_DoesNotApplyUntilOrchestratorTick()
        {
            var playerHerd = BuildPlayerHerd();
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless }, PlayerHerd = playerHerd };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.PicnicPatch, 1.15f, 4f);

                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(100f);

                orchestrator.Tick(ctx, 0f);

                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(115f);
            }
            finally
            {
                Object.DestroyImmediate(playerHerd.gameObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OverlappingPlayerSpeedEffects_StrongestWinsThenWeakerResumesInEitherGrantOrder(
            bool picnicFirst)
        {
            var playerHerd = BuildPlayerHerd();
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless }, PlayerHerd = playerHerd };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                if (picnicFirst)
                {
                    ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.PicnicPatch, 1.15f, 4f);
                    ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.HerdRoar, 1.4f, 2f);
                }
                else
                {
                    ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.HerdRoar, 1.4f, 2f);
                    ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.PicnicPatch, 1.15f, 4f);
                }

                orchestrator.Tick(ctx, 0f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(140f);

                orchestrator.Tick(ctx, 2f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(115f);

                orchestrator.Tick(ctx, 2f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(100f);
            }
            finally
            {
                Object.DestroyImmediate(playerHerd.gameObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void RefreshingPicnicSource_DoesNotExtendHerdRoarSource()
        {
            var playerHerd = BuildPlayerHerd();
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless }, PlayerHerd = playerHerd };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.PicnicPatch, 1.15f, 4f);
                ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.HerdRoar, 1.4f, 2f);
                orchestrator.Tick(ctx, 0f);
                orchestrator.Tick(ctx, 1f);

                ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.PicnicPatch, 1.2f, 4f);
                orchestrator.Tick(ctx, 1f);

                NUnit.Framework.Assert.That(
                    playerHerd.EffectiveMoveSpeedPx,
                    NUnit.Framework.Is.EqualTo(120f).Within(0.001f));
                orchestrator.Tick(ctx, 2.5f);
                NUnit.Framework.Assert.That(
                    playerHerd.EffectiveMoveSpeedPx,
                    NUnit.Framework.Is.EqualTo(120f).Within(0.001f));
                orchestrator.Tick(ctx, 0.5f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(100f);
            }
            finally
            {
                Object.DestroyImmediate(playerHerd.gameObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void TierFiveHerdRoar_GrantDuringAbilityTick_ReceivesItsFullTwoSecondDuration()
        {
            var playerHerd = BuildPlayerHerd();
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless }, PlayerHerd = playerHerd };
            var orchestrator = new AbilitiesOrchestrator(() => GraphicsDeviceType.Null);
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                AbilityRuntimeState runtimeState = EquipTierFiveHerdRoar(ctx);
                runtimeState.CooldownRemaining = 0f;

                orchestrator.Tick(ctx, 0.25f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(140f);

                orchestrator.Tick(ctx, 1.75f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(140f);

                orchestrator.Tick(ctx, 0.25f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(100f);
            }
            finally
            {
                Object.DestroyImmediate(playerHerd.gameObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void Tick_GameOver_ResetsEffectsWithoutCastingAReadyHerdRoar()
        {
            var playerHerd = BuildPlayerHerd();
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless }, PlayerHerd = playerHerd };
            var orchestrator = new AbilitiesOrchestrator(() => GraphicsDeviceType.Null);
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.PicnicPatch, 1.15f, 10f);
                orchestrator.Tick(ctx, 0f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(115f);

                AbilityRuntimeState runtimeState = EquipTierFiveHerdRoar(ctx);
                runtimeState.CooldownRemaining = 0f;
                ctx.State.IsGameOver = true;

                orchestrator.Tick(ctx, 0.25f);

                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(100f);
                AssertFloat(runtimeState.CooldownRemaining).IsEqual(0f);
            }
            finally
            {
                Object.DestroyImmediate(playerHerd.gameObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void BuildFor_SecondRound_ClearsAPlayerSpeedEffectFromTheReusedHerd()
        {
            var playerHerd = BuildPlayerHerd();
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless }, PlayerHerd = playerHerd };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.HerdRoar, 1.4f, 2f);
                orchestrator.Tick(ctx, 0f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(140f);

                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(100f);
            }
            finally
            {
                Object.DestroyImmediate(playerHerd.gameObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void BuildFor_GardenSpawn_ClearCandidateSpawnsFood()
        {
            var candidate = new Vector2(500f, 500f);
            GameObject poolObject = null;
            try
            {
                var ctx = BuildGardenContext(maxFoodCount: 10, out poolObject);
                var orchestrator = new AbilitiesOrchestrator(() => GraphicsDeviceType.Null);
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AbilityPickupSpawnAttemptResult result =
                    ctx.Abilities.EffectContext.TrySpawnPickup(candidate, PickupType.Food);

                AssertThat(result).IsEqual(AbilityPickupSpawnAttemptResult.Spawned);
                AssertInt(ctx.Pickups.ActiveCount(PickupType.Food)).IsEqual(1);
                AssertVector2(ctx.Pickups.Active[0].PositionPx).IsEqual(candidate);
            }
            finally
            {
                if (poolObject != null)
                    Object.DestroyImmediate(poolObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void BuildFor_GardenSpawn_InvalidCandidateDoesNotSpawn()
        {
            var candidate = new Vector2(500f, 500f);
            GameObject poolObject = null;
            try
            {
                var ctx = BuildGardenContext(
                    maxFoodCount: 10,
                    out poolObject,
                    new ObstacleConfig { X = candidate.x, Y = candidate.y, Radius = 100f });
                var orchestrator = new AbilitiesOrchestrator(() => GraphicsDeviceType.Null);
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AbilityPickupSpawnAttemptResult result =
                    ctx.Abilities.EffectContext.TrySpawnPickup(candidate, PickupType.Food);

                AssertThat(result).IsEqual(AbilityPickupSpawnAttemptResult.InvalidPlacement);
                AssertInt(ctx.Pickups.ActiveCount(PickupType.Food)).IsEqual(0);
            }
            finally
            {
                if (poolObject != null)
                    Object.DestroyImmediate(poolObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void BuildFor_GardenSpawn_AtCapacitySkipsValidationAndSpawn()
        {
            var candidate = new Vector2(500f, 500f);
            GameObject poolObject = null;
            try
            {
                // The candidate is deliberately blocked. AtCapacity therefore proves the receiver
                // checks the cap before geometry; InvalidPlacement would expose reversed ordering.
                var ctx = BuildGardenContext(
                    maxFoodCount: 0,
                    out poolObject,
                    new ObstacleConfig { X = candidate.x, Y = candidate.y, Radius = 100f });
                var orchestrator = new AbilitiesOrchestrator(() => GraphicsDeviceType.Null);
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AbilityPickupSpawnAttemptResult result =
                    ctx.Abilities.EffectContext.TrySpawnPickup(candidate, PickupType.Food);

                AssertThat(result).IsEqual(AbilityPickupSpawnAttemptResult.AtCapacity);
                AssertInt(ctx.Pickups.ActiveCount(PickupType.Food)).IsEqual(0);
            }
            finally
            {
                if (poolObject != null)
                    Object.DestroyImmediate(poolObject);
                CleanUpEffectsContainer();
            }
        }

        private static AbilityRuntimeState EquipTierFiveHerdRoar(GameContext ctx)
        {
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(ctx.State, AbilityId.HerdRoar);

            int tier = AbilityChoiceSystem.GetTier(ctx.State, AbilityId.HerdRoar);
            ctx.Abilities.OnAbilityTierChanged(AbilityId.HerdRoar, tier);
            AssertThat(ctx.Abilities.TryGetRuntimeState(AbilityId.HerdRoar, out var runtimeState)).IsTrue();
            return runtimeState;
        }

        private static HerdView BuildPlayerHerd()
        {
            var go = new GameObject("PlayerHerd");
            var view = go.AddComponent<HerdView>();
            view.SetMoveSpeedPx(100f); // forces EnsureInitialized + gives EffectiveMoveSpeedPx a known base to assert the multiplier against
            return view;
        }

        private static GameContext BuildGardenContext(
            int maxFoodCount,
            out GameObject poolObject,
            params ObstacleConfig[] obstacles)
        {
            poolObject = new GameObject("GardenSpawnTestPool");
            var pool = poolObject.AddComponent<PickupPool>();

            var foodTemplateObject = new GameObject("FoodTemplate");
            foodTemplateObject.transform.SetParent(poolObject.transform);
            var foodTemplate = foodTemplateObject.AddComponent<Pickup>();
            foodTemplateObject.SetActive(false);
            pool.Configure(foodTemplate, coinPrefab: null, shieldPrefab: null, energyPrefab: null);

            var arenaConfig = new ArenaConfig
            {
                Id = ArenaId.Mall,
                Width = 1000f,
                Height = 1000f,
                MaxFoodCount = maxFoodCount,
                ObstacleConfigs = new List<ObstacleConfig>(obstacles),
            };

            return new GameContext
            {
                Pickups = pool,
                UsePhysicsObstacles = true,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ArenaConfig = arenaConfig,
                },
            };
        }

        private static AbilityEffectPool GetEffectPool(AbilitiesOrchestrator orchestrator)
        {
            var field = typeof(AbilitiesOrchestrator).GetField("_effectPool", BindingFlags.NonPublic | BindingFlags.Instance);
            AssertThat(field).IsNotNull();
            return (AbilityEffectPool)field.GetValue(orchestrator);
        }

        private static void CleanUpEffectsContainer()
        {
            var leftover = GameObject.Find("AbilityEffects");
            if (leftover != null)
                Object.DestroyImmediate(leftover);
        }
    }
}
