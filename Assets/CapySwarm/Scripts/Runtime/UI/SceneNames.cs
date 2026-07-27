namespace CapySwarm.UI
{
    /// <summary>
    /// Scene-name string constants for every screen navigation call site (<see cref="SceneTransition"/>
    /// / <c>SceneManager.LoadScene</c>) — a single source of truth so a future scene rename only needs
    /// one edit instead of hunting down scattered string literals across
    /// <c>MainMenuController</c>/<c>ArenaSelectController</c>/<c>ResultsOverlay</c>/<c>PauseMenu</c>/
    /// future screens.
    ///
    /// Only lists scenes that ACTUALLY EXIST — <c>SettingsModal</c> is deliberately absent (and always
    /// will be): it's a prefab instantiated as an overlay, never a scene load. A name listed here for
    /// a screen that has not been built would throw at runtime the moment a call site actually loaded
    /// it, so un-built screens get a log+status-text stub at the call site instead of an entry here.
    /// </summary>
    public static class SceneNames
    {
        public const string Bootstrap = "Bootstrap";
        public const string Game = "Game";
        public const string MainMenu = "MainMenu";

        /// <summary>Destination of <c>MainMenuController</c>'s tap-to-start, which routes here rather
        /// than straight into <see cref="Game"/>.</summary>
        public const string ArenaSelect = "ArenaSelect";

        /// <summary>Destination for the BottomNavBar Skins tab in both
        /// <c>MainMenuController</c> and <c>ArenaSelectController</c>.</summary>
        public const string SkinsShop = "SkinsShop";
    }
}
