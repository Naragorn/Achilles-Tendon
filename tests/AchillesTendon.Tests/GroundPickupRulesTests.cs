using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    /// <summary>
    /// Nadi 2026-12-02: a crawler slid to a weapon, picked it up standing, then dropped down again at once. The game's
    /// unarmed tree picks up with the standing clip HumanPickup (PickupItem, useIK false); its IK pickup reaches the hand
    /// to the item instead, and the crawl keeps the body down.
    /// </summary>
    public class GroundPickupRulesTests
    {
        [Theory]
        [InlineData(true, false, true)]
        [InlineData(true, true, true)]
        [InlineData(false, false, false)]
        [InlineData(false, true, true)]
        public void ACrawler_PicksUpByReaching_OthersAsTheGameSet(bool crawling, bool gameUsesIK, bool usesIK)
        {
            Assert.Equal(usesIK, GroundPickupRules.UsesIK(crawling, gameUsesIK));
        }

        [Fact]
        public void TheTreeIsWalkedAgain_OnlyWhenTheBrainChangedIt()
        {
            var a = new object();
            var b = new object();
            Assert.True(GroundPickupRules.NeedsWalk(null, a));
            Assert.True(GroundPickupRules.NeedsWalk(a, b));
            Assert.False(GroundPickupRules.NeedsWalk(a, a));
            Assert.False(GroundPickupRules.NeedsWalk(a, null));
        }

        [Fact]
        public void ATreeWithoutPickupNodes_IsWalkedAgain_OnlyAfterTheRetryTime()
        {
            Assert.False(GroundPickupRules.MayRetry(10.5f, 11f));
            Assert.True(GroundPickupRules.MayRetry(11f, 11f));
            Assert.Equal(1f, GroundPickupRules.EmptyRetrySeconds);
        }
    }
}
