namespace CapySwarm.Tests
{
    using System.Linq;
    using NUnit.Framework;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;
    using CapySwarm.UI;

    /// <summary>Structural proof for the generated Skin Card prefab.</summary>
    [TestFixture]
    public sealed class SkinCardPrefabTests
    {
        private const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/SkinCard.prefab";
        private const float PreviewSize = 144f;
        private const float PreviewInset = 8f;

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

        [Test]
        public void Prefab_AllSkinCardReferencesMatchAcceptedHierarchy()
        {
            GameObject instance = Instantiate();
            SkinCard card = instance.GetComponent<SkinCard>();
            Assert.IsNotNull(card, "SkinCard.prefab root must carry SkinCard.");
            GlowPanel frame = instance.GetComponent<GlowPanel>();
            RectTransform content = frame.ContentRect;
            Transform previewBacking = Find(content, "PreviewRegion/PreviewBacking");
            Transform previewImage = Find(content, "PreviewRegion/PreviewImage");
            Transform previewFallback = Find(content, "PreviewRegion/PreviewFallbackText");
            Transform name = Find(content, "RightColumn/NameText");
            Transform action = Find(content, "RightColumn/ActionButton");
            Transform actionLabel = Find(action, "Content/Label");
            var serialized = new SerializedObject(card);

            Assert.AreSame(frame, serialized.FindProperty("_framePanel").objectReferenceValue);
            Assert.AreSame(previewBacking.GetComponent<Image>(),
                serialized.FindProperty("_previewBacking").objectReferenceValue);
            Assert.AreSame(previewImage.GetComponent<Image>(),
                serialized.FindProperty("_previewImage").objectReferenceValue);
            Assert.AreSame(previewFallback.GetComponent<TextMeshProUGUI>(),
                serialized.FindProperty("_previewFallbackText").objectReferenceValue);
            Assert.AreSame(name.GetComponent<TextMeshProUGUI>(),
                serialized.FindProperty("_nameText").objectReferenceValue);
            Assert.AreSame(action.GetComponent<GlowPanel>(),
                serialized.FindProperty("_actionButtonPanel").objectReferenceValue);
            Assert.AreSame(action.GetComponent<Button>(),
                serialized.FindProperty("_actionButton").objectReferenceValue);
            Assert.AreSame(actionLabel.GetComponent<TextMeshProUGUI>(),
                serialized.FindProperty("_actionButtonText").objectReferenceValue);
            Assert.IsNull(serialized.FindProperty("_iconText"),
                "emoji identity wiring must be removed from SkinCard.");
        }

        [Test]
        public void Prefab_HierarchyUsesFixedPreviewBesideNameAndAction()
        {
            RectTransform content = Instantiate().GetComponent<GlowPanel>().ContentRect;
            CollectionAssert.AreEqual(
                new[] { "PreviewRegion", "RightColumn" },
                content.Cast<Transform>().Select(child => child.name).ToArray());
            Assert.IsNotNull(content.GetComponent<HorizontalLayoutGroup>());

            Transform preview = Find(content, "PreviewRegion");
            CollectionAssert.AreEqual(
                new[] { "PreviewBacking", "PreviewImage", "PreviewFallbackText" },
                preview.Cast<Transform>().Select(child => child.name).ToArray());
            LayoutElement previewLayout = preview.GetComponent<LayoutElement>();
            Assert.AreEqual(PreviewSize, previewLayout.preferredWidth);
            Assert.AreEqual(PreviewSize, previewLayout.preferredHeight);

            Transform right = Find(content, "RightColumn");
            CollectionAssert.AreEqual(
                new[] { "NameText", "ActionButton" },
                right.Cast<Transform>().Select(child => child.name).ToArray());
            Assert.IsNotNull(right.GetComponent<VerticalLayoutGroup>());
            Assert.IsNull(content.Find("NameRow/IconText"),
                "the previous emoji icon row must not survive regeneration.");
        }

        [Test]
        public void Prefab_PreviewPreservesAspectAndStartsInDeliberateFallbackState()
        {
            RectTransform content = Instantiate().GetComponent<GlowPanel>().ContentRect;
            Image backing = Find(content, "PreviewRegion/PreviewBacking").GetComponent<Image>();
            Image preview = Find(content, "PreviewRegion/PreviewImage").GetComponent<Image>();
            TextMeshProUGUI fallback = Find(content, "PreviewRegion/PreviewFallbackText")
                .GetComponent<TextMeshProUGUI>();

            Assert.AreEqual(ThemePalette.Load().NeonCyanMuted, backing.color);
            Assert.IsFalse(backing.raycastTarget);
            Assert.IsTrue(preview.preserveAspect);
            Assert.IsFalse(preview.enabled);
            Assert.IsNull(preview.sprite);
            Assert.IsFalse(preview.raycastTarget);
            Assert.AreEqual(new Vector2(PreviewInset, PreviewInset), preview.rectTransform.offsetMin);
            Assert.AreEqual(new Vector2(-PreviewInset, -PreviewInset), preview.rectTransform.offsetMax);
            Assert.AreEqual("?", fallback.text);
            Assert.AreSame(ThemePalette.Load().NunitoBold, fallback.font);
            Assert.AreEqual(ThemePalette.Load().SizeScale.XL, fallback.fontSize);
            Assert.IsFalse(fallback.raycastTarget);
        }

