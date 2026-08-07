using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors the Sprite Showcase development arena prefab and registry entry. This arena has no props
    /// or obstacles; it contains only the authored flat background color.
    /// </summary>
    public static class SpriteShowcaseArenaPrefabBuilder
    {
        // The authored light-grey background color (0.753, 0.753, 0.753, 1) matches
        // Arenas.BaseArenas[SpriteShowcase].BackgroundColorHex ("C0C0C0").
        private static readonly Color BackgroundColor = new Color(0.753f, 0.753f, 0.753f, 1f);

        private const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/SpriteShowcase.prefab";

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.SpriteShowcase,
            Name = "SpriteShowcase",
            Marker = "sprite_showcase_arena_prefab_builder",
            Background = BackgroundSpec.Flat(BackgroundColor),
            ArenaPrefabPath = PrefabPath,
        };

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild SpriteShowcase Arena Prefab")]
        public static void RebuildMenu() => ArenaScaffold.RunMenu(Spec);

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll() => ArenaScaffold.RunHeadless(Spec);
    }
}
