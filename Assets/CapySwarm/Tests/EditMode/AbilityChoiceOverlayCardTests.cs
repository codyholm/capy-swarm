namespace CapySwarm.Tests
{
    using System.Reflection;
    using NUnit.Framework;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// EditMode coverage for <see cref="AbilityChoiceOverlayController"/>'s evolution-card
    /// branch: a tier-3/tier-5 pick that crosses a stage boundary on an ability the player already
    /// owns (<see cref="AbilityChoiceSystem.DidCrossStageBoundary"/>) renders as an EVOLUTION card
    /// instead of a normal one. Follows the <c>PauseMenuWiringTests</c> precedent: <c>AddComponent</c>
    /// + reflection wires the private <c>[SerializeField] _cards</c> array (no prod test-hook), then
    /// the real public <see cref="AbilityChoiceOverlayController.ShowChoices"/> seam is driven and
    /// assertions read the SAME <see cref="AbilityCardView"/> component references the test built --
    /// no getter needed, since the test keeps its own handles to the exact objects it wired in.
    /// Scene-level (builder-wired) rendering is <c>AbilityChoiceOverlayEvolutionCardTests</c>' job.
    /// </summary>
    [TestFixture]
    public sealed class AbilityChoiceOverlayCardTests
    {
        private GameObject _root;
        private AbilityChoiceOverlayController _controller;
        private AbilityCardView _card;
        private RoundState _state;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("AbilityChoiceOverlayCardTestRoot");

            var controllerGo = new GameObject("Controller");
            controllerGo.transform.SetParent(_root.transform, false);
            _controller = controllerGo.AddComponent<AbilityChoiceOverlayController>();

            _card = BuildCardView("Card0");
            SetField(_controller, "_cards", new[] { _card });

            _state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(_state);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            _controller = null;
            _card = null;
            _state = null;
        }

        private AbilityCardView BuildCardView(string name)
        {
            var buttonGo = new GameObject($"{name}_Button", typeof(RectTransform));
            buttonGo.transform.SetParent(_root.transform, false);
            var button = buttonGo.AddComponent<Button>();
            buttonGo.AddComponent<Image>();
            var group = buttonGo.AddComponent<CanvasGroup>();

            var labelGo = new GameObject($"{name}_Label", typeof(RectTransform));
            labelGo.transform.SetParent(_root.transform, false);
            var label = labelGo.AddComponent<TextMeshProUGUI>();

            var frameGo = new GameObject($"{name}_Frame", typeof(RectTransform));
            frameGo.transform.SetParent(_root.transform, false);
            var frame = frameGo.AddComponent<Image>();
            frameGo.SetActive(false); // matches GameSceneBuilder.BuildAbilityCard's hidden-by-default state

            var headerGo = new GameObject($"{name}_Header", typeof(RectTransform));
            headerGo.transform.SetParent(_root.transform, false);
            var header = headerGo.AddComponent<TextMeshProUGUI>();
            headerGo.SetActive(false);

            return new AbilityCardView { Button = button, Label = label, Group = group, Frame = frame, Header = header };
        }

        private void ShowSingleChoice(AbilityId id)
        {
            _controller.ShowChoices(new[] { id }, _state, AbilityChoiceOverlayOptions.Default);
        }

        // ==================== normal cards keep today's exact rendering ====================

        [Test]
        public void FreshGrant_TierOneCard_RendersNormally_NoEvolutionTreatment()
        {
            ShowSingleChoice(AbilityId.SnackToss);

            Assert.AreEqual("Snack Toss\nToss targeted snacks at nearby enemies.\n[0/5] New: Throw 1 snack", _card.Label.text);
            Assert.IsFalse(_card.Frame.gameObject.activeSelf, "a tier-1 pick must not show the evolution frame.");
            Assert.IsFalse(_card.Header.gameObject.activeSelf, "a tier-1 pick must not show the evolution header.");
        }

        [Test]
        public void OwnedAbility_ThreeToFourTransition_RendersNormally_NoEvolutionTreatment()
        {
            // Tier 3->4 stays within Evolution 1 (GetStageForTier(3) == GetStageForTier(4)) -- not a
            // boundary crossing, so this must render exactly like any other non-evolution upgrade.
            AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);

            ShowSingleChoice(AbilityId.SnackToss);

            Assert.AreEqual("Snack Toss\nToss targeted snacks at nearby enemies.\n[3/5] Next: Harder hits", _card.Label.text);
            Assert.IsFalse(_card.Frame.gameObject.activeSelf);
            Assert.IsFalse(_card.Header.gameObject.activeSelf);
        }

        // ==================== evolution boundary crossings ====================

        [Test]
        public void TwoToThreeTransition_RendersEvolutionOne_ShowsHeaderAndTintsFrame()
        {
            AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);

            ShowSingleChoice(AbilityId.SnackToss);

            Assert.AreEqual("Snack Volley\nToss targeted snacks at nearby enemies.\nEVOLVE: Snack Volley - Throw 2 snacks", _card.Label.text);
            Assert.IsTrue(_card.Frame.gameObject.activeSelf, "a 2->3 evolution pick must show the frame.");
            Assert.IsTrue(_card.Header.gameObject.activeSelf, "a 2->3 evolution pick must show the header.");
        }

        [Test]
        public void FourToFiveTransition_RendersEvolutionTwo_WithADistinctTintFromEvolutionOne()
        {
            for (int i = 0; i < 4; i++)
                AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);

            ShowSingleChoice(AbilityId.SnackToss);

            Assert.AreEqual("Buffet Barrage\nToss targeted snacks at nearby enemies.\nEVOLVE: Buffet Barrage - Throw 3 snacks", _card.Label.text);
            Assert.IsTrue(_card.Frame.gameObject.activeSelf, "a 4->5 evolution pick must show the frame.");
            Assert.IsTrue(_card.Header.gameObject.activeSelf, "a 4->5 evolution pick must show the header.");

            Color evolution2Tint = _card.Frame.color;

            // Reset and re-render the SAME card as an Evolution 1 pick -- Evo1 and Evo2 must
            // use two distinct tints.
            AbilityChoiceSystem.ResetForNewRound(_state);
            AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);
            ShowSingleChoice(AbilityId.SnackToss);

            Assert.AreNotEqual(evolution2Tint, _card.Frame.color, "Evolution 1 and Evolution 2 must use distinct frame tints.");
        }

        // ==================== reroll/reshuffle resets a stale evolution treatment ====================

        [Test]
        public void CardReshuffledFromEvolutionToNormalAbility_HidesThePreviousEvolutionTreatment()
        {
            AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(_state, AbilityId.SnackToss);
            ShowSingleChoice(AbilityId.SnackToss);
            Assert.IsTrue(_card.Frame.gameObject.activeSelf, "setup sanity: the card starts as an evolution pick.");

            ShowSingleChoice(AbilityId.MudPuddle); // fresh grant in the same card slot -- a reroll's shape

            Assert.IsFalse(_card.Frame.gameObject.activeSelf, "re-rendering the same card slot with a normal pick must clear the stale evolution frame.");
            Assert.IsFalse(_card.Header.gameObject.activeSelf, "re-rendering the same card slot with a normal pick must clear the stale evolution header.");
        }

        // ==================== helper: wire a private serialized field (no prod test-hook) ====================

        private static void SetField(object obj, string name, object value)
        {
            FieldInfo field = obj.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Private field '{name}' not found on {obj.GetType().Name} -- rename/refactor?");
            field.SetValue(obj, value);
        }
    }
}
