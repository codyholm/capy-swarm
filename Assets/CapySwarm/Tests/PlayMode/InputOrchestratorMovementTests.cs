using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CapySwarm.Game;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Types;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Closes a verified test gap (adversarial test review finding #7, 2026-07-09): InputOrchestrator —
    /// frame step 1, the player-input path — had ZERO direct tests, and the deterministic gameplay
    /// harness (GameplayHarnessTests) drives movement exclusively through
    /// <c>ctx.DemoModeEnabled</c> / <see cref="DemoAutopilot"/>, which is a SEPARATE branch inside
    /// <see cref="InputOrchestrator.Tick"/> from the one real touch/joystick input takes
    /// (<see cref="InputOrchestrator.ExternalActive"/>/<see cref="InputOrchestrator.ExternalDirection"/>)
    /// — the autopilot returns early and never reaches that branch at all. So the harness's ~50 PlayMode
    /// tests give this class's real-input code path exactly zero coverage.
    ///
    /// These tests exercise the REAL <see cref="InputOrchestrator"/> class directly (not a fake/mock)
    /// against a REAL <see cref="HerdView"/> under REAL Unity Physics2D stepping (PlayMode,
    /// WaitForFixedUpdate) — the same "construct things directly, no scene needed" pattern
    /// CollisionsOrchestratorTests uses for its GameContext, just running under PlayMode instead of
    /// EditMode because herd MOVEMENT (unlike collision math) is physics-integrated
    /// (HerdView.FixedUpdate assigns Rigidbody2D.linearVelocity; the position delta only appears after
    /// real physics steps, not from a single direct method call).
    ///
    /// DELIBERATE SCOPE NOTE: this builds its own throwaway InputOrchestrator + HerdView + GameContext
    /// rather than loading Assets/CapySwarm/Content/Scenes/Game.unity and using GameController's own `_input`/`_joystick`.
    /// GameController.FixedUpdate unconditionally re-copies the REAL (untouched, unpressed) VirtualJoystick's
    /// IsActive/Direction into its `_input` EVERY fixed frame (GameController.cs:174-178), which would
    /// stomp any externally-injected direction back to false/zero before InputOrchestrator.Tick even
    /// runs — so driving GameController's own instance from a test cannot observe a sustained externally-
    /// driven movement without also fighting (or faking) the real joystick. Verifying the GameController-
    /// to-joystick GLUE itself is a separate, narrower concern — see InputOrchestratorWiringTests.
    /// </summary>
    [TestFixture]
    public sealed class InputOrchestratorMovementTests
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

        [UnityTest]
        public IEnumerator ExternalDirection_DrivesRealHerdMovement_InTheCorrectDirection_OverFixedFrames()
        {
            var ctx = BuildContext(out HerdView herd);
            var input = new InputOrchestrator();
            var viewDirection = new Vector2(1f, 1f); // diagonal: exercises BOTH axes' sign conventions at once.

            Vector2 startPx = herd.LeaderPosition;

            const int frames = 60; // 1 simulated second at the project's 60Hz fixed timestep.
            for (int i = 0; i < frames; i++)
            {
                // Re-inject every step: nothing else in this isolated test drives ExternalDirection, so
                // this mirrors a continuously-held real joystick/touch.
                input.ExternalActive = true;
                input.ExternalDirection = viewDirection;
                input.Tick(ctx, Time.fixedDeltaTime);
                yield return new WaitForFixedUpdate();
            }

            Vector2 deltaPx = herd.LeaderPosition - startPx;

            // View space is +Y up; gameplay/px space is corner-origin +Y down (HerdView's UnitsToPx
            // flips Y). A view direction of (+1, +1) must therefore show up as PX X INCREASING and
            // PX Y DECREASING — if InputOrchestrator or HerdView's view<->gameplay conversion regresses
            // (e.g. drops the Y flip), this catches it as a wrong-direction bug, not just "didn't move".
            Assert.Greater(deltaPx.x, 10f,
                "an ExternalDirection with +X must move the REAL player herd in +X gameplay-px over real physics frames.");
            Assert.Less(deltaPx.y, -10f,
                "an ExternalDirection with +Y (view-up) must move the REAL player herd toward DECREASING gameplay-px Y " +
                "(corner-origin, +Y down) — this is the exact path GameplayHarnessTests' demo autopilot never touches.");

            // Sanity: InputOrchestrator must have actually pushed the direction into HerdView's gameplay
            // brain (not just coincidentally moved via some other system).
            Vector2 expectedGameplayDir = new Vector2(viewDirection.x, -viewDirection.y).normalized;
            Assert.Less(Vector2.Distance(herd.TargetDirection, expectedGameplayDir), 0.01f,
                "HerdView.TargetDirection (gameplay space) must reflect the view->gameplay-converted ExternalDirection.");
        }

        [UnityTest]
        public IEnumerator ExternalDirection_BelowHerdDeadzone_ProducesNoHerdMovement()
        {
            // sqrMagnitude activation threshold (InputOrchestrator.cs:54) — that threshold is shadowed
            // by TWO downstream deadzones that are each 100x larger: HerdView.SetDirection's 0.01f
            // sqrMagnitude deadzone (HerdView.cs:258) and HerdState.SetDirection's own 0.01f (HerdState.cs:161).
            // Any magnitude small enough to fall below InputOrchestrator's threshold is necessarily also
            // below both of those, so even if InputOrchestrator's own threshold check were deleted
            // entirely, the herd still would not move and this test would still pass — a movement-based
            // assertion cannot distinguish "InputOrchestrator's threshold rejected it" from "it reached
            // HerdView/HerdState and THEIR deadzone rejected it instead". What this test DOES prove: a
            // sub-deadzone ExternalDirection produces no observable herd movement, end to end, whichever
            // layer's deadzone is responsible. A threshold-specific test would need a spy/mock herd that
            // records whether InputOrchestrator called SetDirection at all (rather than asserting on
            // physical movement) to isolate InputOrchestrator.cs:54 in particular.
            var ctx = BuildContext(out HerdView herd);
            var input = new InputOrchestrator();
            Vector2 startPx = herd.LeaderPosition;

            const int frames = 30;
            for (int i = 0; i < frames; i++)
            {
                input.ExternalActive = true;
                // sqrMagnitude = 0.000025 — below InputOrchestrator's 0.0001f AND HerdView's/HerdState's
                // 0.01f deadzones alike (see note above).
                input.ExternalDirection = new Vector2(0.005f, 0f);
                input.Tick(ctx, Time.fixedDeltaTime);
                yield return new WaitForFixedUpdate();
            }

            Vector2 deltaPx = herd.LeaderPosition - startPx;
            Assert.Less(deltaPx.magnitude, 1f,
                "a sub-deadzone ExternalDirection must produce no observable herd movement.");
        }

        [UnityTest]
        public IEnumerator Tick_WhenRoundIsGameOver_NeverMovesHerd_EvenWithActiveExternalDirection()
        {
            var ctx = BuildContext(out HerdView herd);
            ctx.State.IsGameOver = true;
            var input = new InputOrchestrator();
            Vector2 startPx = herd.LeaderPosition;

            const int frames = 30;
            for (int i = 0; i < frames; i++)
            {
                input.ExternalActive = true;
                input.ExternalDirection = new Vector2(1f, 0f);
                input.Tick(ctx, Time.fixedDeltaTime);
                yield return new WaitForFixedUpdate();
            }

            Vector2 deltaPx = herd.LeaderPosition - startPx;
            Assert.Less(deltaPx.magnitude, 1f,
                "InputOrchestrator.Tick's top-of-frame guard must no-op once the round is over, regardless of external input.");
        }

        // ==================== setup helpers ====================

        private GameContext BuildContext(out HerdView herd)
        {
            var go = new GameObject("TestPlayerHerd");
            _spawned.Add(go);
            herd = go.AddComponent<HerdView>();

            var ctx = new GameContext
            {
                PlayerHerd = herd,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ElapsedTime = 0f,
                },
            };
            return ctx;
        }
    }
}
