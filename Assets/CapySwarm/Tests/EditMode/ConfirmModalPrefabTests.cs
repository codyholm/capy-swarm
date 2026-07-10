namespace CapySwarm.Tests
{
    using System.Linq;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;
    using CapySwarm.UI;

    /// <summary>
    /// The SAVED <c>Assets/CapySwarm/Content/Prefabs/UI/ConfirmModal.prefab</c> asset (built by
    /// <c>Editor.Build.ConfirmModalPrefabBuilder</c>) carries every <see cref="ConfirmModal"/>
    /// serialized reference wired, has no missing-script GameObjects, and both real
    /// <see cref="Button"/>s meet the project's 44px touch-target floor (mirrors
    /// <c>SettingsModalPrefabTests</c>' identical audit convention).
    ///
    /// The prefab path is duplicated as a local constant rather than referencing
    /// <c>CapySwarm.Editor.Build.ConfirmModalPrefabBuilder.PrefabPath</c> directly — EditMode test
    /// assemblies don't reference the Editor-only Build assembly (same reason
    /// <c>SettingsModalPrefabTests.PrefabPath</c> is its own local constant).
    /// </summary>
    [TestFixture]
    public sealed class ConfirmModalPrefabTests
    {
        private const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/ConfirmModal.prefab";

        private GameObject _instance;

        [TearDown]
        public void TearDown()
        {
            if (_instance != null)
            {
                Object.DestroyImmediate(_instance);
                _instance = null;
            }
        }

        private GameObject Instantiate()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"ConfirmModal prefab not found at {PrefabPath} (run ConfirmModalPrefabBuilder.BuildAll).");
            _instance = Object.Instantiate(prefab);
            return _instance;
        }

        [Test]
        public void Prefab_CarriesAConfirmModalComponent()
        {
            var instance = Instantiate();
            Assert.IsNotNull(instance.GetComponent<ConfirmModal>(), "ConfirmModal.prefab root must carry a ConfirmModal component.");
        }

        [Test]
        public void Prefab_AllConfirmModalReferences_AreWired()
        {
            var modal = Instantiate().GetComponent<ConfirmModal>();
            var so = new SerializedObject(modal);

            string[] required =
            {
                "_titleLabel", "_bodyLabel",
                "_confirmButton", "_confirmButtonLabel",
                "_cancelButton", "_cancelButtonLabel",
            };

            foreach (var field in required)
                Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, $"ConfirmModal.{field} not wired.");
        }

        // ==================== animated button wiring ====================

        [Test]
        public void Prefab_EveryButton_HasAnimatedButton()
        {
            var instance = Instantiate();
            var buttons = instance.GetComponentsInChildren<Button>(true);
            Assert.IsTrue(buttons.Length > 0, "prefab must contain at least one Button.");
            foreach (var button in buttons)
            {
                Assert.IsNotNull(button.GetComponent<AnimatedButton>(),
                    $"Button '{button.name}' must carry an AnimatedButton for shared press/release feedback.");
            }
        }

        [Test]
        public void Prefab_AnimatedButtonWiring_HasCorrectOwnerBoundariesPerButton()
        {
            var instance = Instantiate();

            // Cancel is owner-styled: authored with the cyan btn_secondary family, which
            // StyleFactory.ButtonStyle doesn't know about, so AnimatedButton must not restyle it.
            // Confirm stays component-styled: it's the gold btn_normal family, nothing else rewrites
            // its panel.
            AssertAnimatedButtonWiring(instance, "CancelButton", expectGlowPanel: true, expectOwnerStyled: true);
            AssertAnimatedButtonWiring(instance, "ConfirmButton", expectGlowPanel: true, expectOwnerStyled: false);
        }

        [Test]
        public void Prefab_ButtonsUseExplicitHorizontalNavigation()
        {
            var instance = Instantiate();
            Button cancel = instance.GetComponentsInChildren<Button>(true)
                .First(button => button.gameObject.name == "CancelButton");
            Button confirm = instance.GetComponentsInChildren<Button>(true)
                .First(button => button.gameObject.name == "ConfirmButton");

            Assert.AreEqual(Navigation.Mode.Explicit, cancel.navigation.mode);
            Assert.AreSame(confirm, cancel.navigation.selectOnRight);
            Assert.AreEqual(Navigation.Mode.Explicit, confirm.navigation.mode);
            Assert.AreSame(cancel, confirm.navigation.selectOnLeft);
        }

        [Test]
        public void Prefab_ButtonsHaveVisibleStateIndependentFocusIndicators()
        {
            var instance = Instantiate();
            foreach (Button button in instance.GetComponentsInChildren<Button>(true))
            {
                ScrollFocusTarget focusTarget = button.GetComponent<ScrollFocusTarget>();
                Assert.IsNotNull(focusTarget, $"'{button.name}' must carry ScrollFocusTarget.");
                var serialized = new SerializedObject(focusTarget);
                Assert.IsNull(serialized.FindProperty("_owner").objectReferenceValue);
                GameObject indicator = (GameObject)serialized.FindProperty("_focusIndicator").objectReferenceValue;
                Assert.IsNotNull(indicator);
                Assert.IsFalse(indicator.activeSelf);
                CollectionAssert.AreEquivalent(
                    new[] { "Top", "Bottom", "Left", "Right" },
                    indicator.transform.Cast<Transform>().Select(child => child.name).ToArray());
            }
        }

        private static void AssertAnimatedButtonWiring(GameObject root, string buttonName, bool expectGlowPanel, bool expectOwnerStyled)
        {
            var button = root.GetComponentsInChildren<Button>(true).First(b => b.gameObject.name == buttonName);
            var animated = button.GetComponent<AnimatedButton>();
            Assert.IsNotNull(animated, $"'{buttonName}' must carry an AnimatedButton.");

            var so = new SerializedObject(animated);
            var glowPanel = so.FindProperty("_glowPanel").objectReferenceValue;
            if (expectGlowPanel)
            {
                Assert.AreSame(button.GetComponent<GlowPanel>(), glowPanel,
                    $"'{buttonName}' AnimatedButton._glowPanel must reference its own GlowPanel.");
            }
            else
            {
                Assert.IsNull(glowPanel, $"'{buttonName}' AnimatedButton._glowPanel must stay null — no GlowPanel on this button.");
            }

            Assert.AreEqual(expectOwnerStyled, so.FindProperty("_ownerStyled").boolValue,
                $"'{buttonName}' AnimatedButton._ownerStyled must be {expectOwnerStyled}.");
        }

        [Test]
        public void Prefab_RealButtons_MeetMinimumTouchTargetSize()
        {
            float minSize = ThemePalette.Load().MinTouchTargetPx;

            // The button row is HorizontalLayoutGroup-driven (childControlHeight=true) — its
            // RectTransform.rect only reflects the layout-computed size after a real Canvas layout
            // pass has run (same trap SettingsModalPrefabTests documents for its own prefab).
            var canvasGo = new GameObject("TouchTargetTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var instance = Instantiate();
                instance.transform.SetParent(canvasGo.transform, false);
                Canvas.ForceUpdateCanvases();

                foreach (var button in instance.GetComponentsInChildren<Button>(true))
                {
                    var rect = ((RectTransform)button.transform).rect;
                    Assert.GreaterOrEqual(rect.height, minSize,
                        $"Button '{button.name}' height {rect.height}px is below the {minSize}px touch-target minimum.");
                }
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void Prefab_NoGameObjectHasAMissingScript()
        {
            var instance = Instantiate();
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
            {
                foreach (var c in t.GetComponents<Component>())
                    Assert.IsNotNull(c, $"GameObject '{t.name}' has a missing script.");
            }
        }
    }
}
