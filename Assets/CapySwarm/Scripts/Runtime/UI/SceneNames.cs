namespace CapySwarm.UI
{
    /// <summary>
    /// Scene-name string constants for every screen navigation call site (<see cref="SceneTransition"/>
    /// / <c>SceneManager.LoadScene</c>) — a single source of truth so a future scene rename only needs
    /// one edit instead of hunting down scattered string literals across
    /// <c>MainMenuController</c>/<c>ArenaSelectController</c>/<c>ResultsOverlay</c>/<c>PauseMenu</c>/
    ///
    /// Only lists scenes that ACTUALLY EXIST — <c>SettingsModal</c> is deliberately absent (and always
    /// will be): it's a prefab instantiated as an overlay, never a scene load (Decision Log). Earlier
    /// rather than reference a scene name that would throw at runtime if actually loaded
    /// SkinsShop.unity's own <c>SceneNames.SkinsShop</c> entry below existed for it to target); as of
    /// that wave every real screen call site is wired to a genuine destination, so that convention
    /// has no live example left in this codebase.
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