        [Test]
        public void Prefab_FontsUseAcceptedRolesAndNameIsPlainText()
        {
            RectTransform content = Instantiate().GetComponent<GlowPanel>().ContentRect;
            ThemePalette palette = ThemePalette.Load();
            TextMeshProUGUI name = Find(content, "RightColumn/NameText").GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI action = Find(content, "RightColumn/ActionButton/Content/Label")
                .GetComponent<TextMeshProUGUI>();

            Assert.AreSame(palette.NunitoBold, name.font);
            Assert.AreSame(palette.KenneyFuture, action.font);
            Assert.IsFalse(name.text.Contains("<sprite"));
            Assert.IsFalse(name.raycastTarget);
            Assert.IsFalse(action.raycastTarget);
        }

        [Test]
        public void Prefab_OuterSizeUsesStableMenuSurfaceMetrics()
        {
            RectTransform rectTransform = (RectTransform)Instantiate().transform;
            Assert.AreEqual(MenuSurfaceLayout.SkinCardWidth, rectTransform.sizeDelta.x);
            Assert.AreEqual(MenuSurfaceLayout.SkinCardHeight, rectTransform.sizeDelta.y);
        }

        [Test]
        public void Prefab_ActionButtonIsOwnerStyledWithGlowPanelWired()
        {
            Button button = Instantiate().GetComponentInChildren<Button>(true);
            Assert.IsNotNull(button, "SkinCard.prefab must contain its action Button.");
            AnimatedButton animated = button.GetComponent<AnimatedButton>();
            Assert.IsNotNull(animated);

            var serialized = new SerializedObject(animated);
            Assert.AreSame(button.GetComponent<GlowPanel>(),
                serialized.FindProperty("_glowPanel").objectReferenceValue);
            Assert.IsTrue(serialized.FindProperty("_ownerStyled").boolValue,
                "SkinCard.SetData owns the action chip's four visual states.");
            Assert.AreEqual(Navigation.Mode.Explicit, button.navigation.mode,
                "the controller fills this generated action's explicit grid links at runtime.");
        }

        [Test]
        public void Prefab_ActionButtonHasStateIndependentFocusIndicator()
        {
            Button button = Instantiate().GetComponentInChildren<Button>(true);
            ScrollFocusTarget focusTarget = button.GetComponent<ScrollFocusTarget>();
            Assert.IsNotNull(focusTarget,
                "the owner-styled action button needs separate focus chrome.");

            var serialized = new SerializedObject(focusTarget);
            Assert.IsNull(serialized.FindProperty("_owner").objectReferenceValue,
                "Skin cards do not belong to a capped scroll owner.");
            Assert.IsFalse(serialized.FindProperty("_applyGlowStyles").boolValue,
                "SkinCard.SetData remains the sole owner of action-button paint.");

            var indicator = (GameObject)serialized.FindProperty("_focusIndicator").objectReferenceValue;
            Assert.IsNotNull(indicator);
            Assert.IsFalse(indicator.activeSelf);
            CollectionAssert.AreEquivalent(
                new[] { "Top", "Bottom", "Left", "Right" },
                indicator.transform.Cast<Transform>().Select(child => child.name).ToArray());
            foreach (Image edge in indicator.GetComponentsInChildren<Image>(true))
            {
                Assert.AreEqual(ThemePalette.Load().NeonCyan, edge.color);
                Assert.IsFalse(edge.raycastTarget);
            }
        }

        [Test]
        public void Prefab_ActionButtonMeetsTouchFloor()
        {
            GameObject instance = InstantiateUnderCanvas();
            Button button = instance.GetComponentInChildren<Button>(true);
            float minimum = ThemePalette.Load().MinTouchTargetPx;
            Rect rect = ((RectTransform)button.transform).rect;

            Assert.GreaterOrEqual(rect.width, minimum,
                $"ActionButton width {rect.width}px is below {minimum}px.");
            Assert.GreaterOrEqual(rect.height, minimum,
                $"ActionButton height {rect.height}px is below {minimum}px.");
        }

        [Test]
        public void Prefab_NoGameObjectHasAMissingScript()
        {
            foreach (Transform transform in Instantiate().GetComponentsInChildren<Transform>(true))
            {
                foreach (Component component in transform.GetComponents<Component>())
                    Assert.IsNotNull(component, $"GameObject '{transform.name}' has a missing script.");
            }
        }

        private GameObject Instantiate()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"SkinCard prefab not found at {PrefabPath}.");
            _instance = Object.Instantiate(prefab);
            return _instance;
        }

        private GameObject InstantiateUnderCanvas()
        {
            var canvasObject = new GameObject("SkinCardTestCanvas", typeof(RectTransform), typeof(Canvas));
            GameObject instance = Instantiate();
            instance.transform.SetParent(canvasObject.transform, false);
            Canvas.ForceUpdateCanvases();
            _instance = canvasObject;
            return instance;
        }

        private static Transform Find(Transform root, string path)
        {
            Transform found = root.Find(path);
            Assert.IsNotNull(found, $"Missing Skin Card hierarchy path '{path}'.");
            return found;
        }
    }
}
