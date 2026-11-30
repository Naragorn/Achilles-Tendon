using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // A crawler knocked over (a hard hit, a kick, a telekinesis throw) went up through the game's own stand-up: its get-up
    // clip raised the body to full height (hips 0.84 m) and the crawl pose dropped it back within 0.3 s (probe
    // harness/probe/state-changes.txt, section E, run 20261130-094226). Nadi 2026-11-30: back into the crawl pose without
    // the get-up clip. It stays down while it falls, then the pins fade in as in the game's stand-up, into the crawl pose.
    public class CrawlerStepTests
    {
        private static CrawlerState Up() => new CrawlerState { ReturnDuration = 3f };

        [Fact]
        public void A_crawler_that_is_up_crawls()
        {
            Assert.Equal(CrawlerStep.Crawl, CrippleRules.CrawlerStepFor(Up()));
        }

        [Fact]
        public void A_crawler_knocked_over_stays_down_while_it_still_falls()
        {
            var state = Up();
            state.KnockedOver = true;
            Assert.Equal(CrawlerStep.StayDown, CrippleRules.CrawlerStepFor(state));
        }

        [Fact]
        public void A_crawler_knocked_over_starts_back_into_its_crawl_once_it_lies_still()
        {
            var state = Up();
            state.KnockedOver = true;
            state.LiesStill = true;
            Assert.Equal(CrawlerStep.StartReturn, CrippleRules.CrawlerStepFor(state));
        }

        [Fact]
        public void Something_else_holding_it_down_keeps_it_down()
        {
            // Grabbed, held by telekinesis, electrocuted, under water or knocked out: the game would not stand it up either.
            var state = Up();
            state.KnockedOver = true;
            state.LiesStill = true;
            state.HeldElsewhere = true;
            Assert.Equal(CrawlerStep.StayDown, CrippleRules.CrawlerStepFor(state));
        }

        [Fact]
        public void The_games_own_get_up_is_cancelled()
        {
            // Its get-up clip is what raised the crawler to full height.
            var state = Up();
            state.GettingUp = true;
            state.LiesStill = true;
            Assert.Equal(CrawlerStep.StayDown, CrippleRules.CrawlerStepFor(state));
        }

        [Fact]
        public void While_returning_the_pins_fade_in()
        {
            var state = Up();
            state.Returning = true;
            state.SinceReturn = 1.5f;
            Assert.Equal(CrawlerStep.Return, CrippleRules.CrawlerStepFor(state));
        }

        [Fact]
        public void The_return_ends_after_the_games_stand_up_time()
        {
            var state = Up();
            state.Returning = true;
            state.SinceReturn = 3f;
            Assert.Equal(CrawlerStep.EndReturn, CrippleRules.CrawlerStepFor(state));
        }

        [Fact]
        public void Without_a_fade_time_the_return_ends_at_once()
        {
            var state = Up();
            state.Returning = true;
            state.ReturnDuration = 0f;
            Assert.Equal(CrawlerStep.EndReturn, CrippleRules.CrawlerStepFor(state));
        }

        [Fact]
        public void Knocked_over_again_during_the_return_it_stays_down_until_it_lies_still()
        {
            var state = Up();
            state.Returning = true;
            state.SinceReturn = 1f;
            state.KnockedOver = true;
            Assert.Equal(CrawlerStep.StayDown, CrippleRules.CrawlerStepFor(state));
            state.LiesStill = true;
            Assert.Equal(CrawlerStep.StartReturn, CrippleRules.CrawlerStepFor(state));
        }
    }
}
