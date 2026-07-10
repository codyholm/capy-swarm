namespace CapySwarm.Tests
{
    using System.Linq;
    using NUnit.Framework;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;
    using CapySwarm.UI;

    /// <summary>
    /// The SAVED <c>Assets/CapySwarm/Content/Prefabs/UI/TutorialOverlay.prefab</c> asset (built by
    /// <c>Editor.Build.TutorialOverlayPrefabBuilder</c>) carries every <see cref="TutorialOverlay"/>
    /// serialized reference wired (all 4 pages, all 4 dots), has no missing-script GameObjects, starts
    /// with only the first page active, and every real <see cref="Button"/> meets the project's 44px
    /// touch-target floor (mirrors <c>ConfirmModalPrefabTests</c>'/<c>SkinCardPrefabTests</c>' identical
    /// audit convention).
    ///
    /// The prefab path is duplicated as a local constant rather than referencing
    /// <c>CapySwarm.Editor.Build.TutorialOverlayPrefabBuilder.PrefabPath</c> directly — EditMode test
    /// assemblies don't reference the Editor-only Build assembly (same reason every sibling prefab
    /// test's path constant is local).
    /// </summary>
    [TestFixture]
    public sealed class TutorialOverlayPrefabTests
    {
        private const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/TutorialOverlay.prefab";

        private static readonly (string Header, string Body)[] ExpectedPages =
        {
            ("🕹️ Movement",
                "Touch: Drag the joystick to move\nDesktop: WASD or Arrow keys\n\nYour capy follows where you lead!"),
            ("🍎 Food & Growth",
                "Collect food to grow your swarm\nEach food = +1 follower\n\nBigger swarm = higher score!"),
            ("⚔️ Battles & Obstacles",
                "Collide with smaller herds to absorb them\nAvoid larger herds — you'll shrink!\n\nWatch out for obstacles ⚠️"),
            ("🎮 Modes & Power-ups",
                "BATTLE: 3 lives, survive as long as you can\nChoose upgrades every score threshold\n\nPickups:\n🛡️ Shield — blocks one hit\n💚 Energy — restores a life (Battle only)"),
        };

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
            Assert.IsNotNull(prefab, $"TutorialOverlay prefab not found at {PrefabPath} (run TutorialOverlayPrefabBuilder.BuildAll).");
            _instance = Object.Instantiate(prefab);
            return _instance;
        }

        [Test]
        public void Prefab_CarriesATutorialOverlayComponent()
        {
            var instance = Instantiate();
            Assert.IsNotNull(instance.GetComponent<TutorialOverlay>(), "TutorialOverlay.prefab root must carry a TutorialOverlay component.");
        }

        [Test]
        public void Prefab_HasFourPagesAndFourDots_AllWired()
        {
            var overlay = Instantiate().GetComponent<TutorialOverlay>();
            var so = new SerializedObject(overlay);

            var pagesProp = so.FindProperty("_pages");
            Assert.AreEqual(4, pagesProp.arraySize, "TutorialOverlay._pages must have four entries.");
            for (int i = 0; i < pagesProp.arraySize; i++)
                Assert.IsNotNull(pagesProp.GetArrayElementAtIndex(i).objectReferenceValue, $"TutorialOverlay._pages[{i}] not wired.");

            var dotsProp = so.FindProperty("_dots");
            Assert.AreEqual(4, dotsProp.arraySize, "TutorialOverlay._dots must have four entries.");
            for (int i = 0; i < dotsProp.arraySize; i++)
                Assert.IsNotNull(dotsProp.GetArrayElementAtIndex(i).objectReferenceValue, $"TutorialOverlay._dots[{i}] not wired.");

            Assert.IsNotNull(so.FindProperty("_prevButton").objectReferenceValue, "TutorialOverlay._prevButton not wired.");
            Assert.IsNotNull(so.FindProperty("_nextButton").objectReferenceValue, "TutorialOverlay._nextButton not wired.");
            Assert.IsNotNull(so.FindProperty("_closeButton").objectReferenceValue, "TutorialOverlay._closeButton not wired.");
        }

        [Test]
        public void Prefab_OnlyTheFirstPageIsActiveInTheSavedAsset()
        {
            var overlay = Instantiate().GetComponent<TutorialOverlay>();
            var so = new SerializedObject(overlay);
            var pagesProp = so.FindProperty("_pages");

            var page0 = (GameObject)pagesProp.GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.IsTrue(page0.activeSelf, "Page1 must start active in the saved prefab.");

            for (int i = 1; i < pagesProp.arraySize; i++)
            {
                var page = (GameObject)pagesProp.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.IsFalse(page.activeSelf, $"Page{i + 1} must start inactive in the saved prefab.");
            }
        }

        // ==================== emoji parity / tofu ====================

        [Test]
        public void Prefab_TitleLabel_MatchesLabStringWithEmojiRestored()
        {
            var instance = Instantiate();
            var title = instance.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.gameObject.name == "TitleLabel");

            // Baked through EmojiTextUtil.Apply at build time, so the saved text is the sanitized
            // sprite-tag form — pinning against Sanitize(...) proves both the restored copy and the
            // no-raw-literal (no-tofu) fix in one assertion.
            Assert.AreEqual(EmojiTextUtil.Sanitize("❓ How to Play"), title.text);
        }

        [Test]
        public void Prefab_PageHeadersAndBodies_MatchLabStringsWithEmojiRestored()
        {
            var overlay = Instantiate().GetComponent<TutorialOverlay>();
            var so = new SerializedObject(overlay);
            var pagesProp = so.FindProperty("_pages");

            Assert.AreEqual(ExpectedPages.Length, pagesProp.arraySize);
            for (int i = 0; i < ExpectedPages.Length; i++)
            {
                var page = (GameObject)pagesProp.GetArrayElementAtIndex(i).objectReferenceValue;
                var header = page.transform.Find("Header").GetComponent<TextMeshProUGUI>();
                var body = page.transform.Find("Body").GetComponent<TextMeshProUGUI>();

                Assert.AreEqual(EmojiTextUtil.Sanitize(ExpectedPages[i].Header), header.text, $"Page{i + 1} header mismatch.");
                Assert.AreEqual(EmojiTextUtil.Sanitize(ExpectedPages[i].Body), body.text, $"Page{i + 1} body mismatch.");
            }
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

            // Prev/Next are owner-styled: authored with the cyan btn_secondary family, which
            // StyleFactory.ButtonStyle doesn't know about, so AnimatedButton must not restyle them.
            // Close stays component-styled: it's the gold btn_normal family, nothing else rewrites its
            // panel.
            AssertAnimatedButtonWiring(instance, "PrevButton", expectGlowPanel: true, expectOwnerStyled: true);
            AssertAnimatedButtonWiring(instance, "NextButton", expectGlowPanel: true, expectOwnerStyled: true);
            AssertAnimatedButtonWiring(instance, "CloseButton", expectGlowPanel: true, expectOwnerStyled: false);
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

            // The nav row is HorizontalLayoutGroup-driven (childControlHeight=true) — its
            // RectTransform.rect only reflects the layout-computed size after a real Canvas layout
            // pass has run (same trap every sibling prefab test documents for its own prefab).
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
