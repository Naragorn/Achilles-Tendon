using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // Windows headset run 2026-12-04 (v0.8.26, Player.log 12:59-13:16): every time a sitting crawler sat down after a crawl,
    // its animated hips jumped from 0.08-0.28 m to 0.41 m in one frame (the upright kneel) and sank back over 0.1 s; the
    // animated right hand jumped 0.46 m (13:14:35.361). 9 such frames in 15 sit-downs of 4 crawlers. Cause: SteadyGait
    // wrote Speed/Strafe 0 in one frame while the animator was still in its Moving state, whose low blend tree has the
    // upright kneel (Crouch_Idle) at (0, 0); the Moving -> Idle crossfade then starts from 100 % kneel.
    // Fix: the sitter's own override controller plays the lying pose (Laying) in that sample, and the stop slides
    // Speed/Strafe to 0 with the game's own damping time instead of in one frame.
    public class SitWithoutKneelTests
    {
        // --- which crawlers get the lying pose in the kneel's sample ---

        [Fact]
        public void A_sitting_crawler_lies_back_where_the_tree_kneels()
        {
            Assert.True(SitClipRules.Wants(crawling: true, kneeler: false));
        }

        [Fact]
        public void A_kneeler_keeps_its_kneel()
        {
            // Kneel Chance: its whole pose is the upright kneel (held between Crouch_Idle and Crawling).
            Assert.False(SitClipRules.Wants(crawling: true, kneeler: true));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Not_crawling_keeps_the_game_clip(bool kneeler)
        {
            Assert.False(SitClipRules.Wants(crawling: false, kneeler: kneeler));
        }

        [Fact]
        public void The_swap_is_the_kneel_sample_for_the_plain_lying_pose()
        {
            // Names read from the Human controller (animations_assets_all.bundle, game 1.4.0): Crouch_Idle is the (0, 0)
            // sample of every low Moving tree and of Bow; Laying is the Idle trees' pose at Injured 0. LayingInjured is
            // only used mirrored there, and a mirror flag cannot be carried by an override clip.
            Assert.Equal("Crouch_Idle", SitClipRules.KneelSampleClip);
            Assert.Equal("Laying", SitClipRules.SitSampleClip);
        }

        [Fact]
        public void The_forward_crawl_plays_the_scoot_on_the_back()
        {
            // Showcase run 20261206-160255 and probe harness/probe/crawl-upright.txt (run 20261206-172425, ground attacks
            // off): while the base layer played Crawling alone, the crawler knelt upright (pictures), physical lean 6-15 deg
            // from vertical, hips 0.36-0.48 m. Every crawl clip plays upright in this rig: the animated hips-to-head line
            // leans 4-10 deg in Crawling, CrawlBackwards and LayingInjured alike, so the clip's face-down body rotation is
            // lost (the game runs the animator without root motion, Creature.cs 1.4.0). With CrawlBackwards in the Crawling
            // slot (run 20261206-172223) the hips stayed at 0.12-0.20 m at the same 0.54 m/s.
            Assert.Equal("Crawling", SitClipRules.ForwardCrawlClip);
            Assert.Equal("CrawlBackwards", SitClipRules.BackCrawlClip);
        }

        // --- when the swap is applied, put back or forgotten ---

        [Fact]
        public void Applied_once_when_wanted()
        {
            Assert.Equal(SitClipStep.Apply, SitClipRules.StepFor(wants: true, applied: false, sameController: false));
            Assert.Equal(SitClipStep.None, SitClipRules.StepFor(wants: true, applied: true, sameController: true));
        }

        [Fact]
        public void Put_back_when_no_longer_wanted()
        {
            Assert.Equal(SitClipStep.Restore, SitClipRules.StepFor(wants: false, applied: true, sameController: true));
        }

        [Fact]
        public void Nothing_to_do_when_neither_wanted_nor_applied()
        {
            Assert.Equal(SitClipStep.None, SitClipRules.StepFor(wants: false, applied: false, sameController: false));
            Assert.Equal(SitClipStep.None, SitClipRules.StepFor(wants: false, applied: false, sameController: true));
        }

        [Fact]
        public void A_replaced_controller_is_not_written_back_but_applied_anew_if_wanted()
        {
            // The game builds a new override controller when it applies an animator bundle (Creature.ApplyAnimatorController):
            // the old one is gone, the new one has the game's clip.
            Assert.Equal(SitClipStep.Reapply, SitClipRules.StepFor(wants: true, applied: true, sameController: false));
            Assert.Equal(SitClipStep.Forget, SitClipRules.StepFor(wants: false, applied: true, sameController: false));
        }

        // --- where the slide to 0 starts ---

        [Fact]
        public void Sitting_at_once_slides_from_the_last_crawl_values()
        {
            var from = CrawlGaitRules.SitFrom(CrawlStop.SitAtOnce, sinceStopped: 0.05f, sitDownDelay: 1.5f, lastSpeed: -0.51f, lastStrafe: 0.13f);

            Assert.Equal(-0.51f, from.Speed);
            Assert.Equal(0.13f, from.Strafe);
            Assert.Equal(0.05f, from.Since, 5);
        }

        [Fact]
        public void Sitting_after_the_delay_slides_from_the_hold_and_counts_from_the_delay()
        {
            var from = CrawlGaitRules.SitFrom(CrawlStop.SitAfterDelay, sinceStopped: 1.6f, sitDownDelay: 1.5f, lastSpeed: 0.6f, lastStrafe: -0.3f);
            var hold = CrawlGaitRules.HoldGait();

            Assert.Equal(hold.Speed, from.Speed);
            Assert.Equal(hold.Strafe, from.Strafe);
            Assert.Equal(0.1f, from.Since, 5);
        }

        [Fact]
        public void The_hold_itself_is_not_a_slide()
        {
            var from = CrawlGaitRules.SitFrom(CrawlStop.HoldOnAllFours, 0.4f, 1.5f, 0.6f, 0f);
            var gait = CrawlGaitRules.SitGait(from, dampTime: 0.1f);

            Assert.Equal(CrawlGaitRules.HoldGait().Speed, gait.Speed);
            Assert.Equal(CrawlGaitRules.HoldGait().Strafe, gait.Strafe);
        }

        // --- the slide ---

        [Fact]
        public void The_first_frame_of_the_stop_keeps_the_crawl_values()
        {
            // No jump: the Moving tree shows the same pose as in the last crawl frame.
            var gait = CrawlGaitRules.SitGait(new SitFade { Speed = -0.51f, Strafe = 0.13f, Since = 0f }, 0.1f);

            Assert.Equal(-0.51f, gait.Speed, 5);
            Assert.Equal(0.13f, gait.Strafe, 5);
        }

        [Fact]
        public void A_negative_time_counts_as_the_start()
        {
            var gait = CrawlGaitRules.SitGait(new SitFade { Speed = 0.16f, Strafe = 0f, Since = -0.2f }, 0.1f);

            Assert.Equal(0.16f, gait.Speed, 5);
        }

        [Fact]
        public void The_slide_falls_steadily_and_keeps_its_direction()
        {
            var last = float.MaxValue;
            for (var frame = 0; frame < 60; frame++)
            {
                var gait = CrawlGaitRules.SitGait(new SitFade { Speed = -0.51f, Strafe = 0.13f, Since = frame / 90f }, 0.1f);
                var size = System.Math.Max(System.Math.Abs(gait.Speed), System.Math.Abs(gait.Strafe));
                Assert.True(size <= last);
                Assert.True(gait.Speed <= 0f);
                Assert.True(gait.Strafe >= 0f);
                last = size;
            }
        }

        [Fact]
        public void It_crosses_the_animators_sit_line_within_a_fifth_of_a_second_from_a_backward_crawl()
        {
            // Moving -> Idle needs |Speed| and |Strafe| below 0.1 (Human controller). From -0.51 with the game's damping
            // time 0.1 s that is after 0.16 s; the animator then fades into sitting over 0.1 s or 0.25 s by stance.
            var at = CrawlGaitRules.SitGait(new SitFade { Speed = -0.51f, Strafe = 0.13f, Since = 0.17f }, 0.1f);
            var before = CrawlGaitRules.SitGait(new SitFade { Speed = -0.51f, Strafe = 0.13f, Since = 0.15f }, 0.1f);

            Assert.True(System.Math.Abs(at.Speed) < 0.1f);
            Assert.True(System.Math.Abs(before.Speed) >= 0.1f);
        }

        [Fact]
        public void It_ends_at_exactly_0()
        {
            var gait = CrawlGaitRules.SitGait(new SitFade { Speed = -0.51f, Strafe = 0.13f, Since = 1f }, 0.1f);

            Assert.Equal(0f, gait.Speed);
            Assert.Equal(0f, gait.Strafe);
        }

        [Fact]
        public void Below_the_settle_line_it_is_0()
        {
            var gait = CrawlGaitRules.SitGait(new SitFade { Speed = 0.009f, Strafe = -0.009f, Since = 0f }, 0.1f);

            Assert.Equal(0f, gait.Speed);
            Assert.Equal(0f, gait.Strafe);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(-0.1f)]
        public void Without_a_damping_time_it_sits_at_once(float dampTime)
        {
            var gait = CrawlGaitRules.SitGait(new SitFade { Speed = -0.51f, Strafe = 0.13f, Since = 0f }, dampTime);

            Assert.Equal(0f, gait.Speed);
            Assert.Equal(0f, gait.Strafe);
        }

        // --- crossing the band between the crawl and the lying pose ---

        [Fact]
        public void Outside_the_band_the_values_pass_unchanged()
        {
            var gait = CrawlGaitRules.ThroughBand(-0.5f, 0.1f, -0.6f, 0.2f, 0.011f, 0.1f);

            Assert.Equal(-0.6f, gait.Speed);
            Assert.Equal(0.2f, gait.Strafe);
        }

        [Fact]
        public void A_reversal_from_the_hold_crosses_the_band_no_faster_than_the_damping_time()
        {
            // Harness run 20261204-145923: the hold (0.16, 0) -> the game's damped 0.106 -> 0.054 in two frames.
            var first = CrawlGaitRules.ThroughBand(0.16f, 0f, 0.106f, 0.017f, 0.011f, 0.1f);

            Assert.Equal(0.16f - CrawlGaitRules.CrawlingSample / 0.1f * 0.011f, first.Speed, 4);
            Assert.True(first.Strafe > 0f && first.Strafe < 0.017f);
        }

        [Fact]
        public void Crossing_the_whole_band_takes_at_least_the_damping_time()
        {
            float speed = CrawlGaitRules.CrawlingSample, strafe = 0f;
            var frames = 0;
            while (speed > 0f && frames < 1000)
            {
                var gait = CrawlGaitRules.ThroughBand(speed, strafe, -0.5f, 0f, 1f / 90f, 0.1f);
                speed = gait.Speed;
                strafe = gait.Strafe;
                frames++;
            }
            Assert.True(frames / 90f >= 0.1f - 1e-4f);
        }

        [Fact]
        public void A_jump_across_the_band_in_one_frame_is_slowed_too()
        {
            // Both ends outside the band, but on opposite sides of it.
            var gait = CrawlGaitRules.ThroughBand(0.5f, 0f, -0.5f, 0f, 0.011f, 0.1f);

            Assert.True(gait.Speed > 0.3f);
        }

        [Fact]
        public void A_small_step_inside_the_band_is_kept()
        {
            var gait = CrawlGaitRules.ThroughBand(0.05f, 0f, 0.04f, 0.005f, 0.011f, 0.1f);

            Assert.Equal(0.04f, gait.Speed);
            Assert.Equal(0.005f, gait.Strafe);
        }

        [Fact]
        public void The_sit_slide_from_the_hold_is_within_the_limit()
        {
            // The exponential slide (SitGait) from the hold moves 0.0166 in its first 1/90 s, under the band's 0.0174.
            var a = CrawlGaitRules.SitGait(new SitFade { Speed = 0.16f, Since = 0f }, 0.1f);
            var b = CrawlGaitRules.SitGait(new SitFade { Speed = 0.16f, Since = 1f / 90f }, 0.1f);
            var limited = CrawlGaitRules.ThroughBand(a.Speed, a.Strafe, b.Speed, b.Strafe, 1f / 90f, 0.1f);

            Assert.Equal(b.Speed, limited.Speed);
        }

        [Theory]
        [InlineData(0f, 0.011f)]
        [InlineData(-0.1f, 0.011f)]
        [InlineData(0.1f, -0.011f)]
        public void Without_a_damping_time_or_with_a_bad_frame_time_the_values_pass(float dampTime, float deltaTime)
        {
            var gait = CrawlGaitRules.ThroughBand(0.16f, 0f, -0.5f, 0f, deltaTime, dampTime);

            Assert.Equal(-0.5f, gait.Speed);
        }

        [Fact]
        public void A_frame_time_of_0_holds_the_last_values_inside_the_band()
        {
            var gait = CrawlGaitRules.ThroughBand(0.1f, 0f, -0.5f, 0f, 0f, 0.1f);

            Assert.Equal(0.1f, gait.Speed);
        }

        // --- the instrument: a pose jump in one frame (Debug Logging, POSE JUMP) ---

        [Theory]
        [InlineData(0.085f, 0.409f)]   // 13:14:35.361, the kneel flash
        [InlineData(0.280f, 0.414f)]   // 13:15:18.062, the smallest one in the log
        [InlineData(0.409f, 0.085f)]   // downward counts too
        public void A_jump_of_the_animated_hips_in_one_frame_of_an_upright_crawler_is_reported(float before, float now)
        {
            Assert.True(PoseJumpRules.IsJump(lastFrame: 100, lastAnim: before, lastUp: true, frame: 101, anim: now, up: true));
        }

        [Theory]
        [InlineData(0.402f, 0.324f)]   // 13:14:29.006, the animator's own 0.1 s crossfade from all fours onto the back
        [InlineData(0.110f, 0.110f)]
        public void A_crossfade_step_is_no_jump(float before, float now)
        {
            Assert.False(PoseJumpRules.IsJump(100, before, true, 101, now, true));
        }

        [Fact]
        public void Only_consecutive_frames_count()
        {
            Assert.False(PoseJumpRules.IsJump(100, 0.085f, true, 102, 0.409f, true));
            Assert.False(PoseJumpRules.IsJump(100, 0.085f, true, 100, 0.409f, true));
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(false, false)]
        public void Only_a_crawler_up_in_its_pose_counts_not_one_lying_knocked_over(bool lastUp, bool up)
        {
            // Knocked over (Destabilized) the pins are off and the animated pose is not drawn; the return into the crawl
            // resets the animator (Ragdoll.SetState).
            Assert.False(PoseJumpRules.IsJump(100, 0.085f, lastUp, 101, 0.409f, up));
        }
    }
}
