using UnityEngine;
using CapySwarm.Types;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CapySwarm.Game.Orchestrators
{
    public sealed class InputOrchestrator
    {
        /// mode. Zero magnitude means "no external input, fall back to keyboard".</summary>
        public Vector2 ExternalDirection { get; set; }
        public bool ExternalActive { get; set; }

        public void Tick(GameContext ctx)
        {
            if (ctx?.PlayerHerd == null || ctx.State == null || ctx.State.IsGameOver)
                return;

            if (ctx.DemoModeEnabled)
            {
                ctx.PlayerHerd.SetDirection(Vector2.zero);
                return;
            }

            if (ExternalActive && ExternalDirection.sqrMagnitude > 0.0001f)
            {
                ctx.PlayerHerd.SetDirection(ExternalDirection);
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
