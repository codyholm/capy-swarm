using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CapySwarm.Game;
using CapySwarm.Game.Abilities;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Types;

namespace CapySwarm.Tests
{
    /// <summary>
    /// The ~19 per-callback integration tests for this wiring (21 ctor
    /// params = Rng + 19 delegates + the CreateVisualEffectNodes flag). Each test loads the real Game
    /// scene (mirrors PlayModeSmokeTests' bootstrap pattern), reaches the live
    /// <see cref="AbilityEffectContext"/> via <c>GameController.Context.Abilities.EffectContext</c>
    /// (the exposed wiring the orchestrator built for real), invokes ONE callback directly, and asserts
    /// the OBSERVABLE effect. This is deliberately direct callback invocation rather than forcing a full
    /// ability cast through the pure rules — the risk these tests guard against is a callback silently
    /// resolving to its safe no-op default ("ability casts, nothing happens" — no exception, no signal),
    /// which forcing a cast through AbilitySystem would not reliably distinguish from a real bug.
    /// </summary>
    [TestFixture]
    public sealed class AbilitiesOrchestratorWiringTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private GameController _controller;
        private GameContext _ctx;
        private AbilityEffectContext _context;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null; // let GameController.Start() run (StartRound bootstraps the round).

            _controller = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(_controller, "the loaded Game scene must contain a GameController.");
            _ctx = _controller.Context;
            Assert.IsNotNull(_ctx?.Abilities, "AbilitiesOrchestrator.BuildFor must wire an AbilitySystem by Start().");
            _ctx.BotManager.TickSpawnProtections(GameConstants.EnemyActivationProtectionSeconds);
            _context = _ctx.Abilities.EffectContext;
            Assert.IsNotNull(_context, "AbilitySystem must expose the AbilityEffectContext it was built with.");

            CapyTestLog.Enable();
            DemoReport.Enable("ability-wiring-test-report.json"); // Write() is never called; no file touched.
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Time.timeScale is a global engine setting, not scene-scoped — an assertion failure mid
            // pause test must not bleed timeScale=0 into every later test in the same batch run.
            Time.timeScale = 1f;

            CapyTestLog.Disable();
            DemoReport.Enable(null);

