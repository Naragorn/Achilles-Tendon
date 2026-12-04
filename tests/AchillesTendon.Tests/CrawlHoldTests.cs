using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // A sitting crawler went knees -> butt -> knees within half a second (Nadi 2026-11-30, knockdown film at 0:06): the AI
    // moves in bursts and the crawler sat down in every pause. Measured over 110 pauses between crawl bursts (today's runs):
    // median 0.33 s, 91 % up to 1.0 s, 95 % up to 1.5 s. Sit Down Delay held the crawl pose before it sat.
    //
    // v0.8.26 (Nadi 2026-12-04: a cut heel cannot kneel at all): the hold wrote the last crawl direction at Speed 0.12,
    // which in the low moving blend tree weighs in its centre sample Crouch_Idle, an upright kneel (read from the Human
    // controller: Crouch_Idle (0,0), Crawling (0,0.156), CrawlBackwards (0,-0.521)). Windows run 2026-12-03: every pause
    // raised the animated hips from 0.08-0.12 to 0.25-0.41 m. Now only a forward crawl holds its pose, at the Crawling
    // sample itself (no kneel share); after a backward or sideways crawl it sits at once (sitting lies on the back too).
    public class CrawlHoldTests
    {
        [Fact]
        public void A_short_pause_after_a_forward_crawl_keeps_the_crawl_pose()
        {
            Assert.True(CrawlGaitRules.HoldsCrawlPose(moving: false, sinceStopped: 0.4f, sitDownDelay: 1.5f, lastSpeed: 0.5f, lastStrafe: 0.02f));
        }

        [Theory]
        [InlineData(-0.55f, 0.04f)]   // backward
        [InlineData(-0.07f, 0.12f)]   // sideways, a little backward
        [InlineData(0.06f, 0.148f)]   // sideways, a little forward (21:54:17.860 in the log)
        [InlineData(0.1f, -0.1f)]     // as much sideways as forward
        [InlineData(0f, 0f)]          // no direction
        public void A_pause_after_a_backward_or_sideways_crawl_sits_at_once(float lastSpeed, float lastStrafe)
        {
            Assert.False(CrawlGaitRules.HoldsCrawlPose(false, 0f, 1.5f, lastSpeed, lastStrafe));
        }

        [Fact]
        public void After_the_delay_it_sits_down()
        {
            Assert.False(CrawlGaitRules.HoldsCrawlPose(false, 1.5f, 1.5f, 0.5f, 0f));
        }

        [Fact]
        public void Moving_is_crawling_not_holding()
        {
            Assert.False(CrawlGaitRules.HoldsCrawlPose(true, 0f, 1.5f, 0.5f, 0f));
        }

        [Fact]
        public void A_delay_of_0_sits_down_at_once_after_a_forward_crawl_too()
        {
            Assert.False(CrawlGaitRules.HoldsCrawlPose(false, 0f, 0f, 0.5f, 0f));
        }

        [Fact]
        public void The_hold_is_the_forward_crawl_clip_itself_never_between_it_and_the_kneel()
        {
            var gait = CrawlGaitRules.HoldGait();

            // At or beyond the Crawling sample (0.156): its weight is 1, the kneel's 0. The log's forward crawl frames at
            // Speed >= 0.156 had animated hips 0.27-0.31 m (on all fours); the old hold at 0.12 forward 0.41 m (kneeling).
            Assert.True(gait.Speed >= CrawlGaitRules.CrawlingSample);
            Assert.Equal(0f, gait.Strafe);
        }

        [Theory]
        [InlineData(0.4f, 0.5f, 0f, CrawlStop.HoldOnAllFours)]
        [InlineData(1.5f, 0.5f, 0f, CrawlStop.SitAfterDelay)]
        [InlineData(0f, -0.55f, 0f, CrawlStop.SitAtOnce)]
        [InlineData(0f, 0.06f, 0.148f, CrawlStop.SitAtOnce)]
        [InlineData(5f, -0.55f, 0f, CrawlStop.SitAtOnce)]
        public void Each_stop_has_its_reason(float sinceStopped, float lastSpeed, float lastStrafe, CrawlStop expected)
        {
            Assert.Equal(expected, CrawlGaitRules.StopFor(sinceStopped, 1.5f, lastSpeed, lastStrafe));
        }

        [Fact]
        public void With_a_delay_of_0_a_forward_crawl_sits_after_the_delay_at_once()
        {
            Assert.Equal(CrawlStop.SitAfterDelay, CrawlGaitRules.StopFor(0f, 0f, 0.5f, 0f));
        }

        [Fact]
        public void The_hold_stays_in_the_moving_state()
        {
            // The animator leaves the moving state below |Speed| 0.1 (Moving -> Idle transitions, Human controller).
            Assert.True(CrawlGaitRules.HoldGait().Speed > 0.1f);
        }
    }
}
