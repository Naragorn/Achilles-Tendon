using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // Mod off with Stand Up When Disabled: every crippled NPC gets up through the game's own stand-up. A crawler is a
    // standing ragdoll held low; ending its crawl in place snapped the animator's Height from the crawl value to 1 in
    // one frame and the body sprang up (probe harness/probe/state-changes.txt, section C). It is put on the ground first.
    public class ReleaseRulesTests
    {
        [Fact]
        public void A_crawler_is_put_on_the_ground_before_the_game_stands_it_up()
        {
            Assert.Equal(ReleaseAction.KnockDownThenRemoveHold, CrippleRules.ReleaseFor(crawling: true));
        }

        [Fact]
        public void An_npc_lying_flat_only_loses_the_hold()
        {
            Assert.Equal(ReleaseAction.RemoveHold, CrippleRules.ReleaseFor(crawling: false));
        }
    }
}
