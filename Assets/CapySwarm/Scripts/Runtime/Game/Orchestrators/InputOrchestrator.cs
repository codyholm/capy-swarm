using UnityEngine;
using CapySwarm.Types;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CapySwarm.Game.Orchestrators
{
    /// <summary>
    /// Frame step 1 (pinned order): resolve the player's movement direction and push it to the herd.
    /// Sources, in priority: deterministic command-line <c>--demo</c> autopilot → active external
    /// native joystick direction (<see cref="ExternalDirection"/>) → desktop keyboard (WASD/arrows,
    /// read via the new Input System since the project's activeInputHandler is Input-System-only).
    /// Demo steering is gameplay-pixel space (+Y down); joystick/keyboard directions are VIEW space
    /// (+Y up), and HerdView handles the conversion.
    /// </summary>
    public sealed class InputOrchestrator
    {
        /// <summary>Native-processed analog view direction set by the joystick or a test harness.
        /// It is consumed whenever external input is active and not in <c>--demo</c> mode; a centered
        /// active input still stops the herd.</summary>
        public Vector2 ExternalDirection { get; set; }
        public bool ExternalActive { get; set; }

        public void Tick(GameContext ctx, float dt)
        {
            if (ctx?.PlayerHerd == null || ctx.State == null || ctx.State.IsGameOver)
                return;

            if (ctx.DemoModeEnabled)
            {
                ctx.DemoElapsed += dt;
                ctx.FoodPositions.Clear();

                var food = ctx.SnapshotActive(PickupType.Food);
                for (int i = 0; i < food.Count; i++)
                    ctx.FoodPositions.Add(food[i].PositionPx);

                var arena = ctx.State.ArenaConfig;
                Vector2 direction = arena != null
                    ? DemoAutopilot.GetDirection(
                        ctx.PlayerHerd.LeaderPosition,
                        ctx.FoodPositions,
                        ctx.DemoElapsed,
                        arena.Width,
                        arena.Height)
                    : Vector2.zero;

                ctx.PlayerHerd.SetDirectionGameplay(direction);
                return;
            }

            if (ExternalActive)
            {
                ctx.PlayerHerd.SetAnalogDirection(ExternalDirection);
                return;
            }

            ctx.PlayerHerd.SetDirection(ReadKeyboard());
        }

        private static Vector2 ReadKeyboard()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null)
                return Vector2.zero; // headless / no device

            float x = 0f, y = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;   // view +Y up
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            return new Vector2(x, y);
#else
            return Vector2.zero;
#endif
        }
    }
}
