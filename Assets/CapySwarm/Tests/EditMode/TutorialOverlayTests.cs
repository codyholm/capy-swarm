namespace CapySwarm.Tests
{
    using CapySwarm.Testing;
    using CapySwarm.UI;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    [TestSuite]
    public class TutorialOverlayTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }

        private (TutorialOverlay overlay, GameObject[] pages, Image[] dots, Button prevButton, Button nextButton, Button closeButton) Build(int pageCount = 4)
        {
            _go = new GameObject("TutorialOverlay");

            var pages = new GameObject[pageCount];
            for (int i = 0; i < pageCount; i++)
            {
                var pageGo = new GameObject($"Page{i + 1}", typeof(RectTransform));
                pageGo.transform.SetParent(_go.transform, false);
                pages[i] = pageGo;
            }

            var dotsRowGo = new GameObject("PageIndicator", typeof(RectTransform));
            dotsRowGo.transform.SetParent(_go.transform, false);
            var dots = new Image[pageCount];
            for (int i = 0; i < pageCount; i++)
            {
                var dotGo = new GameObject($"Dot{i + 1}", typeof(RectTransform), typeof(Image));
                dotGo.transform.SetParent(dotsRowGo.transform, false);
                dots[i] = dotGo.GetComponent<Image>();
            }

            var prevButton = CreateButton("PrevButton");
            var nextButton = CreateButton("NextButton");
            var closeButton = CreateButton("CloseButton");

            var overlay = _go.AddComponent<TutorialOverlay>();
            var so = new SerializedObject(overlay);
            var pagesProp = so.FindProperty("_pages");
            pagesProp.arraySize = pages.Length;
            for (int i = 0; i < pages.Length; i++)
                pagesProp.GetArrayElementAtIndex(i).objectReferenceValue = pages[i];

            var dotsProp = so.FindProperty("_dots");
            dotsProp.arraySize = dots.Length;
            for (int i = 0; i < dots.Length; i++)
                dotsProp.GetArrayElementAtIndex(i).objectReferenceValue = dots[i];

            so.FindProperty("_prevButton").objectReferenceValue = prevButton;
            so.FindProperty("_nextButton").objectReferenceValue = nextButton;
            so.FindProperty("_closeButton").objectReferenceValue = closeButton;
            so.ApplyModifiedPropertiesWithoutUndo();

            InvokePrivate(overlay, "Awake");

            return (overlay, pages, dots, prevButton, nextButton, closeButton);
        }

        private Button CreateButton(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_go.transform, false);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            return button;
        }

        private static void InvokePrivate(object target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            AssertThat(method).IsNotNull();
            method.Invoke(target, null);
        }

        [TestCase]
        public void Awake_StartsOnPage0_OnlyFirstPageActive_PrevDisabled_NextEnabled_FirstDotBright()
        {
            var (overlay, pages, dots, prevButton, nextButton, _) = Build();

            AssertInt(overlay.CurrentPage).IsEqual(0);
            AssertBool(pages[0].activeSelf).IsTrue();
            for (int i = 1; i < pages.Length; i++)
                AssertBool(pages[i].activeSelf).IsFalse();

            AssertBool(prevButton.interactable).IsFalse();
            AssertBool(nextButton.interactable).IsTrue();

            AssertBool(dots[0].color == Color.white).IsTrue();
            for (int i = 1; i < dots.Length; i++)
                AssertBool(dots[i].color == new Color(1f, 1f, 1f, 0.35f)).IsTrue();
        }

        [TestCase]
        public void NextPressed_AdvancesOnePage_UpdatesActivePageAndDots()
        {
            var (overlay, pages, dots, _, nextButton, _) = Build();

            nextButton.onClick.Invoke();

            AssertInt(overlay.CurrentPage).IsEqual(1);
            AssertBool(pages[0].activeSelf).IsFalse();
            AssertBool(pages[1].activeSelf).IsTrue();
            AssertBool(dots[1].color == Color.white).IsTrue();
            AssertBool(dots[0].color == new Color(1f, 1f, 1f, 0.35f)).IsTrue();
        }

        [TestCase]
        public void NextPressed_RepeatedlyPastTheLastPage_ClampsAtLastPage_NextBecomesDisabled()
        {
            var (overlay, pages, _, _, nextButton, _) = Build();

            for (int i = 0; i < 10; i++)
                nextButton.onClick.Invoke();

            AssertInt(overlay.CurrentPage).IsEqual(pages.Length - 1);
            AssertBool(nextButton.interactable).IsFalse();
            AssertBool(pages[pages.Length - 1].activeSelf).IsTrue();
        }

        [TestCase]
        public void PrevPressed_AtFirstPage_IsANoOp_StaysAtPage0()
        {
            var (overlay, _, _, prevButton, _, _) = Build();

            prevButton.onClick.Invoke();

            AssertInt(overlay.CurrentPage).IsEqual(0);
        }

        [TestCase]
        public void PrevPressed_FromAMiddlePage_GoesBackOnePage()
        {
            var (overlay, pages, _, prevButton, nextButton, _) = Build();
            nextButton.onClick.Invoke();
            nextButton.onClick.Invoke(); // now on page 2.

            prevButton.onClick.Invoke();

            AssertInt(overlay.CurrentPage).IsEqual(1);
            AssertBool(pages[1].activeSelf).IsTrue();
        }

        [TestCase]
        public void LastPage_PrevReenabled_NextDisabled()
        {
            var (overlay, _, _, prevButton, nextButton, _) = Build();
            for (int i = 0; i < overlay.PageCount - 1; i++)
                nextButton.onClick.Invoke();

            AssertBool(prevButton.interactable).IsTrue();
            AssertBool(nextButton.interactable).IsFalse();
        }

        [TestCase]
        public void PageChanges_RebuildExplicitNavigationAndMoveDisabledNextSelectionToClose()
        {
            var (overlay, _, _, prevButton, nextButton, closeButton) = Build();
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.SetActive(false);
            EventSystem eventSystem = eventSystemGo.AddComponent<EventSystem>();
            InvokePrivate(eventSystem, "OnEnable");
            EventSystem.current = eventSystem;

            try
            {
                AssertBool(nextButton.navigation.mode == Navigation.Mode.Explicit).IsTrue();
                AssertBool(nextButton.navigation.selectOnDown == closeButton).IsTrue();

                eventSystem.SetSelectedGameObject(nextButton.gameObject);
                for (int i = 0; i < overlay.PageCount - 1; i++)
                    nextButton.onClick.Invoke();

                AssertBool(nextButton.interactable).IsFalse();
                AssertBool(eventSystem.currentSelectedGameObject == closeButton.gameObject).IsTrue();
                AssertBool(closeButton.navigation.selectOnUp == prevButton).IsTrue();
                AssertBool(prevButton.navigation.selectOnDown == closeButton).IsTrue();
            }
            finally
            {
                InvokePrivate(eventSystem, "OnDisable");
                Object.DestroyImmediate(eventSystemGo);
            }
        }

        [TestCase]
        public void Disable_WhenPriorSelectionWasDestroyed_ClearsOwnedTutorialSelection()
        {
            var (overlay, _, _, _, nextButton, _) = Build();
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.SetActive(false);
            EventSystem eventSystem = eventSystemGo.AddComponent<EventSystem>();
            InvokePrivate(eventSystem, "OnEnable");
            EventSystem.current = eventSystem;
            var prior = new GameObject("Prior", typeof(RectTransform), typeof(Button));

            try
            {
                eventSystem.SetSelectedGameObject(prior);
                InvokePrivate(overlay, "OnEnable");
                AssertBool(eventSystem.currentSelectedGameObject == nextButton.gameObject).IsTrue();
                Object.DestroyImmediate(prior);

                InvokePrivate(overlay, "OnDisable");

                AssertBool(eventSystem.currentSelectedGameObject == null).IsTrue();
            }
            finally
            {
                if (prior != null)
                    Object.DestroyImmediate(prior);
                InvokePrivate(eventSystem, "OnDisable");
                Object.DestroyImmediate(eventSystemGo);
            }
        }

        [TestCase]
        public void Disable_WhenSelectionMovedOutsideTutorial_DoesNotOverwriteIt()
        {
            var (overlay, _, _, _, nextButton, _) = Build();
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.SetActive(false);
            EventSystem eventSystem = eventSystemGo.AddComponent<EventSystem>();
            InvokePrivate(eventSystem, "OnEnable");
            EventSystem.current = eventSystem;
            var prior = new GameObject("Prior", typeof(RectTransform), typeof(Button));
            var external = new GameObject("External", typeof(RectTransform), typeof(Button));

            try
            {
                eventSystem.SetSelectedGameObject(prior);
                InvokePrivate(overlay, "OnEnable");
                AssertBool(eventSystem.currentSelectedGameObject == nextButton.gameObject).IsTrue();
                eventSystem.SetSelectedGameObject(external);

                InvokePrivate(overlay, "OnDisable");

                AssertBool(eventSystem.currentSelectedGameObject == external).IsTrue();
            }
            finally
            {
                Object.DestroyImmediate(prior);
                Object.DestroyImmediate(external);
                InvokePrivate(eventSystem, "OnDisable");
                Object.DestroyImmediate(eventSystemGo);
            }
        }

        [TestCase]
        public void ClosePressed_FiresClosed_AndDestroysTheOverlay()
        {
            var (overlay, _, _, _, _, closeButton) = Build();
            bool closedFired = false;
            overlay.Closed += () => closedFired = true;

            closeButton.onClick.Invoke();

            AssertBool(closedFired).IsTrue();
            // Close() uses the Application.isPlaying-guarded Destroy/DestroyImmediate split (mirrors
            // SettingsModal/ConfirmModal.Close) — DestroyImmediate takes effect synchronously here.
            AssertBool(overlay == null).IsTrue();
        }
    }
}
