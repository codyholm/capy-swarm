using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class SpriteShowcaseArenaPrefabBuilder
    {
        private static readonly Color BackgroundColor = new Color(0.753f, 0.753f, 0.753f, 1f);

        private const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/SpriteShowcase.prefab";

        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.SpriteShowcase,
            Name = "SpriteShowcase",
            Marker = "sprite_showcase_arena_prefab_builder",
            authoredCenter = authoredCenter,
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
