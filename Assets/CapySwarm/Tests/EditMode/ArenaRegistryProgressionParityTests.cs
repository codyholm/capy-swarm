namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEditor;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// The PERMANENT guard for this crash class: selecting Backrooms in ArenaSelect crashed the
    /// round bootstrap because Backrooms was reachable via
    /// <see cref="ProgressionHelper.ArenaOrder"/> (config data) while having NO corresponding
    /// <see cref="ArenaRegistry"/> entry (visual prefab, authored per-arena later) — the
    /// two lists could silently drift apart. Every prior per-arena authoring test suite
    /// (<c>BackroomsArenaAuthoringTests</c> etc.) hand-enumerates its own arena + "still resolves
    /// earlier arenas" by name, which only self-heals when someone remembers to add a line for the
    /// NEXT arena. This test instead walks <see cref="ProgressionHelper.ArenaOrder"/> ITSELF, so any
    /// future arena added to that array without a matching registry entry fails HERE automatically —
    /// no test-file edit required at the call site that actually causes the regression.
    ///
    /// Landed after the Backrooms prefab + registry entry merged — before that, the shared
    /// <c>ArenaRegistry.asset</c> was missing Backrooms/VolcanoValley entries and this test would
    /// have correctly failed on the base, which is why it waited for that merge.
    /// </summary>
    [TestFixture]
    public sealed class ArenaRegistryProgressionParityTests
    {
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";

        [Test]
        public void EveryArenaOrderId_ResolvesAPrefab_ViaArenaRegistry()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ArenaRegistry>(RegistryPath);
            Assert.IsNotNull(registry, $"ArenaRegistry not found at {RegistryPath}.");

            foreach (ArenaId arenaId in ProgressionHelper.ArenaOrder)
            {
                Assert.IsTrue(registry.Contains(arenaId),
                    $"ArenaRegistry is missing an entry for '{arenaId}', which IS in ProgressionHelper.ArenaOrder " +
                    "(player-reachable via ArenaSelect) — selecting it would crash the round bootstrap " +
                    "(the exact Backrooms regression this test guards against).");
                Assert.IsNotNull(registry.GetPrefab(arenaId),
                    $"ArenaRegistry.GetPrefab('{arenaId}') returned null — a Contains() entry with a null/unassigned prefab reference is just as broken as a missing entry.");
            }
        }
    }
}
