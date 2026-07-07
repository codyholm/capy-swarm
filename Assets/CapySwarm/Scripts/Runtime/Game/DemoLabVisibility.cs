using CapySwarm.Types;

namespace CapySwarm.Game
{
    public static class DemoLabVisibility
    {
        public static bool ShouldShow(RoundState state, bool demoModeEnabled, bool demoHideUi)
        {
            if (state == null)
                return false;

            return state.Mode == GameMode.Endless
                && !demoHideUi
                && (demoModeEnabled || state.ArenaId == ArenaId.SpriteShowcase);
        }
    }
}
