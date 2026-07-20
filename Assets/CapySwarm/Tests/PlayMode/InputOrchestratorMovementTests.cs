using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CapySwarm.Game;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Rendering;
using CapySwarm.Types;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Exercises <see cref="InputOrchestrator"/> directly against a <see cref="HerdView"/> under PlayMode
    /// physics stepping. The isolated context prevents scene joystick state from overwriting injected
    /// external input between fixed frames.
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
        public IEnumerator ExternalDirection_PreservesProcessedAnalogVelocity_AndPublishesAUnitHeading()
        {
            var ctx = BuildContext(out HerdView herd);
            var input = new InputOrchestrator();
            input.ExternalActive = true;
            var heroBody = herd.HeroTransform.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(heroBody);

            // Already-native-processed sample deliberately below the removed Capy 0.1 cutoff.
            const float lowMagnitude = 0.05f;
            input.ExternalDirection = new Vector2(0f, lowMagnitude);
            input.Tick(ctx, Time.fixedDeltaTime);

            float maximumSpeedUnits = herd.EffectiveMoveSpeedPx / ViewScale.PixelsPerUnit;
            Assert.That(heroBody.linearVelocity.magnitude, Is.EqualTo(maximumSpeedUnits * lowMagnitude).Within(1e-4f),
                "an external analog command must update Rigidbody velocity in the same command tick.");
            yield return new WaitForFixedUpdate();

            float lowSpeed = heroBody.linearVelocity.magnitude;
            Assert.That(lowSpeed, Is.EqualTo(maximumSpeedUnits * lowMagnitude).Within(1e-4f),
                "an already-processed 0.05 joystick input must retain its proportional Rigidbody speed.");
            Assert.That(Vector2.Distance(herd.TargetDirection, Vector2.down), Is.LessThan(1e-4f),
                "view +Y input must publish gameplay -Y heading.");
            Assert.That(herd.TargetDirection.magnitude, Is.EqualTo(1f).Within(1e-4f),
                "gameplay state exposes a heading, not the analog throttle.");

            const float highMagnitude = 0.6f;
            input.ExternalDirection = new Vector2(0f, highMagnitude);
            input.Tick(ctx, Time.fixedDeltaTime);
            yield return new WaitForFixedUpdate();

            float highSpeed = heroBody.linearVelocity.magnitude;
            Assert.That(highSpeed, Is.EqualTo(maximumSpeedUnits * highMagnitude).Within(1e-4f),
                "a larger processed joystick magnitude must remain proportional to maximum speed.");
            Assert.That(highSpeed, Is.EqualTo(lowSpeed * (highMagnitude / lowMagnitude)).Within(1e-4f),
                "two processed analog magnitudes must not collapse to the same full-speed velocity.");
        }

        [UnityTest]
        public IEnumerator ActiveExternalZero_StopsMovement_AndDigitalDirectionsRemainMaximumSpeed()
        {
            var ctx = BuildContext(out HerdView herd);
            var input = new InputOrchestrator();
            var heroBody = herd.HeroTransform.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(heroBody);

            herd.SetDirection(Vector2.right);
            yield return new WaitForFixedUpdate();
            float cardinalSpeed = heroBody.linearVelocity.magnitude;

            herd.SetDirection(new Vector2(1f, 1f));
            yield return new WaitForFixedUpdate();
            float diagonalSpeed = heroBody.linearVelocity.magnitude;
            Assert.That(diagonalSpeed, Is.EqualTo(cardinalSpeed).Within(1e-4f),
                "the digital movement route must keep diagonal and cardinal inputs at equal maximum speed.");

            input.ExternalActive = true;
            input.ExternalDirection = Vector2.zero;
            input.Tick(ctx, Time.fixedDeltaTime);
            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                "an active centered external command must stop the Rigidbody in the same command tick.");
            yield return new WaitForFixedUpdate();

            Assert.That(heroBody.linearVelocity, Is.EqualTo(Vector2.zero),
                "an active centered external input must own movement and stop the herd.");
            Assert.That(herd.TargetDirection, Is.EqualTo(Vector2.zero),
                "an active centered external input must publish an exact zero gameplay heading.");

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
