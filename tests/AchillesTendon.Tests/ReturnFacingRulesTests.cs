using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // Nadi 2026-12-09: "dass sich gegner am boden ueber ihre huefte senkrecht rollen und dann am ruecken wandern". A crawler
    // knocked over goes back into its crawl pose without the game's get-up clip. The game faces the creature for its own
    // get-up clips: lying face down, head first (a push-up). A sitting crawler's pose lies on its back, head behind the
    // hips, so for a body lying face down the pose was head-to-feet reversed and the pins swung the body over its hips.
    public class ReturnFacingRulesTests
    {
        private static readonly Vec3 Hips = new Vec3(0f, 0.1f, 0f);
        private static readonly Vec3 HeadNorth = new Vec3(0f, 0.15f, 0.7f);
        private static readonly Vec3 North = new Vec3(0f, 0f, 1f);
        private static readonly Vec3 South = new Vec3(0f, 0f, -1f);

        [Fact]
        public void A_sitter_faces_from_its_head_to_its_hips_whichever_way_the_game_faced_it()
        {
            // Lying face down the game faces it head first (north); the pose on the back needs the head behind the hips.
            var forward = ReturnFacingRules.Forward(North, Hips, HeadNorth, poseOnBack: true);

            Assert.Equal(0f, forward.X, 3);
            Assert.Equal(-1f, forward.Z, 3);
        }

        [Fact]
        public void A_kneeler_keeps_the_game_s_facing()
        {
            Assert.Equal(North, ReturnFacingRules.Forward(North, Hips, HeadNorth, poseOnBack: false));
        }

        [Fact]
        public void A_body_curled_up_or_upright_keeps_the_game_s_facing()
        {
            // Head above the hips: there is no lying direction to take.
            var headAbove = new Vec3(0.05f, 0.6f, 0.02f);

            Assert.Equal(North, ReturnFacingRules.Forward(North, Hips, headAbove, poseOnBack: true));
        }

        [Fact]
        public void The_head_lies_where_the_pose_puts_it()
        {
            Assert.Equal(0f, ReturnFacingRules.HeadOffPose(South, Hips, HeadNorth), 2);
        }

        [Fact]
        public void The_head_lies_at_the_pose_s_feet()
        {
            Assert.Equal(180f, ReturnFacingRules.HeadOffPose(North, Hips, HeadNorth), 2);
        }

        [Fact]
        public void No_lying_direction_no_angle()
        {
            Assert.True(float.IsNaN(ReturnFacingRules.HeadOffPose(North, Hips, new Vec3(0f, 0.7f, 0f))));
        }

        [Theory]
        [InlineData(0f, false)]
        [InlineData(89f, false)]
        [InlineData(91f, true)]
        [InlineData(180f, true)]
        public void Past_a_right_angle_the_pose_is_reversed(float degrees, bool reversed)
        {
            Assert.Equal(reversed, ReturnFacingRules.IsReversed(degrees));
        }

        [Fact]
        public void No_angle_is_not_reversed()
        {
            Assert.False(ReturnFacingRules.IsReversed(float.NaN));
        }

        [Fact]
        public void A_body_swung_over_its_hips_has_turned_its_line_around()
        {
            var headSouth = new Vec3(0.05f, 0.15f, -0.7f);

            Assert.Equal(176f, ReturnFacingRules.LineTurn(HeadNorth - Hips, Hips, headSouth), 0);
        }

        [Fact]
        public void A_body_rolled_about_its_length_keeps_its_line()
        {
            var rolled = new Vec3(0.02f, 0.2f, 0.7f);

            Assert.True(ReturnFacingRules.LineTurn(HeadNorth - Hips, Hips, rolled) < 3f);
        }
    }
}
