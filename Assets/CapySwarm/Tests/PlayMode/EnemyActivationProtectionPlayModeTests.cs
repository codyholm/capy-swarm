namespace CapySwarm.Tests
{
    using System.Collections;
    using System.Collections.Generic;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.TestTools;

    [TestFixture]
    public sealed class EnemyActivationProtectionPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
        }

        [UnityTest]
        public IEnumerator Fade_StartsAtZeroAndEndsAtOneWhileVisible()
        {
            HerdView bot = BuildBot();
            bot.BeginSpawnProtection();

            bot.FadeIn(GameConstants.EnemyActivationProtectionSeconds);

            Assert.IsTrue(bot.Visible);
            Assert.IsTrue(bot.IsSpawnProtected);
            Assert.AreEqual(0f, HeroAlpha(bot), 0.001f,
                "FadeIn must synchronously establish alpha zero before the first rendered frame");

            yield return new WaitForSeconds(GameConstants.EnemyActivationProtectionSeconds + 0.1f);

            Assert.IsTrue(bot.Visible, "the fade cue must never hide or deactivate the bot");
            Assert.AreEqual(1f, HeroAlpha(bot), 0.001f);
            bot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds);
            Assert.IsFalse(bot.IsSpawnProtected,
                "the simulation clock is advanced explicitly and is not owned by the fade coroutine");
        }

        [UnityTest]
        public IEnumerator ProtectedBot_StillMovesAndUpdatesFormation()
        {
            HerdView bot = BuildBot();
            bot.SetLeaderPosition(new Vector2(500f, 500f));
            bot.Grow(2);
            bot.SetMoveSpeedPx(192f);
            bot.SetDirectionGameplay(Vector2.right);
            bot.BeginSpawnProtection();
            bot.FadeIn(GameConstants.EnemyActivationProtectionSeconds);
            Vector2 leaderBefore = bot.LeaderPosition;
            Vector2 followerBefore = bot.State.GetFollowerTarget(0);

            const int fixedSteps = 20;
            for (int i = 0; i < fixedSteps; i++)
            {
                bot.TickSpawnProtection(Time.fixedDeltaTime);
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(bot.IsSpawnProtected, "the fixture must remain inside the 0.5-second window");
            Assert.IsTrue(bot.Visible);
            Assert.Greater(bot.LeaderPosition.x - leaderBefore.x, 5f,
                "protection must not suppress the Rigidbody-driven movement path");
            Assert.Greater(Vector2.Distance(bot.State.GetFollowerTarget(0), followerBefore), 1f,
                "protection must not suppress HerdState formation updates");
        }

        private HerdView BuildBot()
        {
            var go = new GameObject("ProtectedBot");
            _spawned.Add(go);
            go.SetActive(false);
            HerdView bot = go.AddComponent<HerdView>();
            bot.Configure(isPlayer: false, null, null, null);
            go.SetActive(true);
            bot.SetEnemyType(EnemyType.Hedgehog);
            return bot;
        }

        private static float HeroAlpha(HerdView view)
        {
            Transform spriteTransform = view.transform.Find("HeroBody/HeroSprite/Sprite");
            Assert.IsNotNull(spriteTransform);
            SpriteRenderer renderer = spriteTransform.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(renderer);
            return renderer.color.a;
        }
    }
}
