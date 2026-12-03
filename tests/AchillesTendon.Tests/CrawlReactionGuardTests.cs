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
        [Theory]
        [InlineData(false, false, 10f, 0f, StaggerStep.None)] // nothing: most frames
        [InlineData(true, false, 10f, 0f, StaggerStep.TakeBackClip)] // a hit's stagger, or the parry recoil (Hit trigger without Brain.currentStagger)
        [InlineData(true, true, 10f, 10.5f, StaggerStep.TakeBackClip)] // a second hit while held: its clip goes too, the hold starts again
        [InlineData(false, true, 10f, 10.5f, StaggerStep.None)] // held: the crawler pauses and counts as staggered
        [InlineData(false, true, 10.5f, 10.5f, StaggerStep.End)] // time up: IsBusy cleared, the game's coroutine ends the stagger
        [InlineData(false, true, 11f, 10.5f, StaggerStep.End)]
        public void A_crawlers_stagger_loses_only_its_standing_clip(bool hitTriggerSet, bool held, float now, float heldUntil, StaggerStep step)
        {
            Assert.Equal(step, CrawlReactionGuard.StaggerStepFor(hitTriggerSet, held, now, heldUntil));
        }

        // Run 20261203-155031 (DMCS cower, first fix): DMCS starts the panic in its ScriptUpdate, after Achilles', so the
        // animator took the cower's first clip in that frame. Cancelled the next frame without a cut, it played on and
        // stood the crawler up (animated hips 0.19 -> 0.89 m). The busy-state count read 0 meanwhile: it does not see
        // the dynamic clips, so it cannot tell whether a cower clip plays.
        [Theory]
        [InlineData(false, false, CowerStop.None)]
        [InlineData(false, true, CowerStop.None)] // the clip is left over from a cower that already ended: not ours to cut
        [InlineData(true, false, CowerStop.Cancel)] // started this frame before the animator ran: its clips never play
        [InlineData(true, true, CowerStop.Interrupt)] // its clip plays already: cut, or it runs on and stands it up
        public void A_crawlers_cower_ends_before_it_shows(bool cowering, bool cowerClipPlays, CowerStop stop)
        {
            Assert.Equal(stop, CrawlReactionGuard.CowerStopFor(cowering, cowerClipPlays));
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
    }
}
