using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // A kneeler went down twice at the cut (Nadi 2026-11-30: "er machts 2x statt 1x"): the crawl pose dropped the body at
    // once while the game's fall-forward clip faded in from its standing start and pulled it back up (animated hips
    // 0.90 -> 0.21 -> 0.85 -> 0.41 m within 0.5 s, run 20261130-110155). The game keeps the body standing under a
    // full-body clip (BrainModuleDeath sets Height 1 before its death clip); so does the kneeler until its clip fades out.
    public class FallForwardRulesTests
    {
        [Fact]
        public void Before_the_animator_picks_the_clip_up_it_still_holds_the_standing_pose()
        {
            var phase = FallForwardRules.Next(FallPhase.Starting, clipIsCurrent: false, clipIsNext: false, layerInTransition: false, sinceStart: 0.02f, clipLength: 2.5f);
            Assert.Equal(FallPhase.Starting, phase);
            Assert.True(FallForwardRules.HoldsStandingHeight(phase));
        }

        [Fact]
        public void While_the_clip_fades_in_it_plays()
        {
            Assert.Equal(FallPhase.Playing, FallForwardRules.Next(FallPhase.Starting, false, true, true, 0.1f, 2.5f));
        }

        [Fact]
        public void While_the_clip_runs_it_plays()
        {
            var phase = FallForwardRules.Next(FallPhase.Playing, true, false, false, 1f, 2.5f);
            Assert.Equal(FallPhase.Playing, phase);
            Assert.True(FallForwardRules.HoldsStandingHeight(phase));
        }

        [Fact]
        public void When_the_clip_starts_to_fade_out_the_crawl_pose_takes_over()
        {
            // The kneel pose must be underneath before the clip lets go, or the body would rise toward standing.
            var phase = FallForwardRules.Next(FallPhase.Playing, true, false, true, 2.3f, 2.5f);
            Assert.Equal(FallPhase.Done, phase);
            Assert.False(FallForwardRules.HoldsStandingHeight(phase));
        }

        [Fact]
        public void A_clip_that_is_gone_is_done()
        {
            Assert.Equal(FallPhase.Done, FallForwardRules.Next(FallPhase.Playing, false, false, false, 2.6f, 2.5f));
        }

        [Fact]
        public void A_clip_the_animator_never_picks_up_is_given_up_after_its_length()
        {
            Assert.Equal(FallPhase.Done, FallForwardRules.Next(FallPhase.Starting, false, false, false, 2.6f, 2.5f));
        }

        [Fact]
        public void No_fall_and_a_finished_fall_stay_as_they_are()
        {
            Assert.Equal(FallPhase.None, FallForwardRules.Next(FallPhase.None, true, false, false, 0f, 2.5f));
            Assert.Equal(FallPhase.Done, FallForwardRules.Next(FallPhase.Done, true, false, false, 0f, 2.5f));
            Assert.False(FallForwardRules.HoldsStandingHeight(FallPhase.None));
        }
    }
}
