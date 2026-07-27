using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.Tests
{
    // The REAL PlayMode smoke. Loads the
    // Game scene additively, steps 120 fixed frames (the project's 60Hz fixed timestep = 2 simulated
    // seconds), and asserts the round bootstrapped: the player herd exists (size >= 1), at least one
    // food pickup is active, and no exceptions/error logs were emitted.
    //
    // This would have caught a null-prefab crash — a Game scene with an unwired
    // PickupPool._foodPrefab / HerdView._heroAnimationSet null-references on the first food spawn / herd
    // render. The wiring guard (GameSceneTests.GameScene_PickupPoolAndHerdView_HaveArtAssetReferencesWired)
    // prevents that at scene-author time, but this smoke exercises the REAL round bootstrap under
    // PlayMode physics (the EditMode gate can't — it never drives a real round).
    //
    // The restart exercise proves the runtime DestroyImmediate in
    // RoundFlowOrchestrator.LoadArena is safe under PlayMode physics: exactly one arena instance after
    // a restart, no exceptions — exercising the DestroyImmediate that the EditMode restart test only
    // touches headless.
    [TestFixture]
    public class PlayModeSmokeTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const int SmokeFrames = 120;   // 2 simulated seconds at the 60Hz fixed timestep
        private const int RestartFrames = 60;  // 1 simulated second after the restart

        [UnityTest]
        public IEnumerator GameScene_RunsRound_HerdAndFoodPresent_NoExceptions()
        {
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;

            // Let the loaded scene's GameController.Start() run (it runs after scene load, before the
            // first FixedUpdate) so the round is bootstrapped (arena loaded, bots/food spawned).
            yield return null;

            var controller = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(controller, "the loaded Game scene must contain a GameController.");
            var playerHerd = controller.PlayerHerd;
            Assert.IsNotNull(playerHerd, "the Game scene must contain a player HerdView.");
            Assert.GreaterOrEqual(playerHerd.TotalSize, 1, "player herd must exist with size >= 1 after round bootstrap.");

            var pool = Object.FindFirstObjectByType<PickupPool>();
            Assert.IsNotNull(pool, "the Game scene must contain a PickupPool.");

            // Step 120 fixed frames (2 simulated seconds).
            for (int i = 0; i < SmokeFrames; i++)
                yield return new WaitForFixedUpdate();

            Assert.GreaterOrEqual(playerHerd.TotalSize, 1, "player herd still exists after 120 fixed frames.");
            Assert.Greater(pool.ActiveCount(PickupType.Food), 0,
                "at least one food pickup must be active (SpawnInitialFood runs on round bootstrap).");

            // No exceptions / error logs over the whole run (LogAssert.NoUnexpectedReceived discipline).
            LogAssert.NoUnexpectedReceived();

            // --- restart exercise: proves the runtime DestroyImmediate in
            // RoundFlowOrchestrator.LoadArena is safe under PlayMode physics — exactly one arena
            // instance after a restart, no exceptions. ---
            controller.RestartRound();
            for (int i = 0; i < RestartFrames; i++)
                yield return new WaitForFixedUpdate();

            var arenas = Object.FindObjectsByType<ArenaDefinition>(FindObjectsSortMode.None);
            Assert.AreEqual(1, arenas.Length,
                "exactly one arena instance after restart (no stacking — LoadArena frees the previous " +
                "via DestroyImmediate before loading the next, matching immediate scene teardown).");
            LogAssert.NoUnexpectedReceived();

            // Cleanup: unload the additive Game scene so it doesn't leak into the next test.
            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);
        }
    }
}
