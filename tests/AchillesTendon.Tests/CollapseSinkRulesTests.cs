using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // A cut NPC that sits down hit the ground at once (Nadi 2026-12-07: "dass ich ihm die heels cutte und er direkt im
    // nä frame am boden liegt"). Windows headset log 2026-12-07 (v1.0): the crawl pose set Height 0.20 in the cut's
    // frame, the animated hips stood at 0.10 m from the first frame on, and the pins pulled the body down after it:
    // hips 0.96 -> 0.50 m in 0.09 s, below 0.30 m after 0.14 s (a free fall needs 0.31 s for the first 0.46 m).
    public class CollapseSinkRulesTests
    {
        [Fact]
        public void At_the_cut_it_still_stands()
        {
            Assert.Equal(1f, CollapseSinkRules.HeightAt(1f, 0.2f, 0f));
        }

        [Fact]
        public void It_gives_way_slowly_first_and_falls_faster_like_a_body()
        {
            var quarter = 1f - CollapseSinkRules.HeightAt(1f, 0.2f, CollapseSinkRules.Seconds / 4f);
            var half = 1f - CollapseSinkRules.HeightAt(1f, 0.2f, CollapseSinkRules.Seconds / 2f);
            var threeQuarters = 1f - CollapseSinkRules.HeightAt(1f, 0.2f, CollapseSinkRules.Seconds * 0.75f);

            Assert.Equal(0.05f, quarter, 4);
            Assert.Equal(0.2f, half, 4);
            Assert.True(threeQuarters - half > half - quarter);
        }

        [Fact]
        public void It_ends_at_the_crawl_height()
        {
            Assert.Equal(0.2f, CollapseSinkRules.HeightAt(1f, 0.2f, CollapseSinkRules.Seconds));
            Assert.Equal(0.2f, CollapseSinkRules.HeightAt(1f, 0.2f, 5f));
            Assert.True(CollapseSinkRules.Done(CollapseSinkRules.Seconds));
            Assert.False(CollapseSinkRules.Done(CollapseSinkRules.Seconds * 0.99f));
        }

        [Fact]
        public void It_takes_about_as_long_as_a_body_falling_from_standing()
        {
            // Hips about 0.85 m above the sitting height: a free fall takes sqrt(2 * 0.85 / 9.81) = 0.42 s.
            Assert.InRange(CollapseSinkRules.Seconds, 0.42f, 0.7f);
        }

        [Fact]
        public void A_body_low_already_goes_straight_to_the_crawl_height()
        {
            // Knocked down or kneeling when cut (four of the eight collapses in that log): nothing to sink.
            Assert.Equal(0.2f, CollapseSinkRules.HeightAt(0.2f, 0.2f, 0.01f));
            Assert.Equal(0.2f, CollapseSinkRules.HeightAt(0.15f, 0.2f, 0.01f));
            Assert.False(CollapseSinkRules.Sinks(0.2f, 0.2f));
            Assert.True(CollapseSinkRules.Sinks(1f, 0.2f));
        }

        [Fact]
        public void No_frame_drops_the_height_by_more_than_the_pose_jump_limit()
        {
            // At 72 fps; the crawl pose's 0.8 of height ratio is about 0.86 m of animated hips (0.96 -> 0.10 m).
            const float frame = 1f / 72f;
            const float metresPerRatio = 0.86f / 0.8f;
            var last = 1f;
            for (var t = frame; t <= CollapseSinkRules.Seconds + frame; t += frame)
            {
                var now = CollapseSinkRules.HeightAt(1f, 0.2f, t);
                Assert.True((last - now) * metresPerRatio <= PoseJumpRules.MaxHipsStep, "t=" + t);
                last = now;
            }
        }
    }
}
