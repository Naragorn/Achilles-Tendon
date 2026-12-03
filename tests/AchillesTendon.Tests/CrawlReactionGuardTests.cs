using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    /// <summary>
    /// Windows headset run 2026-12-03 (Nadi: "paar mal kams noch vor dass npcs flackern zwischen steh und liege anims").
    /// Player.log, Achilles FRAME trace: crawlers hit by a blow that did not kill them stood up for a moment (animated
    /// hips 0.11 -> 0.80 m in the frame of the hit), the game's stagger; one crawler cowered through its knockdown and
    /// return (BrainModuleFear.Panic from DMCS's Disarm Strike). Both are standing full-body clips the game plays on a
    /// living, standing creature, and a crawler is a standing ragdoll held low.
    /// </summary>
    public class CrawlReactionGuardTests
    {
        // Nadi 2026-12-03 ("bau um"): only the standing clip goes. The stagger runs on for Crawler Stagger Time, so DMCS's
        // Disarm Requires Stagger, judged at the start of the next hit (DMCS HitInfo.RecordStart), still finds the crawler
        // staggered. Before, the guard ended the whole stagger inside the hit, and a hand hit never disarmed a crawler.
        // A stunned NPC (the player's Discombobulate skill) stays staggered until its stun ends: the game's stagger waits
        // for the stun clip (BrainModuleHitReaction.StaggerCoroutine waits while IsBusy). v0.8.22 run 20261203-192652:
        // the brain came back 7.1 s after the stunning hit, stagger still Full. On a crawler the stun clip is taken away, so
        // the hold lasts while its brain is off (Brain.isUnconscious, set only by SkillDiscombobulate.BrainToggle in
        // 1.4.0). Ended after Crawler Stagger Time instead (first v0.8.23 build, run 20261203-192842), the stagger was over
        // at 0.8 s, DMCS's Disarm Requires Stagger refused a stunned crawler after that, and the coroutine's
        // UpdateStunStart restarted the stun's 6 s (brain back after 7.95 s).
        [Theory]
        [InlineData(false, false, 10f, 0f, false, StaggerStep.None)] // nothing: most frames
        [InlineData(true, false, 10f, 0f, false, StaggerStep.TakeBackClip)] // a hit's stagger, or the parry recoil (Hit trigger without Brain.currentStagger)
        [InlineData(true, true, 10f, 10.5f, false, StaggerStep.TakeBackClip)] // a second hit while held: its clip goes too, the hold starts again
        [InlineData(false, true, 10f, 10.5f, false, StaggerStep.None)] // held: the crawler pauses and counts as staggered
        [InlineData(false, true, 10.5f, 10.5f, false, StaggerStep.End)] // time up: IsBusy cleared, the game's coroutine ends the stagger
        [InlineData(false, true, 11f, 10.5f, false, StaggerStep.End)]
        [InlineData(false, true, 11f, 10.5f, true, StaggerStep.None)] // stunned: held until its brain is back
        [InlineData(true, true, 11f, 10.5f, true, StaggerStep.TakeBackClip)] // a hit while stunned: its clip goes too
        public void A_crawlers_stagger_loses_only_its_standing_clip(bool hitTriggerSet, bool held, float now, float heldUntil, bool brainOff, StaggerStep step)
        {
            Assert.Equal(step, CrawlReactionGuard.StaggerStepFor(hitTriggerSet, held, now, heldUntil, brainOff));
        }

        // The cower (BrainModuleFear.Panic) and the stun (the player's Discombobulate skill: the stagger coroutine plays
        // HumanStun 0.2 s after the head hit) are standing full-body clips the game starts with Creature.PlayAnimation.
        // Run 20261203-155031 (DMCS cower, first fix): DMCS starts the panic in its ScriptUpdate, after Achilles', so the
        // animator took the cower's first clip in that frame. Cancelled the next frame without a cut, it played on and
        // stood the crawler up (animated hips 0.19 -> 0.89 m). The busy-state count read 0 meanwhile: it does not see
        // the dynamic clips, so it cannot tell whether such a clip plays.
        [Theory]
        [InlineData(false, false, ClipStop.None)]
        [InlineData(false, true, ClipStop.None)] // the clip is left over from a reaction that already ended: not ours to cut
        [InlineData(true, false, ClipStop.Cancel)] // started this frame before the animator ran: its clips never play
        [InlineData(true, true, ClipStop.Interrupt)] // its clip plays already: cut, or it runs on and stands it up
        public void A_standing_clip_on_a_crawler_ends_before_it_shows(bool started, bool clipPlays, ClipStop stop)
        {
            Assert.Equal(stop, CrawlReactionGuard.ClipStopFor(started, clipPlays));
        }

        // The guard runs right before the animators (PreAnimatorHook). ScriptUpdate guards as well only for frames the
        // hook does not cover, and then one frame late.
        [Theory]
        [InlineData(false, -1, 100, true)] // not installed: the player loop had no animator system to put it before
        [InlineData(true, 99, 100, false)] // ran last frame: it covers this one
        [InlineData(true, -1, 100, true)] // installed after this frame's run, or not run yet
        [InlineData(true, 98, 100, true)] // missed a frame: something replaced the player loop
        public void ScriptUpdate_guards_only_frames_the_hook_does_not_cover(bool hookInstalled, int hookLastFrame, int frame, bool guards)
        {
            Assert.Equal(guards, CrawlReactionGuard.GuardInScriptUpdate(hookInstalled, hookLastFrame, frame));
        }

        [Theory]
        [InlineData(false, 0, false, false, false)] // not set: nothing to clear
        [InlineData(false, 1, true, false, false)]
        [InlineData(true, 0, false, false, true)] // left set by the stopped reaction, nothing busy runs: the AI would wait forever
        [InlineData(true, 1, false, false, false)] // a busy state runs: the animator clears it on the state's exit
        [InlineData(true, 0, true, false, false)] // a dynamic clip just started (PlayAnimation sets it before its state runs)
        [InlineData(true, 2, true, false, false)]
        [InlineData(true, 0, false, true, false)] // a held stagger owns it: a cower stopped meanwhile must not end the stagger early
        public void IsBusy_is_cleared_only_when_nothing_busy_is_left(bool busy, int busyStatesRunning, bool playingDynamicAnimation, bool staggerHeld, bool clears)
        {
            Assert.Equal(clears, CrawlReactionGuard.ClearsBusy(busy, busyStatesRunning, playingDynamicAnimation, staggerHeld));
        }

        // Windows headset run 2026-12-03 20:27-20:54 (v0.8.23, Player.log; the player: on the ground with a sword it still
        // flickers between lying and trying to stand). A standing full-body clip went on playing on crawlers after its owner's
        // flags were gone, so the cower and stun guards, which ask those flags, never saw it:
        // - HumanMale #-409936, sword in hand, cut 20:30:50.572 right after Throat Balls' throat stun ended: the FullBody layer
        //   looped StunLoop with isPlayingDynamicAnimation False and no interrupt pending, hips 0.73-0.80 m (standing) in
        //   every CRAWL POSE line until he was killed 15.4 s later; Creature.StopAnimation skips a clip once that flag is down.
        // - HumanMale #-407422 (20:29:58.946) and HumanFemale #-346342 (20:32:40.452), cut while DMCS's cower ran: the cutting
        //   hit itself ends the panic (BrainModuleFear.CreatureHit -> StopPanic, a plain stop), isCowering is False, and the
        //   standing CowerEnd clip played for 2.0 s (hips up to 0.97 m).
        // Such a clip (one of the creature's dynamic override clips on the FullBody layer) is cut with the animator's own
        // interrupt, once, unless the kneeler's own fall plays or the layer is already leaving it.
        [Theory]
        [InlineData(false, false, false, false, false, false)] // nothing on the FullBody layer: most frames
        [InlineData(false, true, false, false, false, true)] // a leftover loop (StunLoop, dyn False) plays on: cut it
        [InlineData(false, true, true, true, false, true)] // heading into the next clip (CowerLoop -> CowerEnd): cut it
        [InlineData(false, false, true, true, false, true)] // fading in from nothing: cut it
        [InlineData(false, true, false, true, false, false)] // fading out to nothing: the layer is leaving it already
        [InlineData(false, true, false, false, true, false)] // its interrupt waits for the animator: once is enough
        [InlineData(false, true, true, true, true, false)]
        [InlineData(true, true, false, false, false, false)] // the kneeler's own fall forward plays: Achilles' clip
        [InlineData(true, false, true, true, false, false)]
        public void A_leftover_standing_clip_on_a_crawler_is_cut_once(bool ownFall, bool dynamicClipCurrent, bool dynamicClipNext, bool inTransition, bool interruptPending, bool cuts)
        {
            Assert.Equal(cuts, CrawlReactionGuard.CutsLeftoverClip(ownFall, dynamicClipCurrent, dynamicClipNext, inTransition, interruptPending));
        }
    }
}
