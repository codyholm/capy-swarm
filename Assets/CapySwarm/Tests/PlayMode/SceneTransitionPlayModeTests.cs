namespace CapySwarm.Tests
{
    using System.Collections;
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.InputSystem.UI;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using UnityEngine.UI;
    using CapySwarm.Game;
    using CapySwarm.UI;

    /// <summary>
    /// The real, coroutine-driven fade animation — SceneTransition's EditMode tests
    /// (SceneTransitionFoundationTests)
    /// only cover construction/idempotency, since EditMode has no ticking Update/coroutine loop to
    /// actually animate anything. Now that real navigation wiring exists (ResultsOverlay.OnHomePressed,
    /// PauseMenu.OnQuitPressed both call SceneTransition.EnsureInstance().TransitionTo(...)), this is
    /// that "first navigation wiring" moment — genuine Play Mode, where StartCoroutine actually ticks.
    ///
    /// Deliberately does NOT load any of the project's own scenes (Bootstrap/Game/MainMenu) — every
    /// test here calls FadeOut/FadeIn/TransitionTo directly against a bare SceneTransition instance,
    /// and TransitionTo's tests use a no-op callback instead of a real SceneManager.LoadScene. This
    /// sidesteps the documented "PlayMode test scene-cascade trap" entirely (BootstrapLoader cascading
    /// into Game.unity) while still exercising the exact same coroutine/animation code path a real
    /// scene-switching call site drives.
    /// </summary>
    [TestFixture]
    public class SceneTransitionPlayModeTests
    {
        private const string GameScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        /// <summary>Generous ceiling on top of FadeOutDuration/FadeInDuration for
        /// <see cref="TransitionToStringOverload_ActuallyLoadsTheNamedScene"/>'s poll loop — covers the
        /// synchronous SceneManager.LoadScene(Game) call inside TransitionRoutine, whose real duration
        /// scales with Game.unity's own content and isn't bounded by the fade constants.</summary>
        private const float MaxSceneLoadAllowanceSeconds = 10f;

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            if (SceneTransition.Instance != null)
                Object.Destroy(SceneTransition.Instance.gameObject);
            if (GlobalState.Instance != null)
                Object.Destroy(GlobalState.Instance.gameObject);
            yield return null; // let the deferred Destroy() calls above actually process.
            SceneTransition.ResetForTests();
            GlobalState.ResetForTests();

            // Defensive (mirrors GlobalStatePlayModeTests' identical cleanup): TransitionToStringOverload
            // below does a REAL SceneManager.LoadScene(Single) into Game.unity to prove the string
            // overload actually delegates — unload it if it's still the resident scene so it doesn't
            // linger for whichever PlayMode test runs next in this session.
            Scene game = SceneManager.GetSceneByPath(GameScenePath);
            if (game.IsValid())
            {
                // A Single-mode load leaves Game.unity as the ONLY loaded scene — Unity refuses to
                // unload the very last scene, so create a scratch empty one alongside it first.
                Scene scratch = SceneManager.CreateScene("SceneTransitionPlayModeTests_Scratch");
                SceneManager.SetActiveScene(scratch);
                yield return SceneManager.UnloadSceneAsync(game);
            }
        }

        private static Image FindOverlay(SceneTransition transition, string name)
        {
            Transform t = transition.transform.Find(name);
            Assert.IsNotNull(t, $"SceneTransition must have a child named '{name}'.");
            Image image = t.GetComponent<Image>();
            Assert.IsNotNull(image, $"SceneTransition's '{name}' child must carry an Image.");
            return image;
        }

        [UnityTest]
        public IEnumerator FadeOut_RealCoroutine_AnimatesToFullyOpaque_OverDeclaredDuration()
        {
            var transition = SceneTransition.EnsureInstance();
            var overlay = FindOverlay(transition, "FadeOverlay");

            Assert.IsFalse(overlay.gameObject.activeSelf, "overlay starts inactive.");
            Assert.AreEqual(0f, overlay.color.a, 0.001f, "overlay starts fully transparent.");

            transition.FadeOut();

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + 0.1f);

            Assert.IsTrue(overlay.gameObject.activeSelf, "overlay should be active once a fade-out has run.");
            Assert.AreEqual(1f, overlay.color.a, 0.05f, "overlay should be (near) fully opaque after FadeOutDuration has elapsed.");
        }

        [UnityTest]
        public IEnumerator FadeIn_RealCoroutine_AnimatesBackToTransparent_AndDeactivatesOverlay()
        {
            var transition = SceneTransition.EnsureInstance();
            var overlay = FindOverlay(transition, "FadeOverlay");

            transition.FadeOut();
            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + 0.1f);
            Assert.AreEqual(1f, overlay.color.a, 0.05f, "precondition: overlay should be opaque before testing fade-in.");

            transition.FadeIn();
            yield return new WaitForSecondsRealtime(SceneTransition.FadeInDuration + 0.1f);

            Assert.AreEqual(0f, overlay.color.a, 0.05f, "overlay should fade back to fully transparent.");
            Assert.IsFalse(overlay.gameObject.activeSelf, "overlay should deactivate once faded fully out (toAlpha<=0 branch of FadeRoutine).");
        }

        /// <summary>The exact sequence every real navigation call site (ResultsOverlay/PauseMenu) now
        /// drives: fade out FIRST, THEN the scene-load callback, THEN fade in. Using a no-op callback
        /// instead of a real scene load proves the SEQUENCING without touching SceneManager at all.</summary>
        [UnityTest]
        public IEnumerator TransitionTo_RunsFullSequence_FadeOutThenCallbackThenFadeIn()
        {
            var transition = SceneTransition.EnsureInstance();
            var overlay = FindOverlay(transition, "FadeOverlay");

            bool callbackInvoked = false;
            float callbackFiredAtOverlayAlpha = -1f;
            transition.TransitionTo(() =>
            {
                callbackInvoked = true;
                callbackFiredAtOverlayAlpha = overlay.color.a;
            });

            // Not yet invoked immediately — the fade-out must run to completion first.
            Assert.IsFalse(callbackInvoked, "the load callback must not fire before the fade-out completes.");

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + 0.1f);
            Assert.IsTrue(callbackInvoked, "the load callback should have fired once fade-out completed.");
            Assert.GreaterOrEqual(callbackFiredAtOverlayAlpha, 0.95f,
                "the callback fires once the overlay is (near) fully opaque, i.e. strictly after fade-out — matches authored fade-out -> ChangeScene -> fade-in order.");

            yield return new WaitForSecondsRealtime(SceneTransition.FadeInDuration + 0.1f);
            Assert.AreEqual(0f, overlay.color.a, 0.05f, "TransitionTo should end with the overlay faded back to transparent (fade-in ran after the callback).");
        }

        /// <summary>AnimationSettings' "eliminate, don't halve" reduced-motion rule (see that class's
        /// doc) applied to the fade itself — this needs real Play Mode to prove: EditMode has no
        /// per-frame ticking to distinguish "animated over N frames" from "jumped straight to the end
        /// state in the very next frame".</summary>
        [UnityTest]
        public IEnumerator FadeOut_ReducedMotion_JumpsStraightToFullyOpaque_NoPerFrameAnimation()
        {
            var stateGo = new GameObject("GlobalStateHost");
            var state = stateGo.AddComponent<GlobalState>();
            state.State.ReducedMotionMode = true;

            var transition = SceneTransition.EnsureInstance();
            var overlay = FindOverlay(transition, "FadeOverlay");

            transition.FadeOut();
            yield return null; // one frame is enough under reduced motion — FadeRoutine's `duration <= 0f || !ShouldAnimate` branch sets the end state synchronously with no per-frame lerp loop.

            Assert.AreEqual(1f, overlay.color.a, 0.001f, "reduced motion should jump straight to the end state in a single frame, not animate over FadeOutDuration.");
        }

        /// <summary>A second TransitionTo call while one is already in
        /// flight must be a no-op, not a second racing coroutine. Proven behaviorally: the SECOND
        /// call's callback must never fire, and the overlay must still finish at the FIRST call's
        /// declared timing (no timing gets stretched/restarted by the ignored second call).</summary>
        [UnityTest]
        public IEnumerator TransitionTo_SecondCallDuringAnActiveTransition_IsANoOp()
        {
            var transition = SceneTransition.EnsureInstance();
            var overlay = FindOverlay(transition, "FadeOverlay");

            int firstCallbackCount = 0;
            transition.TransitionTo(() => firstCallbackCount++);
            Assert.IsTrue(transition.IsTransitioning, "the first call should start a transition.");

            // Fire a second call mid fade-out (well before FadeOutDuration elapses).
            int secondCallbackCount = 0;
            transition.TransitionTo(() => secondCallbackCount++);

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + 0.2f);

            Assert.AreEqual(1, firstCallbackCount, "the first (accepted) transition's callback should fire exactly once.");
            Assert.AreEqual(0, secondCallbackCount, "the second (rejected, re-entrant) call's callback must never fire — TransitionTo was a no-op while already transitioning.");
            Assert.IsFalse(transition.IsTransitioning, "should be clear again once the single accepted transition's full sequence completed.");
        }

        /// <summary>The actual click-blocking BEHAVIOR (not just the
        /// raycastTarget flag — see SceneTransitionFoundationTests' note on why that alone is
        /// vacuous). A live EventSystem + GraphicRaycaster is required for EventSystem.RaycastAll to
        /// produce a meaningful result, which is why this lives in PlayMode, not EditMode.</summary>
        [UnityTest]
        public IEnumerator FadeOverlay_WhileActive_BlocksRaycastsAtScreenCenter()
        {
            // Not wrapped in try/finally — `yield return` is illegal inside a finally block (C#
            // CS1625). Destroyed explicitly at the end of the method body instead; NUnit still runs
            // UnityTearDown afterward regardless of whether an assertion above threw.
            //
            // InputSystemUIInputModule, NOT StandaloneInputModule (confirmed via a real failing run):
            // this project's Active Input Handling is Input System package only (matches
            // MainMenuSceneBuilder/GameSceneBuilder's own BuildEventSystem convention) —
            // StandaloneInputModule polls the legacy UnityEngine.Input class internally and throws
            // "you have switched active Input handling to Input System package" the moment anything
            // (RaycastAll included) touches it.
            var eventSystemGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystemGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var transition = SceneTransition.EnsureInstance();
            var overlay = FindOverlay(transition, "FadeOverlay");

            // Before any transition: overlay inactive, nothing to hit.
            var pointerData = new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width / 2f, Screen.height / 2f) };
            var resultsBefore = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointerData, resultsBefore);
            Assert.IsFalse(ContainsGameObject(resultsBefore, overlay.gameObject),
                "FadeOverlay must NOT be raycast-hittable before any transition has started (inactive GameObject).");

            transition.FadeOut();
            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + 0.1f);

            var resultsDuring = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointerData, resultsDuring);
            Assert.IsTrue(ContainsGameObject(resultsDuring, overlay.gameObject),
                "FadeOverlay must BE raycast-hittable while a transition is active — this is the real behavior proof B1 was missing (a GraphicRaycaster must exist on SceneTransition's canvas for this to ever be non-empty).");

            Object.Destroy(eventSystemGo);
            yield return null;
        }

        private static bool ContainsGameObject(List<RaycastResult> results, GameObject go)
        {
            foreach (var r in results)
            {
                if (r.gameObject == go)
                    return true;
            }
            return false;
        }

        /// <summary>The no-op-callback tests above only ever exercise
        /// <c>TransitionTo(Action)</c> directly — this is the one test that calls
        /// <c>TransitionTo(string)</c> itself, proving that overload actually delegates to
        /// <c>SceneManager.LoadScene(sceneName)</c> (a real scene switch, not just a callback
        /// invocation). Uses Game.unity specifically since other PlayMode tests in this project
        /// already load/unload it routinely (SceneTransitionPlayModeTests.UnityTearDown defensively
        /// unloads it too, in case this test's Single-mode load left it as the resident scene).</summary>
        [UnityTest]
        public IEnumerator TransitionToStringOverload_ActuallyLoadsTheNamedScene()
        {
            var transition = SceneTransition.EnsureInstance();

            transition.TransitionTo(SceneNames.Game);
            Assert.IsTrue(transition.IsTransitioning, "the string overload should start a transition exactly like the Action overload.");

            // TransitionRoutine's SceneManager.LoadScene(Game) call
            // (SceneTransition.cs) is SYNCHRONOUS and blocks for however long Game.unity itself takes
            // to load — unlike FadeOutDuration/FadeInDuration, that duration is NOT a fixed constant:
            // it grows with the scene's own content (the arena background-fill assets substantially
            // grew Game.unity). A fixed WaitForSecondsRealtime(fadeOut + fadeIn + small buffer) assumed
            // the load itself was near-instant, which is exactly the kind of assumption that silently
            // breaks the next time the scene grows again — poll instead, bounded by a generous ceiling
            // so a genuine hang still fails the test.
            float deadline = Time.realtimeSinceStartup + SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + MaxSceneLoadAllowanceSeconds;
            while (transition.IsTransitioning && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.AreEqual(SceneNames.Game, SceneManager.GetActiveScene().name,
                "TransitionTo(string) should delegate to SceneManager.LoadScene(sceneName) — the active scene should now be the named one.");
            Assert.IsFalse(transition.IsTransitioning, "IsTransitioning should clear once the full fade sequence (out -> load -> in) completes.");
        }
    }
}
