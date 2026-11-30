using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // A sitting crawler went knees -> butt -> knees within half a second (Nadi 2026-11-30, knockdown film at 0:06): the AI
    // moves in bursts and the crawler sat down in every pause. Measured over 110 pauses between crawl bursts (today's runs):
    // median 0.33 s, 91 % up to 1.0 s, 95 % up to 1.5 s. It now stays on its knees for Sit Down Delay before it sits.
    public class CrawlHoldTests
    {
        [Fact]
        public void A_short_pause_keeps_the_crawl_pose()
        {
            Assert.True(CrawlGaitRules.HoldsCrawlPose(moving: false, sinceStopped: 0.4f, sitDownDelay: 1.5f));
        }

        [Fact]
        public void After_the_delay_it_sits_down()
        {
            Assert.False(CrawlGaitRules.HoldsCrawlPose(false, 1.5f, 1.5f));
        }

        [Fact]
        public void Moving_is_crawling_not_holding()
        {
            Assert.False(CrawlGaitRules.HoldsCrawlPose(true, 0f, 1.5f));
        }

        [Fact]
        public void A_delay_of_0_sits_down_at_once_as_before()
        {
            Assert.False(CrawlGaitRules.HoldsCrawlPose(false, 0f, 0f));
        }

        [Fact]
        public void The_hold_keeps_the_direction_of_the_last_crawl_at_the_slowest_crawl()
        {
            var forward = CrawlGaitRules.HoldGait(0.5f, 0.02f);
            Assert.Equal(CrawlGaitRules.KneelHoldSpeed, forward.Speed, 4);
            Assert.Equal(0.0048f, forward.Strafe, 4);

            var backward = CrawlGaitRules.HoldGait(-0.3f, 0f);
            Assert.Equal(-CrawlGaitRules.KneelHoldSpeed, backward.Speed, 4);
            Assert.Equal(0f, backward.Strafe, 4);

            var sideways = CrawlGaitRules.HoldGait(0.05f, -0.4f);
            Assert.Equal(0.015f, sideways.Speed, 4);
            Assert.Equal(-CrawlGaitRules.KneelHoldSpeed, sideways.Strafe, 4);
        }

        [Fact]
        public void Without_a_direction_the_hold_is_forward()
        {
            var gait = CrawlGaitRules.HoldGait(0f, 0f);
            Assert.Equal(CrawlGaitRules.KneelHoldSpeed, gait.Speed, 4);
            Assert.Equal(0f, gait.Strafe, 4);
        }
    }
}
