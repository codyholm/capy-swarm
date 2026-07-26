namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using CapySwarm.Rendering;
    using CapySwarm.Types;

    /// <summary>
    /// <see cref="AbilityStagePresentation"/>'s data contract for the three defensive abilities added
    /// alongside the offensive wave's table rows: every stage must look distinct so a player can tell
    /// base/Evolution 1/Evolution 2 apart, Picnic Patch's RingCount must actually step up at
    /// Evolution 1 (it is the one defensive ability where that channel drives the render -- see
    /// AbilitySystem.CreateCircleZoneVisual), and an out-of-range stage must clamp rather than throw,
    /// the same contract SnackToss/MudPuddle/ThunderLash already rely on.
    /// </summary>
    [TestFixture]
    public sealed class AbilityStagePresentationTests
    {
        [Test]
        [TestCase(AbilityId.PicnicPatch)]
        [TestCase(AbilityId.BubbleGuard)]
        [TestCase(AbilityId.HerdRoar)]
        public void EachDefensiveAbility_HasThreeDistinctStageVisuals(AbilityId ability)
        {
            AbilityStageVisual stage0 = AbilityStagePresentation.Get(ability, 0);
            AbilityStageVisual stage1 = AbilityStagePresentation.Get(ability, 1);
            AbilityStageVisual stage2 = AbilityStagePresentation.Get(ability, 2);

            Assert.IsFalse(VisualsMatch(stage0, stage1), $"{ability} stage 0 and stage 1 must not look identical.");
            Assert.IsFalse(VisualsMatch(stage1, stage2), $"{ability} stage 1 and stage 2 must not look identical.");
            Assert.IsFalse(VisualsMatch(stage0, stage2), $"{ability} stage 0 and stage 2 must not look identical.");
        }

        [Test]
        public void PicnicPatch_RingCountStepsUpAtEvolution1_AndStaysUpAtEvolution2()
        {
            Assert.AreEqual(1, AbilityStagePresentation.Get(AbilityId.PicnicPatch, 0).RingCount,
                "base Picnic Patch shows a single boundary ring.");
            Assert.AreEqual(2, AbilityStagePresentation.Get(AbilityId.PicnicPatch, 1).RingCount,
                "Garden Patch (Evolution 1) adds the second boundary ring.");
            Assert.AreEqual(2, AbilityStagePresentation.Get(AbilityId.PicnicPatch, 2).RingCount,
                "Grand Picnic (Evolution 2) keeps both rings; it separates itself by colour and radius, not ring count.");
        }

        [Test]
        public void Get_ClampsOutOfRangeStages_InsteadOfThrowing()
        {
            AbilityStageVisual belowRange = AbilityStagePresentation.Get(AbilityId.PicnicPatch, -5);
            AbilityStageVisual atMin = AbilityStagePresentation.Get(AbilityId.PicnicPatch, 0);
            Assert.IsTrue(VisualsMatch(belowRange, atMin), "a negative stage must clamp to stage 0, not throw.");

            AbilityStageVisual aboveRange = AbilityStagePresentation.Get(AbilityId.PicnicPatch, 99);
            AbilityStageVisual atMax = AbilityStagePresentation.Get(AbilityId.PicnicPatch, 2);
            Assert.IsTrue(VisualsMatch(aboveRange, atMax), "an out-of-range stage must clamp to stage 2, not throw.");
        }

        private static bool VisualsMatch(AbilityStageVisual a, AbilityStageVisual b)
        {
            return a.FillColor == b.FillColor && a.EdgeColor == b.EdgeColor && a.RingCount == b.RingCount;
        }
    }
}
