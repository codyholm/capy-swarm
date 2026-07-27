namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// End-to-end RUNTIME verification (not just the static
    /// footprint-math assertions in <see cref="CharacterImportValidatorTests"/>) that the real
    /// <c>Bot.prefab</c> + <c>BotManager.SpawnBotAt</c> dispatch path actually swaps each species'
    /// visuals/footprint through the wired <see cref="EnemyAnimationCatalog"/>, exactly the way a
    /// live round would. Before the catalog existed, EVERY bot — regardless of
    /// <see cref="EnemyType"/> — rendered with whatever set the shared Bot.prefab shipped with
    /// (Hedgehog), so this is the guard against that regression re-appearing (e.g. someone reverting
    /// the GameSceneBuilder wiring or HerdView.SetEnemyType's catalog lookup).
    ///
    /// SpriteShowcase exists — see
    /// <see cref="SpriteShowcaseDemoLabIntegrationTests"/> for the real-arena, real-GameController
    /// equivalent — but this suite stays as an independent, arena-agnostic harness: it spawns through
    /// the SAME <see cref="BotManager"/> constructor/SpawnBotAt call GameController wires in a live
    /// round (see <see cref="RestartAndEndRoundTests"/>'s precedent for this pattern), against the
    /// ACTUAL committed Bot.prefab asset (not a synthetic HerdView.Configure() call), so a wiring
    /// mistake in the prefab or GameSceneBuilder shows up here even though the footprint NUMBERS are
    /// pinned in CharacterImportValidatorTests.
    /// </summary>
    [TestFixture]
    public sealed class EnemySpeciesBotManagerDispatchTests
    {
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";

        private readonly List<Object> _spawned = new List<Object>();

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

        [TestCase(EnemyType.Hedgehog)]
        [TestCase(EnemyType.Bear)]
        [TestCase(EnemyType.Beaver)]
        [TestCase(EnemyType.Koala)]
        [TestCase(EnemyType.Lion)]
        [TestCase(EnemyType.Otter)]
        [TestCase(EnemyType.RedPanda)]
        [TestCase(EnemyType.Tiger)]
        [TestCase(EnemyType.Zebra)]
        public void SpawnBotAt_ThroughRealBotPrefab_RendersNonZeroFootprintForEverySpecies(EnemyType type)
        {
            HerdView bot = SpawnOneBot(type);
            Assert.Greater(bot.LeaderRenderedFootprintPx, 0f,
                $"{type}: rendered footprint must be > 0 — a null/unresolved animation set silently " +
                "measures 0 and would spawn bots with degenerate formation spacing.");
        }

        // FOOTPRINT WATCH, exercised end-to-end through the real spawn path this
        // time: Bear/Lion must come out visibly wider than the smallest species once the ACTUAL
        // per-species Bot.prefab dispatch is exercised — not just the pinned numbers in
        // CharacterImportValidatorTests.
        [Test]
        public void SpawnBotAt_BearAndLion_RenderWiderThanSmallSpeciesThroughRealPrefab()
        {
            float bear = SpawnOneBot(EnemyType.Bear).LeaderRenderedFootprintPx;
            float lion = SpawnOneBot(EnemyType.Lion).LeaderRenderedFootprintPx;
            float koala = SpawnOneBot(EnemyType.Koala).LeaderRenderedFootprintPx;
            float zebra = SpawnOneBot(EnemyType.Zebra).LeaderRenderedFootprintPx;
            float hedgehog = SpawnOneBot(EnemyType.Hedgehog).LeaderRenderedFootprintPx;

            Assert.Greater(bear, koala, "Bear must render wider than Koala through the live spawn path.");
            Assert.Greater(bear, zebra, "Bear must render wider than Zebra through the live spawn path.");
            Assert.Greater(bear, hedgehog, "Bear must render wider than Hedgehog through the live spawn path.");
            Assert.Greater(lion, koala, "Lion must render wider than Koala through the live spawn path.");
            Assert.Greater(lion, hedgehog, "Lion must render wider than Hedgehog through the live spawn path.");
        }

        // Distinct species must not silently share a footprint (the pre-catalog regression: every
        // bot rendered as Hedgehog regardless of EnemyType).
        [Test]
        public void SpawnBotAt_DistinctSpecies_DoNotShareHedgehogsFootprint()
        {
            float hedgehog = SpawnOneBot(EnemyType.Hedgehog).LeaderRenderedFootprintPx;
            float bear = SpawnOneBot(EnemyType.Bear).LeaderRenderedFootprintPx;
            float otter = SpawnOneBot(EnemyType.Otter).LeaderRenderedFootprintPx;

            Assert.AreNotEqual(hedgehog, bear, "Bear must not silently share Hedgehog's footprint.");
            Assert.AreNotEqual(hedgehog, otter, "Otter must not silently share Hedgehog's footprint.");
        }

        private HerdView SpawnOneBot(EnemyType type)
        {
            var botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            Assert.IsNotNull(botPrefab, $"missing {BotPrefabPath}");

            var container = new GameObject($"Bots_{type}");
            _spawned.Add(container);

            var bm = new BotManager(
                botPrefab,
                container.transform,
                (clearance, avoidPoints, avoidRadius, margin) => (Vector2?)new Vector2(100f, 100f));
            bm.SetBoundsUnits(ArenaDefinition.DefaultWorldBoundsUnits);
            bm.SpawnBotAt(new Vector2(100f, 100f), 1f, 1f, type);

            Assert.AreEqual(1, bm.Count, $"{type}: exactly one bot should be spawned.");
            return bm.Bots[0];
        }
    }
}
