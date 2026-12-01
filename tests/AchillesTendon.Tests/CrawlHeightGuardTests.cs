using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    /// <summary>
    /// Headset run 2026-12-01 (Nadi: "eier kick oder heels teilweise flickert der npc zwischen stehen und kniend oder
    /// stehend und auf dem po sitzend"). Player.log, Achilles FRAME trace: the animator height went 0.2 -> 1.0 -> 0.2.
    /// (1) A sitter, one frame (20:08:06.376) where the brain's defense switched off (def=True -> False): the game's
    ///     BrainModuleDefense.StopDefense writes height 1 for a living creature; its blocking IK writes 0.5-1 too.
    /// (2) Kneelers knocked over and back in the crawl (20:25:31, 20:43:44): height 1 for about 0.65 s, the fall-forward
    ///     clip from the cut was still pending and FallHoldsStanding held it standing again.
    /// </summary>
    public class CrawlHeightGuardTests
    {
        [Theory]
        [InlineData(true, true, true)] // a crawler the brain defends with: taken off before the game raises it
        [InlineData(true, false, false)]
        [InlineData(false, true, false)] // a standing NPC defends as the game wants
        [InlineData(false, false, false)]
        public void A_crawler_never_stays_in_the_games_defense(bool crawling, bool defending, bool clears)
        {
            Assert.Equal(clears, CrawlHeightGuard.ClearsDefense(crawling, defending));
        }

        [Fact]
        public void A_crawlers_defense_never_raises_the_body_with_its_blocking_IK()
        {
            Assert.False(CrawlHeightGuard.BlockingIK(crawling: true));
            Assert.True(CrawlHeightGuard.BlockingIK(crawling: false));
        }

        [Theory]
        [InlineData(FallPhase.Starting, true)]
        [InlineData(FallPhase.Playing, true)]
        [InlineData(FallPhase.Done, false)]
        [InlineData(FallPhase.None, false)]
        public void A_knockdown_ends_a_pending_fall_forward(FallPhase phase, bool pending)
        {
            Assert.Equal(pending, CrawlHeightGuard.KnockdownDropsFall(phase));
        }
    }
}
