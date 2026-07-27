using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CapySwarm.Game;
using CapySwarm.Services;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Combat juice: the ONE thing that genuinely needs real Play Mode here — every effect
    /// involved (FlashDamage/StartDamageFlicker's reduced-motion gap fixes and the new
    /// FlashVictory) is coroutine-driven, and HerdView's existing
    /// coroutine methods all early-return on <c>!Application.isPlaying</c> (mirrors the pre-existing
    /// FlashDamage/StartDamageFlicker/PulseLeader guard shape) — so EditMode can exercise the call
    /// without ever observing the animation, making the reduced-motion GATE itself unverifiable there.
    /// No Game.unity load needed (bare HerdView GameObjects only), so the Game-scene timeScale/leak
    /// concern doesn't apply here; the defensive Time.timeScale reset is kept anyway per repo
    /// convention (a prior test in the same batch may have left it at 0).
    ///
    /// NOT covered here (disclosed, not silently skipped): the exact pulse/tween CURVE shape of any
    /// coroutine (PulseLeaderRoutine's scale easing) — no
    /// existing coroutine-tween method in this codebase has curve-level test coverage either; only the
    /// reduced-motion on/off GATE is asserted (does it ever animate at all).
    /// </summary>
    [TestFixture]
    public sealed class CombatJuiceFeedbackPlayModeTests
    {
        private const float PollWindowSeconds = 0.4f;

        private string _tempDir;
        private GameObject _globalStateGo;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f; // defensive; mirrors the repo-wide convention (see AbilitiesOrchestratorWiringTests etc.)

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_combatjuice_playmode_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    UnityEngine.Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();

            if (_globalStateGo != null)
                UnityEngine.Object.DestroyImmediate(_globalStateGo);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        // ============================== harness ==============================

        private void SetReducedMotion(bool enabled)
        {
            _globalStateGo = new GameObject("GlobalStateHost");
            var state = _globalStateGo.AddComponent<GlobalState>();
            state.State.ReducedMotionMode = enabled; // touching .State forces lazy EnsureInitialized().
        }

        private HerdView BuildHerd(bool isPlayer)
        {
            var go = new GameObject(isPlayer ? "PlayerHerd" : "BotHerd");
            _spawned.Add(go);
            var view = go.AddComponent<HerdView>();
            view.SetDirection(new Vector2(1f, 0f)); // forces EnsureInitialized (mirrors CollisionsOrchestratorBattleTests).
            return view;
        }

        private static Color HeroColor(HerdView view)
        {
            // HerdSegmentFactory parents the actual SpriteRenderer under a "Sprite" child of the
            // named segment root (HerdSegmentFactory.cs:20/44) -- "HeroBody/HeroSprite" alone is the
            // segment ROOT (what HerdViewVisualScaleTests reads for localScale), not the renderer.
            var body = view.transform.Find("HeroBody/HeroSprite/Sprite").GetComponent<SpriteRenderer>();
            return body.color;
        }

        // ============================== FlashDamage (pre-existing gap #1) ==============================

        [UnityTest]
        public IEnumerator FlashDamage_ReducedMotionOff_TransientlyTintsHeroRed()
        {
            var view = BuildHerd(isPlayer: true);
            view.FlashDamage();

            bool everTinted = false;
            float elapsed = 0f;
            while (elapsed < PollWindowSeconds)
            {
                if (HeroColor(view).g < 0.9f) { everTinted = true; break; } // damage color ~= (1, 0.3, 0.3)
                yield return null;
                elapsed += Time.deltaTime;
            }

            Assert.IsTrue(everTinted, "FlashDamage with reduced motion OFF must visibly tint the hero at some point.");
        }

        [UnityTest]
        public IEnumerator FlashDamage_ReducedMotionOn_NeverTintsHero()
        {
            SetReducedMotion(true);
            var view = BuildHerd(isPlayer: true);
            view.FlashDamage();

            float elapsed = 0f;
            while (elapsed < PollWindowSeconds)
            {
                Assert.GreaterOrEqual(HeroColor(view).g, 0.99f,
                    "reduced motion must ELIMINATE FlashDamage entirely -- no tint at any point.");
                yield return null;
                elapsed += Time.deltaTime;
            }
        }

        // ============================== StartDamageFlicker (pre-existing gap #2) ==============================

        [UnityTest]
        public IEnumerator StartDamageFlicker_ReducedMotionOff_TransientlyDropsAlpha()
        {
            var view = BuildHerd(isPlayer: true);
            view.StartDamageFlicker(0.3f);

            bool everDimmed = false;
            float elapsed = 0f;
            while (elapsed < PollWindowSeconds)
            {
                if (HeroColor(view).a < 0.9f) { everDimmed = true; break; }
                yield return null;
                elapsed += Time.deltaTime;
            }

            Assert.IsTrue(everDimmed, "StartDamageFlicker with reduced motion OFF must dim the herd at some point.");
        }

        [UnityTest]
        public IEnumerator StartDamageFlicker_ReducedMotionOn_NeverDimsAlpha()
        {
            SetReducedMotion(true);
            var view = BuildHerd(isPlayer: true);
            view.StartDamageFlicker(0.3f);

            float elapsed = 0f;
            while (elapsed < PollWindowSeconds)
            {
                Assert.GreaterOrEqual(HeroColor(view).a, 0.99f,
                    "reduced motion must ELIMINATE StartDamageFlicker entirely.");
                yield return null;
                elapsed += Time.deltaTime;
            }
        }

        // ============================== FlashVictory (new: win-side feedback) ==============================

        [UnityTest]
        public IEnumerator FlashVictory_ReducedMotionOff_TransientlyTintsHeroGreen()
        {
            var view = BuildHerd(isPlayer: true);
            view.FlashVictory();

            bool everTinted = false;
            float elapsed = 0f;
            while (elapsed < PollWindowSeconds)
            {
                if (HeroColor(view).r < 0.9f) { everTinted = true; break; } // victory color ~= (0.35, 1.0, 0.4)
                yield return null;
                elapsed += Time.deltaTime;
            }

            Assert.IsTrue(everTinted, "FlashVictory with reduced motion OFF must visibly tint the hero at some point.");
        }

        [UnityTest]
        public IEnumerator FlashVictory_ReducedMotionOn_NeverTintsHero()
        {
            SetReducedMotion(true);
            var view = BuildHerd(isPlayer: true);
            view.FlashVictory();

            float elapsed = 0f;
            while (elapsed < PollWindowSeconds)
            {
                Assert.GreaterOrEqual(HeroColor(view).r, 0.99f,
                    "reduced motion must ELIMINATE FlashVictory entirely, same as its loss-side counterpart FlashDamage.");
                yield return null;
                elapsed += Time.deltaTime;
            }
        }

    }
}