            var leftoverEffects = GameObject.Find("AbilityEffects");
            if (leftoverEffects != null)
                Object.Destroy(leftoverEffects);

            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);
        }

        // ==================== 1-3: pre-existing player reads (regression coverage) ====================

        [UnityTest]
        public IEnumerator GetPlayerLeaderPosition_ReflectsLivePlayerHerdPosition()
        {
            var moved = new Vector2(123f, 456f);
            _controller.PlayerHerd.SetLeaderPosition(moved);

            Assert.AreEqual(moved, _context.GetPlayerLeaderPosition());
            yield break;
        }

        [UnityTest]
        public IEnumerator GetPlayerDirection_ReflectsLivePlayerDirection()
        {
            _controller.PlayerHerd.SetDirectionGameplay(new Vector2(1f, 0f));

            Assert.AreEqual(new Vector2(1f, 0f), _context.GetPlayerDirection());
            yield break;
        }

        [UnityTest]
        public IEnumerator GetPlayerHerdSize_ReflectsLivePlayerTotalSize()
        {
            int before = _context.GetPlayerHerdSize();
            _controller.PlayerHerd.Grow(2);

            Assert.AreEqual(before + 2, _context.GetPlayerHerdSize());
            Assert.AreEqual(_controller.PlayerHerd.TotalSize, _context.GetPlayerHerdSize());
            yield break;
        }

        [UnityTest]
        public IEnumerator GetCurrentBattleScore_MatchesGameConstantsCalculateScore()
        {
            int expected = GameConstants.CalculateScore(_ctx.State.MaxHerdSize, _ctx.State.BotsDefeated);
            Assert.AreEqual(expected, _context.GetCurrentBattleScore());
            yield break;
        }

        // ==================== 4-5: bot snapshot / segment resolution ====================

        [UnityTest]
        public IEnumerator GetBotSnapshots_ReturnsOnlyVisibleBots()
        {
            var bots = _ctx.BotManager.Bots;
            Assert.Greater(bots.Count, 0, "round bootstrap must spawn at least one initial bot.");

            int visibleBefore = _context.GetBotSnapshots().Count;
            Assert.AreEqual(bots.Count, visibleBefore, "every freshly-spawned bot starts Visible.");

            bots[0].Visible = false;
            int visibleAfter = _context.GetBotSnapshots().Count;
            Assert.AreEqual(visibleBefore - 1, visibleAfter, "hiding a bot must exclude it from GetBotSnapshots.");
            yield break;
        }

        [UnityTest]
        public IEnumerator CopyBotSegmentPositions_CopiesResolvedBotSegments()
        {
            var snapshot = _context.GetBotSnapshots()[0];
            var buffer = new List<Vector2>();

            _context.CopyBotSegmentPositions(snapshot.Handle, buffer);

            Assert.IsNotEmpty(buffer, "a resolved bot handle must yield its segment positions.");
            Assert.AreEqual(snapshot.LeaderPosition, buffer[0], "the first copied segment must be the bot's leader position.");
            yield break;
        }

        // ==================== 6: effect-node parenting ====================

        [UnityTest]
        public IEnumerator AddEffectNode_ParentsNodeUnderEffectsContainerAndAcceptsNull()
        {
            Assert.DoesNotThrow(() => _context.AddEffectNode(null));

            var probe = new GameObject("AddEffectNodeProbe");
            _context.AddEffectNode(probe);

            Assert.IsNotNull(probe.transform.parent, "AddEffectNode must parent a non-null node under the round's effects container.");
            Assert.AreEqual("AbilityEffects", probe.transform.parent.name);

            Object.Destroy(probe);
            yield break;
        }

        // ==================== 7: popup ====================

        [UnityTest]
        public IEnumerator SpawnPopup_SpawnsActivePopupLabelWithText()
        {
            const string expectedText = "+1";
            _context.SpawnPopup(_controller.PlayerHerd.LeaderPosition, expectedText, Color.white);
            yield return null;

            var popups = Object.FindObjectsByType<PopupLabel>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(popups, "SpawnPopup must rent and activate a PopupLabel instance in the scene.");

            bool foundExpectedText = false;
            foreach (var popup in popups)
            {
                if (popup.CurrentText == expectedText)
                    foundExpectedText = true;
            }
            Assert.IsTrue(foundExpectedText, "one of the active PopupLabel instances must carry the spawned text.");
        }

        // ==================== 8: player food tick (PicnicPatch feed reuse) ====================

        [UnityTest]
        public IEnumerator ApplyPlayerFoodTick_GrowsPlayerHerdLikeARealFoodPickup()
        {
            int before = _controller.PlayerHerd.TotalSize;
            _context.ApplyPlayerFoodTick(_controller.PlayerHerd.LeaderPosition, "picnic_patch_feed");

            Assert.AreEqual(before + GameConstants.FoodGrowthAmount, _controller.PlayerHerd.TotalSize,
                "ApplyPlayerFoodTick must grow the player herd through the SAME path a real food pickup uses.");
            yield break;
        }

        [UnityTest]
        public IEnumerator TrySpawnPickup_PicnicPatchFoodJoinsAmbientMembership()
        {
            Pickup initialFood = null;
            for (int i = 0; i < _ctx.Pickups.Active.Count; i++)
            {
                Pickup pickup = _ctx.Pickups.Active[i];
                if (pickup.Type == PickupType.Food)
                {
                    Assert.AreEqual(PickupSource.Ambient, pickup.Source,
                        "round-start Food must share ordinary ambient membership");
                    initialFood = pickup;
                    break;
                }
            }
            Assert.IsNotNull(initialFood, "round bootstrap must create initial Food");
            int before = _ctx.ActiveCount(PickupType.Food, PickupSource.Ambient);

            AbilityPickupSpawnAttemptResult result = _context.TrySpawnPickup(
                initialFood.PositionPx, PickupType.Food);

            Assert.AreEqual(AbilityPickupSpawnAttemptResult.Spawned, result);
            Assert.AreEqual(before + 1,
                _ctx.ActiveCount(PickupType.Food, PickupSource.Ambient));
            Pickup gardenFood = _ctx.Pickups.Active[_ctx.Pickups.Active.Count - 1];
            Assert.AreEqual(PickupType.Food, gardenFood.Type);
            Assert.AreEqual(PickupSource.Ambient, gardenFood.Source);
            yield break;
        }

        [UnityTest]
        public IEnumerator TrySpawnPickup_AtFoodCapDoesNotEvictOrReplace()
        {
            Pickup retained = null;
            for (int i = 0; i < _ctx.Pickups.Active.Count; i++)
            {
                Pickup pickup = _ctx.Pickups.Active[i];
                if (pickup.Type == PickupType.Food)
                {
                    retained = pickup;
                    break;
                }
            }
            Assert.IsNotNull(retained);
            retained.AgeSeconds = 30f;

            int foodCap = _ctx.State.ArenaConfig.MaxFoodCount;
            while (_ctx.ActiveCount(PickupType.Food, PickupSource.Ambient) < foodCap)
            {
                SpawnController.SpawnPickup(
                    _ctx.Pickups,
                    PickupType.Food,
                    PickupSource.Ambient,
                    _controller.PlayerHerd.LeaderPosition);
            }

            AbilityPickupSpawnAttemptResult result = _context.TrySpawnPickup(
                retained.PositionPx, PickupType.Food);

            Assert.AreEqual(AbilityPickupSpawnAttemptResult.AtCapacity, result);
            Assert.AreEqual(foodCap,
                _ctx.ActiveCount(PickupType.Food, PickupSource.Ambient));
            Assert.IsTrue(_ctx.Pickups.IsActive(retained));
            Assert.AreEqual(30f, retained.AgeSeconds,
                "Garden admission must not invoke ambient replacement when Food is full");
            yield break;
        }

        [UnityTest]
        public IEnumerator TrySpawnPickup_PicnicPatchFoodParticipatesInAmbientReplacement()
        {
            Vector2 playerPosition = _controller.PlayerHerd.LeaderPosition;
            var candidates = new[]
            {
                playerPosition + new Vector2(2000f, 0f),
                playerPosition + new Vector2(-2000f, 0f),
                playerPosition + new Vector2(0f, 2000f),
                playerPosition + new Vector2(0f, -2000f),
            };
            float clearance = GameConstants.FoodRadius + 6f;
            Vector2 gardenPosition = default;
            bool found = false;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!SpawningOrchestrator.IsSpawnCandidateValid(
                        _ctx, candidates[i], clearance, clearance))
                {
                    continue;
                }

                gardenPosition = candidates[i];
                found = true;
                break;
            }
            Assert.IsTrue(found, "fixture requires one valid distant Garden candidate");
            Assert.AreEqual(
                AbilityPickupSpawnAttemptResult.Spawned,
                _context.TrySpawnPickup(gardenPosition, PickupType.Food));
            Pickup gardenFood = _ctx.Pickups.Active[_ctx.Pickups.Active.Count - 1];

            for (int i = 0; i < _ctx.Pickups.Active.Count; i++)
            {
                Pickup pickup = _ctx.Pickups.Active[i];
                if (pickup.Type == PickupType.Food)
                    pickup.AgeSeconds = object.ReferenceEquals(pickup, gardenFood) ? 15f : 0f;
            }

            int foodCap = _ctx.State.ArenaConfig.MaxFoodCount;
            while (_ctx.ActiveCount(PickupType.Food, PickupSource.Ambient) < foodCap)
            {
                SpawnController.SpawnPickup(
                    _ctx.Pickups,
                    PickupType.Food,
                    PickupSource.Ambient,
                    playerPosition);
            }

            PickupStreamDefinition foodDefinition = _ctx.GetPickupStreamDefinition(PickupStreamId.Food);
            new SpawningOrchestrator().UpdateSpawning(_ctx, foodDefinition.CadenceSeconds);

            Assert.AreEqual(foodCap,
                _ctx.ActiveCount(PickupType.Food, PickupSource.Ambient));
            Assert.IsTrue(_ctx.Pickups.IsActive(gardenFood));
            Assert.AreEqual(0f, gardenFood.AgeSeconds,
                "the eligible Garden member should be recycled through ordinary ambient replacement");
            yield break;
        }

        // ==================== 9-10: DamageBotHerd (defeat seam) ====================

        [UnityTest]
        public IEnumerator DamageBotHerd_NonLethalDamageShrinksBotWithoutDefeat()
        {
            var bots = _ctx.BotManager.Bots;
            var bot = bots[0];
            int nonLethalSize = GameConstants.HerdMinimumSize + 2;
            while (bot.TotalSize < nonLethalSize)
                bot.Grow();

            var snapshot = _context.GetBotSnapshots()[0];
            int sizeBefore = bot.TotalSize;

            bool defeated = _context.DamageBotHerd(snapshot.Handle, 1, AbilityId.SnackToss, bot.LeaderPosition);

            Assert.IsFalse(defeated);
            Assert.AreEqual(sizeBefore - 1, bot.TotalSize);
            Assert.IsTrue(bot.Visible);
            yield break;
        }

        [UnityTest]
        public IEnumerator DamageBotHerd_LethalDamageDefeatsBotSchedulesRespawnAndEmitsAbilityDefeat()
        {
            var bots = _ctx.BotManager.Bots;
            var bot = bots[0];
            var snapshot = _context.GetBotSnapshots()[0];

            int botsDefeatedBefore = _ctx.State.BotsDefeated;
            int pendingBefore = _ctx.PendingBotRespawns.Count;
            int rewardsBefore = _ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward);
            int expectedRewards = BattleHelper.GetDefeatCoins(bot.TotalSize);

            bool defeated = _context.DamageBotHerd(snapshot.Handle, 999, AbilityId.ThunderLash, bot.LeaderPosition);

            Assert.IsTrue(defeated);
            Assert.AreEqual(1, bot.TotalSize);
            Assert.IsFalse(bot.Visible, "a defeated bot must be hidden, mirroring a normal battle defeat.");
            Assert.AreEqual(botsDefeatedBefore + 1, _ctx.State.BotsDefeated);
            Assert.AreEqual(pendingBefore + 1, _ctx.PendingBotRespawns.Count,
                "the ability defeat must schedule a respawn through the SAME path battle defeats use.");
            Assert.AreEqual(
                rewardsBefore + expectedRewards,
                _ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward),
                "ability defeats must use the same earned-reward lifecycle as battle defeats");
            StringAssert.Contains("event=ability_defeat", CapyTestLog.LastFormattedLine);
            StringAssert.Contains("ability_id=ThunderLash", CapyTestLog.LastFormattedLine);
            yield break;
        }

        // ==================== 11: knockback ====================

        [UnityTest]
        public IEnumerator NudgeBotHerd_MovesResolvedBotToTargetPosition()
        {
            var bots = _ctx.BotManager.Bots;
            var snapshot = _context.GetBotSnapshots()[0];
            var target = bots[0].LeaderPosition + new Vector2(50f, -30f);

            _context.NudgeBotHerd(snapshot.Handle, target);

            Assert.AreEqual(target, bots[0].LeaderPosition);
            yield break;
        }

        // ==================== 12-13: shield ====================

        [UnityTest]
        public IEnumerator GrantTimedShield_SetsActiveShieldStateOnRoundState()
        {
            Assert.IsFalse(_ctx.State.HasActiveShield, "test assumes a fresh round with no shield yet.");

            _context.GrantTimedShield(5f);

            Assert.IsTrue(_ctx.State.HasActiveShield);
            Assert.AreEqual(_ctx.State.ElapsedTime + 5f, _ctx.State.ShieldExpiresAt, 0.001f);
            Assert.IsTrue(_controller.PlayerHerd.ShieldVisualActive,
                "GrantTimedShield must also refresh the shield visual, like a real shield pickup.");
            yield break;
        }

        [UnityTest]
        public IEnumerator RefreshShieldVisual_TogglesPlayerHerdShieldVisualFlag()
        {
            _ctx.State.HasActiveShield = true;
            _context.RefreshShieldVisual();
            Assert.IsTrue(_controller.PlayerHerd.ShieldVisualActive);

            _ctx.State.HasActiveShield = false;
            _context.RefreshShieldVisual();
            Assert.IsFalse(_controller.PlayerHerd.ShieldVisualActive,
                "RefreshShieldVisual must read live RoundState/BubbleGuard state, not be a no-op default (the silent no-op trap).");
            yield break;
        }

        // ==================== 14-15: speed multipliers ====================

        [UnityTest]
        public IEnumerator SetBotSpeedMultiplier_ChangesSingleResolvedBotEffectiveSpeed()
        {
            var bots = _ctx.BotManager.Bots;
            var snapshot = _context.GetBotSnapshots()[0];
            float baseline = bots[0].EffectiveMoveSpeedPx;

            _context.SetBotSpeedMultiplier(snapshot.Handle, 0.5f);

            Assert.AreEqual(baseline * 0.5f, bots[0].EffectiveMoveSpeedPx, 0.01f);
            yield break;
        }

        [UnityTest]
        public IEnumerator SetAllBotSpeedMultipliers_ChangesEveryBotEffectiveSpeed()
        {
            var bots = _ctx.BotManager.Bots;
            var baselines = new float[bots.Count];
            for (int i = 0; i < bots.Count; i++)
                baselines[i] = bots[i].EffectiveMoveSpeedPx;

            _context.SetAllBotSpeedMultipliers(0.25f);

            for (int i = 0; i < bots.Count; i++)
                Assert.AreEqual(baselines[i] * 0.25f, bots[i].EffectiveMoveSpeedPx, 0.01f);
            yield break;
        }

        // ==================== 16: arena clamp ====================

        [UnityTest]
        public IEnumerator ClampArenaPosition_ClampsOutOfBoundsPositionWithMargin()
        {
            Rect bounds = _ctx.ArenaBoundsPx;
            var farOutside = new Vector2(bounds.xMax + 5000f, bounds.yMin - 5000f);
            const float margin = 20f;

            Vector2 clamped = _context.ClampArenaPosition(farOutside, margin);

            Assert.LessOrEqual(clamped.x, bounds.xMax - margin + 0.001f);
            Assert.GreaterOrEqual(clamped.y, bounds.yMin + margin - 0.001f);
            yield break;
        }

        // ==================== 17-19: telemetry ====================

        [UnityTest]
        public IEnumerator RecordAbilityCast_EmitsCapyTestLogAndDemoReportEvent()
        {
            int before = DemoReport.GetCounter("ability_events");
            _context.RecordAbilityCast(AbilityId.SnackToss, 3, 2);

            StringAssert.Contains("event=ability_cast", CapyTestLog.LastFormattedLine);
            StringAssert.Contains("ability_id=SnackToss", CapyTestLog.LastFormattedLine);
            Assert.AreEqual(before + 1, DemoReport.GetCounter("ability_events"));
            yield break;
        }

        [UnityTest]
        public IEnumerator RecordAbilityHit_EmitsCapyTestLogAndDemoReportEvent()
        {
            int before = DemoReport.GetCounter("ability_events");
            _context.RecordAbilityHit(AbilityId.MudPuddle, 2, true);

            StringAssert.Contains("event=ability_hit", CapyTestLog.LastFormattedLine);
            StringAssert.Contains("defeated=true", CapyTestLog.LastFormattedLine);
            Assert.AreEqual(before + 1, DemoReport.GetCounter("ability_events"));
            yield break;
        }

        [UnityTest]
        public IEnumerator RecordAbilityChargeAbsorbed_EmitsCapyTestLogAndDemoReportEvent()
        {
            int before = DemoReport.GetCounter("ability_events");
            _context.RecordAbilityChargeAbsorbed(AbilityId.BubbleGuard, 1);

            StringAssert.Contains("event=ability_charge_absorbed", CapyTestLog.LastFormattedLine);
            Assert.AreEqual(before + 1, DemoReport.GetCounter("ability_events"));
            yield break;
        }

        // ==================== pause scaffold (item 6): cooldown freezes across an open/close cycle ====================

        [UnityTest]
        public IEnumerator PausingGame_FreezesAbilityCooldownCountdown()
        {
            AbilityChoiceSystem.Apply(_ctx.State, AbilityId.SnackToss);
            _ctx.Abilities.ResetFromState(_ctx.State);
            Assert.IsTrue(_ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeBefore));
            float cooldownBefore = runtimeBefore.CooldownRemaining;

            _controller.SetPaused(true);
            Assert.IsTrue(_controller.IsPaused);

            for (int i = 0; i < 10; i++)
                yield return null;

            _ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeDuringPause);
            Assert.AreEqual(cooldownBefore, runtimeDuringPause.CooldownRemaining,
                "ability cooldowns must not tick while the round is paused (Time.timeScale=0 halts FixedUpdate).");

            _controller.SetPaused(false);
            for (int i = 0; i < 3; i++)
                yield return new WaitForFixedUpdate();

            _ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeAfterResume);
            Assert.Less(runtimeAfterResume.CooldownRemaining, cooldownBefore,
                "cooldowns must resume ticking once unpaused.");
        }
    }
}
