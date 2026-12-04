using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // The crawl pose's idle (sitting) and moving (crawling) animator states switch at
    // |Speed| or |Strafe| = 0.1 with no hysteresis; the AI's small corrective moves sit
    // right at it. CrawlGaitRules adds the hysteresis: start above Start, stop below Stop.
    public class CrawlGaitRulesTests
    {
        private const float Start = 0.25f;
        private const float Stop = 0.1f;

        [Theory]
        [InlineData(0f, 0f)]
        [InlineData(0.17f, 0f)]
        [InlineData(-0.13f, 0.12f)]
        [InlineData(0.24f, -0.24f)]
        public void Still_stays_still_below_start(float speed, float strafe)
        {
            Assert.False(CrawlGaitRules.IsMoving(wasMoving: false, speed, strafe, Start, Stop));
        }

        [Theory]
        [InlineData(0.25f, 0f)]
        [InlineData(0.5f, 0f)]
        [InlineData(-0.3f, 0f)]
        [InlineData(0f, 0.3f)]
        [InlineData(0f, -0.3f)]
        public void Still_starts_moving_at_start_forward_backward_or_sideways(float speed, float strafe)
        {
            Assert.True(CrawlGaitRules.IsMoving(wasMoving: false, speed, strafe, Start, Stop));
        }

        [Theory]
        [InlineData(0.5f, 0f)]
        [InlineData(0.17f, 0f)]
        [InlineData(0.1f, 0f)]
        [InlineData(0f, -0.15f)]
        public void Moving_keeps_moving_down_to_stop(float speed, float strafe)
        {
            Assert.True(CrawlGaitRules.IsMoving(wasMoving: true, speed, strafe, Start, Stop));
        }

        [Theory]
        [InlineData(0.09f, 0f)]
        [InlineData(-0.05f, 0.05f)]
        [InlineData(0f, 0f)]
        public void Moving_stops_below_stop(float speed, float strafe)
        {
            Assert.False(CrawlGaitRules.IsMoving(wasMoving: true, speed, strafe, Start, Stop));
        }

        [Fact]
        public void Stop_above_start_is_capped_at_start()
        {
            // Misconfigured menu (Stop 0.4 > Start 0.25): no gap between the two, so
            // 0.3 keeps moving instead of flipping every frame.
            Assert.True(CrawlGaitRules.IsMoving(wasMoving: true, 0.3f, 0f, Start, 0.4f));
            Assert.False(CrawlGaitRules.IsMoving(wasMoving: true, 0.2f, 0f, Start, 0.4f));
        }

        [Fact]
        public void Spec_defaults_leave_a_gap_around_the_animator_threshold()
        {
            Assert.True(OptionSpecs.CrawlStartSpeed.Default > 0.1f);
            Assert.True(OptionSpecs.CrawlStopSpeed.Default <= 0.1f);
            Assert.True(OptionSpecs.CrawlStopSpeed.Default < OptionSpecs.CrawlStartSpeed.Default);
        }

        // Kneel pose (Nadi, 2026-11-17): a kneeling NPC is always kept in the animator's
        // moving blend tree on the forward motion: still at a speed just above the idle
        // switch (0.1), moving at its own speed forward, whichever way it moves. The idle
        // states and CrawlBackwards sit or lie on the back.
        [Fact]
        public void Still_kneeler_is_held_just_above_the_idle_switch()
        {
            var gait = CrawlGaitRules.KneelGait(moving: false, speed: 0.02f, strafe: -0.05f);

            Assert.Equal(CrawlGaitRules.KneelHoldSpeed, gait.Speed);
            Assert.Equal(0f, gait.Strafe);
            Assert.True(CrawlGaitRules.KneelHoldSpeed > 0.1f);
        }

        [Theory]
        [InlineData(0.4f, 0f, 0.4f)]
        [InlineData(-0.4f, 0.1f, 0.4f)]
        [InlineData(0.05f, -0.5f, 0.5f)]
        public void Moving_kneeler_always_plays_the_forward_motion(float speed, float strafe, float expected)
        {
            var gait = CrawlGaitRules.KneelGait(moving: true, speed, strafe);

            Assert.Equal(expected, gait.Speed, 3);
            Assert.Equal(0f, gait.Strafe);
        }

        [Fact]
        public void Slow_moving_kneeler_never_drops_below_the_hold_speed()
        {
            Assert.Equal(CrawlGaitRules.KneelHoldSpeed, CrawlGaitRules.KneelGait(moving: true, speed: 0.05f, strafe: 0f).Speed);
        }

        // Nadi 2026-12-04: with a cut heel he cannot kneel at all. The kneeler's pose is the upright kneel (Crouch_Idle),
        // so no crawler kneels unless the player turns Kneel Chance up.
        [Fact]
        public void No_crawler_kneels_by_default()
        {
            Assert.Equal(0f, OptionSpecs.KneelChance.Default);
            Assert.Equal("0 %", OptionSpecs.KneelChance.Label(0f));
            Assert.Contains(OptionSpecs.KneelChance.Default, OptionSpecs.KneelChance.Values());
            Assert.False(Chance.Hits(OptionSpecs.KneelChance.Default, 0f));
        }

        [Fact]
        public void A_player_can_still_turn_kneeling_on()
        {
            Assert.Equal(1f, OptionSpecs.KneelChance.Max);
            Assert.True(Chance.Hits(OptionSpecs.KneelChance.Max, 0.99f));
        }

        // Nadi 2026-12-02: "entfernen wir die am boden schwimmen animation", and "schwimmend am boden ... im nächsten
        // moment hände hebt dann wieder schwimmen". Player.log 15:11:56-15:12:11: a kneeler's GAIT went crawling <->
        // kneeling ten times in 16 s (once after 0.16 s). Without the crawl clip the pose never switches.
        [Theory]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        public void TheCrawlClip_ShowsOnlyWithCrawlAnimationOn_AndWhileMoving(bool crawlAnimation, bool moving, bool shows)
        {
            Assert.Equal(shows, CrawlGaitRules.ShowsCrawl(crawlAnimation, moving));
        }

        [Fact]
        public void CrawlAnimation_IsOnByDefault()
        {
            Assert.True(CrawlGaitRules.DefaultCrawlAnimation);
        }
    }
}
