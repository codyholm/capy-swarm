namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Rendering;
    using CapySwarm.Types;

    /// <summary>
    /// BubbleGuard's orbiting shield-charge bubbles: charge count stays the primary, non-colour read
    /// ("how many hits are left"), while stage colour (<see cref="AbilityStagePresentation"/>'s
    /// EdgeColor) is a secondary tell layered on top of it. Covers both halves of
    /// <see cref="HerdView.SetShieldActive"/>'s <c>stage</c> parameter: the tint follows the requested
    /// stage (or falls back to the generic cyan at the sentinel stage -1, for a plain,
    /// non-BubbleGuard shield), and the visible bubble count still tracks the clamped charge count
    /// regardless of which stage is showing.
    /// </summary>
    [TestFixture]
    public sealed class BubbleGuardShieldBubbleTintTests
    {
        private static readonly Color GenericShieldBubbleColor = new Color(0.55f, 0.95f, 1f, 0.75f);

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
        }

        [Test]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void ActiveBubbles_TintToTheStageEdgeColor(int stage)
        {
            HerdView view = BuildHerd();
            Color expected = AbilityStagePresentation.Get(AbilityId.BubbleGuard, stage).EdgeColor;

            view.SetShieldActive(true, chargeCount: 3, stage: stage);

            List<SpriteRenderer> bubbles = GetVisibleBubbles(view);
            Assert.AreEqual(3, bubbles.Count, "3 charges must show 3 bubbles.");
            foreach (SpriteRenderer bubble in bubbles)
                Assert.AreEqual(expected, bubble.color, $"stage {stage} bubbles must tint to the table's EdgeColor.");
        }

        [Test]
        public void ActiveBubbles_UseGenericCyan_AtTheNoBubbleGuardSentinelStage()
        {
            HerdView view = BuildHerd();

            view.SetShieldActive(true, chargeCount: 1, stage: -1);

            List<SpriteRenderer> bubbles = GetVisibleBubbles(view);
            Assert.AreEqual(1, bubbles.Count);
            Assert.AreEqual(GenericShieldBubbleColor, bubbles[0].color,
                "a plain, non-BubbleGuard shield must keep the generic cyan tint.");
        }

        [Test]
        public void VisibleBubbleCount_TracksTheClampedChargeCount_RegardlessOfStage()
        {
            HerdView view = BuildHerd();

            view.SetShieldActive(true, chargeCount: 2, stage: 1);
            Assert.AreEqual(2, GetVisibleBubbles(view).Count, "charge count stays the primary read.");

            view.SetShieldActive(true, chargeCount: 99, stage: 2);
            Assert.AreEqual(3, GetVisibleBubbles(view).Count,
                "the visible count clamps to the shield's bubble cap even when charges exceed it.");

            view.SetShieldActive(false, chargeCount: 3, stage: 2);
            Assert.AreEqual(0, GetVisibleBubbles(view).Count, "an inactive shield shows no bubbles.");
        }

        /// <summary>Mirrors HerdViewVisualScaleTests.BuildHerd: configure before Awake (inactive-GO
        /// pattern) so EnsureInitialized reads the stored fields, then activate.</summary>
        private HerdView BuildHerd()
        {
            var go = new GameObject("PlayerHerd");
            _spawned.Add(go);
            go.SetActive(false);
            var view = go.AddComponent<HerdView>();
            view.Configure(true, null, null, null);
            go.SetActive(true);
            return view;
        }

        private static List<SpriteRenderer> GetVisibleBubbles(HerdView view)
        {
            var result = new List<SpriteRenderer>();
            foreach (SpriteRenderer sr in view.GetComponentsInChildren<SpriteRenderer>(includeInactive: true))
            {
                if (sr.enabled && sr.name.StartsWith("ShieldBubble"))
                    result.Add(sr);
            }
            return result;
        }
    }
}
