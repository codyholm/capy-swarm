namespace CapySwarm.Tests
{
    using CapySwarm.Testing;
    using CapySwarm.UI;
    using UnityEngine;
    using UnityEngine.UI;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    // Update/coroutine loop, so the actual fade animation (StartCoroutine-driven) is not exercised
    // real screen navigation (no screens exist yet — see the class's own "idle infrastructure" note).
    //
    // an EditMode test is neither Play Mode nor a scene load, so an UNGUARDED DontDestroyOnLoad call
    // in Awake() throws InvalidOperationException and silently eats the rest of Awake() (the
    // Application.isPlaying guard was added, EnsureInstance() here would have left _canvas/_fadeOverlay
    // null with no visible test failure.
    [TestSuite]
    public class SceneTransitionFoundationTests
    {
        [TearDown]
        public void TearDown()
        {
            SceneTransition.ResetForTests();
        }

        [TestCase]
        public void EnsureInstance_InEditMode_DoesNotThrow_AndBuildsOverlays()
        {
            // AssertBool(x != null) rather than AssertThat(unityObject).IsNotNull(): UnityEngine.Object
            // subclasses define an implicit bool conversion, which C# overload resolution prefers over
            // CapySwarm.Testing.Assertions.AssertThat(object) here, silently routing to the bool-only assertion
            // (no IsNotNull()) — an explicit null check sidesteps the ambiguity entirely.
            var instance = SceneTransition.EnsureInstance();
            AssertBool(instance != null).IsTrue();

            var canvas = instance.GetComponent<Canvas>();
            AssertBool(canvas != null).IsTrue();
            AssertInt(canvas.sortingOrder).IsEqual(100);

            var fadeOverlay = instance.transform.Find("FadeOverlay");
            var screenFlash = instance.transform.Find("ScreenFlash");
            AssertBool(fadeOverlay != null).IsTrue();
            AssertBool(screenFlash != null).IsTrue();

            // Both overlays start inactive/fully transparent (pre-created, not yet triggered).
            AssertBool(fadeOverlay.gameObject.activeSelf).IsFalse();
            AssertBool(screenFlash.gameObject.activeSelf).IsFalse();

            // CanvasLayer overlay eating input during a scene change); ScreenFlash is decorative
            // alone does NOT block anything without a GraphicRaycaster on the canvas — uGUI only
            // raycasts a canvas that carries one. This flag-only assertion was the exact "vacuous"
            // check the review called out (asserted the VALUE, never the BEHAVIOR); the real
            // click-is-actually-blocked proof is SceneTransitionPlayModeTests' EventSystem.RaycastAll
            // tests, which need a live EventSystem/PointerEventData that only real Play Mode gives a
            // meaningful result for. This EditMode test still guards the cheap structural half below.
            AssertBool(fadeOverlay.GetComponent<Image>().raycastTarget).IsTrue();
            AssertBool(screenFlash.GetComponent<Image>().raycastTarget).IsFalse();

            AssertBool(instance.GetComponent<GraphicRaycaster>() != null).IsTrue();
        }

        [TestCase]
        public void EnsureInstance_CalledTwice_ReturnsTheSameInstance()
        {
            var first = SceneTransition.EnsureInstance();
            var second = SceneTransition.EnsureInstance();
            AssertBool(ReferenceEquals(first, second)).IsTrue();
        }

        [TestCase]
        public void FadeDurations_MatchDecisionLog_PointTwoOutPointThreeIn()
        {
            AssertFloat(SceneTransition.FadeOutDuration).IsEqual(0.2f);
            AssertFloat(SceneTransition.FadeInDuration).IsEqual(0.3f);
        }
    }
}
