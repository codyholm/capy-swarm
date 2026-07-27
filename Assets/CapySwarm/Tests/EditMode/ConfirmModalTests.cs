namespace CapySwarm.Tests
{
    using System.Reflection;
    using CapySwarm.Testing;
    using CapySwarm.UI;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    /// <summary>
    /// <see cref="ConfirmModal"/>: <c>Setup</c>'s title/body/button-label copy,
    /// and Confirm/Cancel both firing their respective event then destroying the modal. Mirrors
    /// <see cref="SettingsModalTests"/>'s AddComponent+SerializedObject-wiring / InvokePrivate(Awake)
    /// convention; no GlobalState dependency here (this component is purely UI plumbing), so no
    /// SavePathProvider redirection is needed.
    /// </summary>
    [TestSuite]
    public class ConfirmModalTests
    {
        private GameObject _modalGo;

        [TearDown]
        public void TearDown()
        {
            if (_modalGo != null)
                Object.DestroyImmediate(_modalGo);
        }

        private (ConfirmModal modal, TextMeshProUGUI title, TextMeshProUGUI body, Button confirmButton,
            TextMeshProUGUI confirmLabel, Button cancelButton, TextMeshProUGUI cancelLabel) Build()
        {
            _modalGo = new GameObject("ConfirmModal");

            var titleGo = new GameObject("TitleLabel", typeof(RectTransform));
            titleGo.transform.SetParent(_modalGo.transform, false);
            var title = titleGo.AddComponent<TextMeshProUGUI>();

            var bodyGo = new GameObject("BodyLabel", typeof(RectTransform));
            bodyGo.transform.SetParent(_modalGo.transform, false);
            var body = bodyGo.AddComponent<TextMeshProUGUI>();

            (Button confirmButton, TextMeshProUGUI confirmLabel) = CreateButton(_modalGo.transform, "ConfirmButton");
            (Button cancelButton, TextMeshProUGUI cancelLabel) = CreateButton(_modalGo.transform, "CancelButton");

            var modal = _modalGo.AddComponent<ConfirmModal>();
            var so = new SerializedObject(modal);
            so.FindProperty("_titleLabel").objectReferenceValue = title;
            so.FindProperty("_bodyLabel").objectReferenceValue = body;
            so.FindProperty("_confirmButton").objectReferenceValue = confirmButton;
            so.FindProperty("_confirmButtonLabel").objectReferenceValue = confirmLabel;
            so.FindProperty("_cancelButton").objectReferenceValue = cancelButton;
            so.FindProperty("_cancelButtonLabel").objectReferenceValue = cancelLabel;
            so.ApplyModifiedPropertiesWithoutUndo();
            InvokePrivate(modal, "Awake");

            return (modal, title, body, confirmButton, confirmLabel, cancelButton, cancelLabel);
        }

        private static (Button, TextMeshProUGUI) CreateButton(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var label = labelGo.AddComponent<TextMeshProUGUI>();

            return (button, label);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            AssertThat(method).IsNotNull();
            method.Invoke(target, null);
        }

        [TestCase]
        public void Setup_SetsTitleBodyAndButtonLabels()
        {
            var (_, title, body, _, confirmLabel, _, cancelLabel) = Build();

            var modal = _modalGo.GetComponent<ConfirmModal>();
            modal.Setup("Confirm Purchase", "Buy Frog Hat for 300 coins?", "Buy", "Not now");

            AssertString(title.text).IsEqual("Confirm Purchase");
            AssertString(body.text).IsEqual("Buy Frog Hat for 300 coins?");
            AssertString(confirmLabel.text).IsEqual("Buy");
            AssertString(cancelLabel.text).IsEqual("Not now");
        }

        [TestCase]
        public void Setup_NoButtonTextSpecified_DefaultsToConfirmAndCancel()
        {
            var (modal, _, _, _, confirmLabel, _, cancelLabel) = Build();

            modal.Setup("Confirm", "Are you sure?");

            AssertString(confirmLabel.text).IsEqual("Confirm");
            AssertString(cancelLabel.text).IsEqual("Cancel");
        }

        [TestCase]
        public void SelectDefaultAction_FocusesConfirmButton()
        {
            var eventSystemGo = new GameObject("EventSystem", typeof(EventSystem));
            try
            {
                EventSystem eventSystem = eventSystemGo.GetComponent<EventSystem>();
                var (modal, _, _, confirmButton, _, _, _) = Build();

                modal.SelectDefaultAction(eventSystem);

                AssertBool(eventSystem.currentSelectedGameObject == confirmButton.gameObject).IsTrue();
            }
            finally
            {
                Object.DestroyImmediate(eventSystemGo);
            }
        }

        [TestCase]
        public void ConfirmButton_FiresConfirmed_NotCancelled_AndDestroysTheModal()
        {
            var (modal, _, _, confirmButton, _, _, _) = Build();
            bool confirmed = false;
            bool cancelled = false;
            modal.Confirmed += () => confirmed = true;
            modal.Cancelled += () => cancelled = true;

            confirmButton.onClick.Invoke();

            AssertBool(confirmed).IsTrue();
            AssertBool(cancelled).IsFalse();
            // Close() uses the Application.isPlaying-guarded Destroy/DestroyImmediate split (mirrors
            // SettingsModal.Close) — DestroyImmediate takes effect synchronously outside Play Mode.
            AssertBool(modal == null).IsTrue();
        }

        [TestCase]
        public void CancelButton_FiresCancelled_NotConfirmed_AndDestroysTheModal()
        {
            var (modal, _, _, _, _, cancelButton, _) = Build();
            bool confirmed = false;
            bool cancelled = false;
            modal.Confirmed += () => confirmed = true;
            modal.Cancelled += () => cancelled = true;

            cancelButton.onClick.Invoke();

            AssertBool(cancelled).IsTrue();
            AssertBool(confirmed).IsFalse();
            AssertBool(modal == null).IsTrue();
        }
    }
}
