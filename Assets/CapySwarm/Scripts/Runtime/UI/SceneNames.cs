namespace CapySwarm.UI
{
    /// <summary>
    /// Scene-name string constants for every screen navigation call site (<see cref="SceneTransition"/>
    /// / <c>SceneManager.LoadScene</c>) — a single source of truth so a future scene rename only needs
    /// one edit instead of hunting down scattered string literals across
    /// <c>MainMenuController</c>/<c>ArenaSelectController</c>/<c>ResultsOverlay</c>/<c>PauseMenu</c>/
    ///
    /// Only lists scenes that ACTUALLY EXIST — <c>SettingsModal</c> is deliberately absent (and always
    /// will be): it's a prefab instantiated as an overlay, never a scene load (Decision Log). Any
    /// remaining un-built screen's call sites stay on the documented log+status-text stub convention
    /// (<see cref="ResultsOverlay"/>'s <c>RequestSceneChange</c>, <c>PauseMenu.OnQuitPressed</c>)
    /// rather than referencing a scene name that would throw at runtime if actually loaded.
    /// </summary>
    public static class SceneNames
    {
        public const string Bootstrap = "Bootstrap";
        public const string Game = "Game";
        public const string MainMenu = "MainMenu";

        public const string ArenaSelect = "ArenaSelect";

        /// the log+status-text stub <c>MainMenuController</c>/<c>ArenaSelectController</c> both used
        /// until this wave built the screen.</summary>
        public const string SkinsShop = "SkinsShop";
    }
}
