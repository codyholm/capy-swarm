namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using CapySwarm.Testing;
    using CapySwarm.Config;
    using CapySwarm.Types;
    using CapySwarm.UI;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    /// <summary>Behavior coverage for Skin Card idle-sprite presentation, fallback handling,
    /// four-state chrome, repeated refreshes, and equip/purchase request routing.</summary>
    [TestSuite]
    public sealed class SkinCardTests
    {
        private GameObject _gameObject;
        private Texture2D _texture;
        private Sprite _previewSprite;

        [TearDown]
        public void TearDown()
        {
            if (_gameObject != null)
                Object.DestroyImmediate(_gameObject);
            if (_previewSprite != null)
                Object.DestroyImmediate(_previewSprite);
            if (_texture != null)
                Object.DestroyImmediate(_texture);
        }

        [TestCase(StyleFactory.SkinVisualState.Equipped)]
        [TestCase(StyleFactory.SkinVisualState.Unlocked)]
        public void SetData_OwnedStates_ShowUntintedFullColorPreview(
            StyleFactory.SkinVisualState state)
        {
            var fixture = Build();
            Sprite preview = CreatePreviewSprite("owned-preview");
            CapySkin skin = FindSkin(state == StyleFactory.SkinVisualState.Equipped
                ? "default"
                : "banana");

            fixture.card.SetData(skin, state, preview);

            AssertBool(fixture.previewImage.enabled).IsTrue();
            AssertBool(ReferenceEquals(fixture.previewImage.sprite, preview)).IsTrue();
            AssertBool(fixture.previewImage.color == Color.white).IsTrue();
            AssertBool(fixture.previewBacking.color == Color.clear).IsTrue();
            AssertBool(fixture.fallback.enabled).IsFalse();
            AssertString(fixture.name.text).IsEqual(skin.Name.ToUpperInvariant());
            AssertBool(fixture.name.color == IdentityColor(state, ThemePalette.Load())).IsTrue();
            AssertBool(fixture.frame.CurrentStyle.Equals(StyleFactory.SkinStyle(state))).IsTrue();
            AssertBool(fixture.actionPanel.CurrentStyle.Equals(StyleFactory.SkinButtonStyle(state))).IsTrue();
        }

        [TestCase(StyleFactory.SkinVisualState.Purchasable)]
        [TestCase(StyleFactory.SkinVisualState.Locked)]
        public void SetData_UnownedStates_UseSameOpaqueBlackSilhouette(
            StyleFactory.SkinVisualState state)
        {
            var fixture = Build();
            Sprite preview = CreatePreviewSprite("unowned-preview");
            CapySkin skin = FindSkin(state == StyleFactory.SkinVisualState.Purchasable
                ? "frog"
                : "crown");
            ThemePalette palette = ThemePalette.Load();

            fixture.card.SetData(skin, state, preview);

            AssertBool(fixture.previewImage.enabled).IsTrue();
            AssertBool(ReferenceEquals(fixture.previewImage.sprite, preview)).IsTrue();
            AssertBool(fixture.previewImage.color == new Color(0f, 0f, 0f, 1f)).IsTrue();
            AssertBool(fixture.previewBacking.color == palette.NeonCyanMuted).IsTrue();
            AssertBool(fixture.fallback.enabled).IsFalse();
        }

        [TestCase]
        public void SetData_MissingPreview_ShowsFallbackWithoutAStaleSprite()
        {
            var fixture = Build();
            Sprite preview = CreatePreviewSprite("available-preview");

            fixture.card.SetData(
                FindSkin("banana"),
                StyleFactory.SkinVisualState.Unlocked,
                preview);
            fixture.card.SetData(
                FindSkin("crown"),
                StyleFactory.SkinVisualState.Locked,
                null);

            AssertBool(fixture.previewImage.enabled).IsFalse();
            AssertBool(fixture.previewImage.sprite == null).IsTrue();
            AssertBool(fixture.previewBacking.color == ThemePalette.Load().NeonCyanMuted).IsTrue();
            AssertBool(fixture.fallback.enabled).IsTrue();
            AssertString(fixture.fallback.text).IsEqual("?");
            AssertBool(fixture.fallback.color == Color.white).IsTrue();
        }

        [TestCase]
        public void SetData_RepeatedRefresh_ClearsSilhouetteAndFallbackResidue()
        {
            var fixture = Build();
            Sprite preview = CreatePreviewSprite("refresh-preview");

            fixture.card.SetData(
                FindSkin("frog"),
                StyleFactory.SkinVisualState.Purchasable,
                preview);
            AssertBool(fixture.previewImage.color == Color.black).IsTrue();

            fixture.card.SetData(
                FindSkin("banana"),
                StyleFactory.SkinVisualState.Unlocked,
                null);
            AssertBool(fixture.fallback.enabled).IsTrue();

            fixture.card.SetData(
                FindSkin("banana"),
                StyleFactory.SkinVisualState.Unlocked,
                preview);
            AssertBool(fixture.previewImage.enabled).IsTrue();
            AssertBool(ReferenceEquals(fixture.previewImage.sprite, preview)).IsTrue();
            AssertBool(fixture.previewImage.color == Color.white).IsTrue();
            AssertBool(fixture.previewBacking.color == Color.clear).IsTrue();
            AssertBool(fixture.fallback.enabled).IsFalse();
        }

        [TestCase]
        public void ActionButton_RoutesUnlockedToEquipAndPurchasableToPurchase()
        {
            var fixture = Build();
            Sprite preview = CreatePreviewSprite("action-preview");
            var equipped = new List<string>();
            var purchased = new List<string>();
            fixture.card.EquipRequested += id => equipped.Add(id);
            fixture.card.PurchaseRequested += id => purchased.Add(id);

            fixture.card.SetData(
                FindSkin("banana"),
                StyleFactory.SkinVisualState.Unlocked,
                preview);
            fixture.action.onClick.Invoke();
            fixture.card.SetData(
                FindSkin("frog"),
                StyleFactory.SkinVisualState.Purchasable,
                preview);
            fixture.action.onClick.Invoke();

            AssertInt(equipped.Count).IsEqual(1);
            AssertThat(equipped[0]).IsEqual("banana");
            AssertInt(purchased.Count).IsEqual(1);
            AssertThat(purchased[0]).IsEqual("frog");
        }

        [TestCase]
        public void ActionButton_InDisabledStates_RoutesNoRequest()
        {
            var fixture = Build();
            Sprite preview = CreatePreviewSprite("disabled-preview");
            int fired = 0;
            fixture.card.EquipRequested += _ => fired++;
            fixture.card.PurchaseRequested += _ => fired++;

            fixture.card.SetData(
                FindSkin("default"),
                StyleFactory.SkinVisualState.Equipped,
                preview);
            fixture.action.onClick.Invoke();
            fixture.card.SetData(
                FindSkin("crown"),
                StyleFactory.SkinVisualState.Locked,
                preview);
            fixture.action.onClick.Invoke();

            AssertInt(fired).IsEqual(0);
        }

        [TestCase]
        public void SetData_NullSkin_LeavesCurrentPresentationUntouched()
        {
            var fixture = Build();
            Sprite preview = CreatePreviewSprite("null-skin-preview");
            fixture.card.SetData(
                FindSkin("banana"),
                StyleFactory.SkinVisualState.Unlocked,
                preview);

            fixture.card.SetData(null, StyleFactory.SkinVisualState.Locked, null);

            AssertThat(fixture.card.CurrentSkinId).IsEqual("banana");
            AssertBool(fixture.previewImage.enabled).IsTrue();
            AssertBool(ReferenceEquals(fixture.previewImage.sprite, preview)).IsTrue();
            AssertBool(fixture.previewImage.color == Color.white).IsTrue();
            AssertBool(fixture.fallback.enabled).IsFalse();
        }

        private (SkinCard card, GlowPanel frame, Image previewBacking, Image previewImage,
            TextMeshProUGUI fallback, TextMeshProUGUI name, GlowPanel actionPanel,
            Button action, TextMeshProUGUI actionText) Build()
        {
            _gameObject = new GameObject(
                "SkinCard",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel));
            GlowPanel frame = _gameObject.GetComponent<GlowPanel>();
            frame.ApplyStyle(GlowStyle.None);

            Image previewBacking = BuildImage(_gameObject.transform, "PreviewBacking");
            Image previewImage = BuildImage(_gameObject.transform, "PreviewImage");
            TextMeshProUGUI fallback = BuildText(_gameObject.transform, "PreviewFallbackText");
            fallback.text = "?";
            TextMeshProUGUI name = BuildText(_gameObject.transform, "NameText");

            var buttonObject = new GameObject(
                "ActionButton",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(GlowPanel),
                typeof(Button));
            buttonObject.transform.SetParent(_gameObject.transform, false);
            GlowPanel actionPanel = buttonObject.GetComponent<GlowPanel>();
            actionPanel.ApplyStyle(GlowStyle.None);
            Button action = buttonObject.GetComponent<Button>();
            action.targetGraphic = buttonObject.GetComponent<Image>();
            TextMeshProUGUI actionText = BuildText(buttonObject.transform, "Label");

            SkinCard card = _gameObject.AddComponent<SkinCard>();
            var serialized = new SerializedObject(card);
            serialized.FindProperty("_framePanel").objectReferenceValue = frame;
            serialized.FindProperty("_previewBacking").objectReferenceValue = previewBacking;
            serialized.FindProperty("_previewImage").objectReferenceValue = previewImage;
            serialized.FindProperty("_previewFallbackText").objectReferenceValue = fallback;
            serialized.FindProperty("_nameText").objectReferenceValue = name;
            serialized.FindProperty("_actionButtonPanel").objectReferenceValue = actionPanel;
            serialized.FindProperty("_actionButton").objectReferenceValue = action;
            serialized.FindProperty("_actionButtonText").objectReferenceValue = actionText;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            InvokePrivate(card, "Awake");
            return (card, frame, previewBacking, previewImage, fallback, name, actionPanel, action, actionText);
        }

        private Sprite CreatePreviewSprite(string name)
        {
            _texture = new Texture2D(2, 2);
            _previewSprite = Sprite.Create(
                _texture,
                new Rect(0f, 0f, 2f, 2f),
                new Vector2(0.5f, 0.5f));
            _previewSprite.name = name;
            return _previewSprite;
        }

        private static Image BuildImage(Transform parent, string name)
        {
            var gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            gameObject.transform.SetParent(parent, false);
            return gameObject.GetComponent<Image>();
        }

        private static TextMeshProUGUI BuildText(Transform parent, string name)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            return gameObject.AddComponent<TextMeshProUGUI>();
        }

        private static Color IdentityColor(
            StyleFactory.SkinVisualState state,
            ThemePalette palette)
        {
            if (state == StyleFactory.SkinVisualState.Equipped)
                return palette.NeonCyan;
            if (state == StyleFactory.SkinVisualState.Locked)
                return palette.LockedGray;
            return Color.white;
        }

        private static CapySkin FindSkin(string id) =>
            Skins.DefaultSkins.Find(skin => skin.Id == id);

        private static void InvokePrivate(object target, string methodName)
        {
            System.Reflection.MethodInfo method = target.GetType().GetMethod(
                methodName,
                System.Reflection.BindingFlags.NonPublic
                    | System.Reflection.BindingFlags.Instance);
            AssertThat(method).IsNotNull();
            method.Invoke(target, null);
        }
    }
}
