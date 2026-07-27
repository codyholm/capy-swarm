namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    /// <summary>
    /// Closes a verified test gap: HudOrchestrator —
    /// the projector that turns RoundState + herd + abilities into the <see cref="HudState"/> snapshot
    /// the HUD controller binds to every frame — had ZERO direct tests. Its <see cref="HudOrchestrator.Tick"/>
    /// is a pure, side-effect-free projection with no MonoBehaviour lifecycle dependency, so it is fully
    /// headless/EditMode testable by constructing a <see cref="GameContext"/> directly — the same
    /// "construct a GameContext directly" pattern CollisionsOrchestratorTests uses (see GameContext's
    /// own class doc: "which is why the collision frame-order is unit-testable headless").
    ///
    /// Coverage: Arcade-vs-Endless time projection (remaining vs elapsed, including the Arcade
    /// never-negative clamp), lives-only-in-Endless, live herd-size mirroring via a REAL HerdView
    /// (built the same way HerdViewVisualScaleTests does), score delegation to
    /// GameConstants.CalculateScore, and the ShieldActive OR (RoundState.HasActiveShield vs
    /// AbilitySystem.HasBubbleGuardCharges) — a two-source condition that is easy to silently break
    /// under refactor without a test naming both sources.
    /// </summary>
    [TestFixture]
    public sealed class HudOrchestratorTests
    {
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

        // ==================== time / mode projection ====================

        [Test]
        public void Tick_ArcadeMode_ProjectsRemainingTimeAndZeroLives()
        {
            var ctx = new GameContext
            {
                State = new RoundState
                {
                    Mode = GameMode.Arcade,
                    RoundDuration = 120f,
                    ElapsedTime = 45f,
                    MaxHerdSize = 6,
                    BotsDefeated = 2,
                    CoinsCollected = 17,
                    LivesRemaining = 3, // Arcade has no lives; HUD must report 0 regardless.
                },
            };
            var hud = new HudOrchestrator();

            hud.Tick(ctx);

            Assert.AreEqual(GameMode.Arcade, hud.Latest.Mode);
            Assert.AreEqual(75f, hud.Latest.TimeSeconds, 0.001f,
                "Arcade HUD time is REMAINING (RoundDuration - ElapsedTime).");
            Assert.AreEqual(0, hud.Latest.Lives,
                "Arcade mode has no lives; HUD must report 0 even though RoundState.LivesRemaining is nonzero.");
            Assert.AreEqual(17, hud.Latest.Coins);
            Assert.AreEqual(GameConstants.CalculateScore(6, 2), hud.Latest.Score);
        }

        [Test]
        public void Tick_EndlessMode_ProjectsElapsedTimeAndLivesRemaining()
        {
            var ctx = new GameContext
            {
                State = new RoundState
                {
                    Mode = GameMode.Endless,
                    RoundDuration = 0f,
                    ElapsedTime = 63f,
                    LivesRemaining = 2,
                    MaxHerdSize = 9,
                    BotsDefeated = 4,
                    CoinsCollected = 3,
                },
            };
            var hud = new HudOrchestrator();

            hud.Tick(ctx);

            Assert.AreEqual(GameMode.Endless, hud.Latest.Mode);
            Assert.AreEqual(63f, hud.Latest.TimeSeconds, 0.001f, "Endless HUD time is ELAPSED, not remaining.");
            Assert.AreEqual(2, hud.Latest.Lives);
            Assert.AreEqual(GameConstants.CalculateScore(9, 4), hud.Latest.Score);
        }

        [Test]
        public void Tick_ArcadeTimeNeverGoesNegative_WhenElapsedExceedsDuration()
        {
            var ctx = new GameContext
            {
                State = new RoundState { Mode = GameMode.Arcade, RoundDuration = 10f, ElapsedTime = 999f },
            };
            var hud = new HudOrchestrator();

            hud.Tick(ctx);

            Assert.AreEqual(0f, hud.Latest.TimeSeconds, 0.001f, "Arcade remaining time must clamp at 0, never go negative.");
        }

        // ==================== herd size ====================

        [Test]
        public void Tick_NoPlayerHerd_ProjectsZeroHerdSize()
        {
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless } };
            var hud = new HudOrchestrator();

            hud.Tick(ctx);

            Assert.AreEqual(0, hud.Latest.HerdSize, "no PlayerHerd wired -> HUD must project herd size 0, not throw.");
        }

        [Test]
        public void Tick_WithRealPlayerHerd_ProjectsLiveTotalSize()
        {
            var herdGo = new GameObject("TestPlayerHerd");
            _spawned.Add(herdGo);
            var herd = herdGo.AddComponent<HerdView>();
            herd.Grow(2); // hero(1) + 0 initial followers + 2 grown -> TotalSize 3

            var ctx = new GameContext
            {
                PlayerHerd = herd,
                State = new RoundState { Mode = GameMode.Endless },
            };
            var hud = new HudOrchestrator();

            hud.Tick(ctx);

            Assert.Greater(hud.Latest.HerdSize, 1,
                "test setup assumption: Grow(2) must have grown the herd above the hero-only baseline.");
            Assert.AreEqual(herd.TotalSize, hud.Latest.HerdSize,
                "HUD herd size must mirror the LIVE PlayerHerd.TotalSize (recomputed every Tick), not a stale snapshot.");
        }

        // ==================== shield (OR of two sources) ====================

        [Test]
        public void Tick_ShieldActive_FromRoundStateFlag_ProjectsTrue()
        {
            var ctx = new GameContext
            {
                State = new RoundState { Mode = GameMode.Endless, HasActiveShield = true },
            };
            var hud = new HudOrchestrator();

            hud.Tick(ctx);

            Assert.IsTrue(hud.Latest.ShieldActive, "a plain pickup shield (RoundState.HasActiveShield) must project ShieldActive=true.");
        }

        [Test]
        public void Tick_ShieldActive_FromBubbleGuardCharges_ProjectsTrue_EvenWithoutPickupShield()
        {
            var state = new RoundState { Mode = GameMode.Endless, HasActiveShield = false };
            AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);
            var abilities = new AbilitySystem(BuildStubEffectContext());
            abilities.ResetFromState(state);
            Assert.Greater(abilities.BubbleGuardChargeCount, 0,
                "test setup assumption: AbilityChoiceSystem.Apply(BubbleGuard) + ResetFromState must grant charges.");

            var ctx = new GameContext { State = state, Abilities = abilities };
            var hud = new HudOrchestrator();

            hud.Tick(ctx);

            Assert.IsTrue(hud.Latest.ShieldActive,
                "BubbleGuard charges alone (no plain pickup shield) must also project ShieldActive=true — " +
                "the OR in HudOrchestrator.Tick's shieldActive computation.");
        }

        [Test]
        public void Tick_ShieldInactive_WhenNeitherPickupShieldNorBubbleGuardCharges()
        {
            var ctx = new GameContext
            {
                State = new RoundState { Mode = GameMode.Endless, HasActiveShield = false },
                Abilities = new AbilitySystem(BuildStubEffectContext()),
            };
            var hud = new HudOrchestrator();

            hud.Tick(ctx);

            Assert.IsFalse(hud.Latest.ShieldActive);
        }

        // ==================== null-safety ====================

        [Test]
        public void Tick_NullState_DoesNotThrow_AndLeavesLatestUnset()
        {
            var ctx = new GameContext(); // State is null (never StartRound-bootstrapped)
            var hud = new HudOrchestrator();

            Assert.DoesNotThrow(() => hud.Tick(ctx));
            Assert.AreEqual(0, hud.Latest.HerdSize, "Tick must no-op (not throw, not partially-populate Latest) when State is null.");
        }

        // ==================== setup helpers ====================

        /// <summary>
        /// A safe-no-op AbilityEffectContext (mirrors the "29 AbilitySystem rules tests construct a
        /// context with CreateVisualEffectNodes:false" convention noted on AbilityEffectContext's own
        /// ctor doc): every callback null-coalesces to a no-op default inside the constructor, so this
        /// is only here to satisfy AbilitySystem.ResetFromState -> ClearMudPuddles(resetBotSpeed: true)
        /// -> _context.SetAllBotSpeedMultipliers, which NREs against a null AbilityEffectContext.
        /// </summary>
        private static AbilityEffectContext BuildStubEffectContext()
        {
            return new AbilityEffectContext(
                rng: null,
                getPlayerLeaderPosition: null,
                getPlayerDirection: null,
                getPlayerHerdSize: null,
                getBotSnapshots: null,
                copyBotSegmentPositions: null,
                getCurrentBattleScore: null,
                addEffectNode: null,
                spawnPopup: null,
                applyPlayerFoodTick: null,
                damageBotHerd: null,
                nudgeBotHerd: null,
                grantTimedShield: null,
                refreshShieldVisual: null,
                createVisualEffectNodes: false);
        }
    }
}
