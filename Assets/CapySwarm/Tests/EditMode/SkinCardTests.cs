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

    /// <summary>
    /// refresh (emoji-prefixed name/color, card frame via <see cref="StyleFactory.SkinStyle"/>, action
    /// button label/interactable/style via <see cref="StyleFactory.SkinButtonStyle"/>) across all four
    /// <see cref="StyleFactory.SkinVisualState"/> states, and the Equip/Purchase request events.
    /// Mirrors <see cref="ArenaCardTests"/>'s AddComponent+SerializedObject-wiring convention, invoking
    /// SkinCard's Awake only wires a click listener, no singleton init, but the same caution applies).
    /// </summary>
    [TestSuite]
    public class SkinCardTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }

        private (SkinCard card, GlowPanel framePanel, TextMeshProUGUI nameText, GlowPanel actionButtonPanel,
            Button actionButton, TextMeshProUGUI actionButtonText) Build()
        {
            _go = new GameObject("SkinCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel));
            var framePanel = _go.GetComponent<GlowPanel>();
            framePanel.ApplyStyle(GlowStyle.None);

            var nameGo = new GameObject("NameText", typeof(RectTransform));
            nameGo.transform.SetParent(_go.transform, false);
            var nameText = nameGo.AddComponent<TextMeshProUGUI>();

            var buttonGo = new GameObject("ActionButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button));
            buttonGo.transform.SetParent(_go.transform, false);
            var actionButtonPanel = buttonGo.GetComponent<GlowPanel>();
            actionButtonPanel.ApplyStyle(GlowStyle.None);
            var actionButton = buttonGo.GetComponent<Button>();
            actionButton.targetGraphic = buttonGo.GetComponent<Image>();

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(buttonGo.transform, false);
            var actionButtonText = labelGo.AddComponent<TextMeshProUGUI>();

            var card = _go.AddComponent<SkinCard>();
            var so = new SerializedObject(card);
            so.FindProperty("_framePanel").objectReferenceValue = framePanel;
            so.FindProperty("_nameText").objectReferenceValue = nameText;
            so.FindProperty("_actionButtonPanel").objectReferenceValue = actionButtonPanel;
            so.FindProperty("_actionButton").objectReferenceValue = actionButton;
            so.FindProperty("_actionButtonText").objectReferenceValue = actionButtonText;
            so.ApplyModifiedPropertiesWithoutUndo();

            InvokePrivate(card, "Awake");

            return (card, framePanel, nameText, actionButtonPanel, actionButton, actionButtonText);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            AssertThat(method).IsNotNull();
            method.Invoke(target, null);
        }

        private static CapySkin FindSkin(string id) => Skins.DefaultSkins.Find(s => s.Id == id);

        [TestCase]
        public void SetData_Equipped_ShowsCyanEquippedText_DisablesButton_UsesEquippedStyles()
        {
            var (card, framePanel, nameText, actionButtonPanel, actionButton, actionButtonText) = Build();
            var skin = FindSkin("default");

            card.SetData(skin, StyleFactory.SkinVisualState.Equipped);

            AssertString(nameText.text).Contains("CLASSIC CAPY");
            AssertBool(nameText.color == new Color(0f, 0.83f, 0.83f, 1f)).IsTrue();
            AssertString(actionButtonText.text).IsEqual("EQUIPPED");
            AssertBool(actionButton.interactable).IsFalse();
            AssertBool(framePanel.CurrentStyle.Equals(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Equipped))).IsTrue();
            AssertBool(actionButtonPanel.CurrentStyle.Equals(StyleFactory.SkinButtonStyle(StyleFactory.SkinVisualState.Equipped))).IsTrue();
            AssertThat(card.CurrentSkinId).IsEqual("default");
        }

        [TestCase]
        public void SetData_Unlocked_ShowsWhiteEquipText_EnablesButton_UsesUnlockedCardStyleAndNormalButtonStyle()
        {
            var (card, framePanel, nameText, actionButtonPanel, actionButton, actionButtonText) = Build();
            var skin = FindSkin("banana");

            card.SetData(skin, StyleFactory.SkinVisualState.Unlocked);

            AssertBool(nameText.color == Color.white).IsTrue();
            AssertString(actionButtonText.text).IsEqual("EQUIP");
            AssertBool(actionButton.interactable).IsTrue();
            AssertBool(framePanel.CurrentStyle.Equals(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Unlocked))).IsTrue();
            // Unlocked's active EQUIP button falls through to the plain theme Button style (BtnNormal) —
            // no dedicated "unlocked active" preset, per StyleFactory.SkinButtonStyle's own doc.
            AssertBool(actionButtonPanel.CurrentStyle.Equals(StyleFactory.BtnNormal())).IsTrue();
        }

        [TestCase]
        public void SetData_Purchasable_ShowsBuyPriceButtonActive_UsesPurchasableCardStyleAndNormalButtonStyle()
        {
            var (card, framePanel, _, actionButtonPanel, actionButton, actionButtonText) = Build();
            var skin = FindSkin("frog"); // price 300

            card.SetData(skin, StyleFactory.SkinVisualState.Purchasable);

            AssertString(actionButtonText.text).Contains("BUY 300");
            AssertBool(actionButton.interactable).IsTrue();
            AssertBool(framePanel.CurrentStyle.Equals(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Purchasable))).IsTrue();
            AssertBool(actionButtonPanel.CurrentStyle.Equals(StyleFactory.BtnNormal())).IsTrue();
        }

        [TestCase]
        public void SetData_Locked_ShowsBuyPriceButtonDisabled_UsesLockedStylesForBothLayers()
        {
            var (card, framePanel, _, actionButtonPanel, actionButton, actionButtonText) = Build();
            var skin = FindSkin("crown"); // price 800

            card.SetData(skin, StyleFactory.SkinVisualState.Locked);

            AssertString(actionButtonText.text).Contains("BUY 800");
            AssertBool(actionButton.interactable).IsFalse();
            AssertBool(framePanel.CurrentStyle.Equals(StyleFactory.SkinStyle(StyleFactory.SkinVisualState.Locked))).IsTrue();
            AssertBool(actionButtonPanel.CurrentStyle.Equals(StyleFactory.SkinButtonStyle(StyleFactory.SkinVisualState.Locked))).IsTrue();
        }

        [TestCase]
        public void EquipRequested_FiresWithCurrentSkinId_WhenUnlockedAndActionInvoked()
        {
            var (card, _, _, _, _, _) = Build();
            card.SetData(FindSkin("banana"), StyleFactory.SkinVisualState.Unlocked);

            var equipped = new List<string>();
            var purchased = new List<string>();
            card.EquipRequested += id => equipped.Add(id);
            card.PurchaseRequested += id => purchased.Add(id);

            InvokePrivate(card, "OnActionClicked");

            AssertInt(equipped.Count).IsEqual(1);
            AssertThat(equipped[0]).IsEqual("banana");
            AssertInt(purchased.Count).IsEqual(0);
        }

        [TestCase]
        public void PurchaseRequested_FiresWithCurrentSkinId_WhenPurchasableAndActionInvoked()
        {
            var (card, _, _, _, _, _) = Build();
            card.SetData(FindSkin("frog"), StyleFactory.SkinVisualState.Purchasable);

            var equipped = new List<string>();
            var purchased = new List<string>();
            card.EquipRequested += id => equipped.Add(id);
            card.PurchaseRequested += id => purchased.Add(id);

            InvokePrivate(card, "OnActionClicked");

            AssertInt(purchased.Count).IsEqual(1);
            AssertThat(purchased[0]).IsEqual("frog");
            AssertInt(equipped.Count).IsEqual(0);
        }

        [TestCase]
        public void ActionInvoked_WhileEquippedOrLocked_FiresNeitherEvent()
        {
            var (card, _, _, _, _, _) = Build();
            var fired = 0;
            card.EquipRequested += _ => fired++;
            card.PurchaseRequested += _ => fired++;

            card.SetData(FindSkin("default"), StyleFactory.SkinVisualState.Equipped);
            InvokePrivate(card, "OnActionClicked");

            card.SetData(FindSkin("crown"), StyleFactory.SkinVisualState.Locked);
            InvokePrivate(card, "OnActionClicked");

            AssertInt(fired).IsEqual(0);
        }

        [TestCase]
        public void SetData_CalledRepeatedly_RefreshesToTheNewSkinEachTime()
        {
            var (card, _, nameText, _, actionButton, actionButtonText) = Build();

            card.SetData(FindSkin("banana"), StyleFactory.SkinVisualState.Unlocked);
            AssertString(nameText.text).Contains("BANANA SUIT");
            AssertString(actionButtonText.text).IsEqual("EQUIP");
            AssertBool(actionButton.interactable).IsTrue();

            card.SetData(FindSkin("crown"), StyleFactory.SkinVisualState.Locked);
            AssertString(nameText.text).Contains("ROYAL CROWN");
            AssertString(actionButtonText.text).Contains("BUY 800");
            AssertBool(actionButton.interactable).IsFalse();
        }

        [TestCase]
        public void SetData_NullSkin_IsANoOp_DoesNotThrow()
        {
            var (card, _, nameText, _, _, _) = Build();
            nameText.text = "untouched";

            card.SetData(null, StyleFactory.SkinVisualState.Unlocked);

            AssertString(nameText.text).IsEqual("untouched");
        }
    }
}
