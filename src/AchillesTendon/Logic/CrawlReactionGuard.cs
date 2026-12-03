namespace AchillesTendon.Logic
{
    /// <summary>What the guard does about the game's stagger on a crawler (CrawlReactionGuard.StaggerStepFor).</summary>
    public enum StaggerStep
    {
        /// <summary>Nothing: no stagger, or one still running its Crawler Stagger Time.</summary>
        None,

        /// <summary>
        /// A stagger (or the parry recoil) just set the animator's Hit trigger: take it back before the animator plays the
        /// standing clip. The stagger itself runs on (Brain.currentStagger, the game's StaggerCoroutine) for Crawler
        /// Stagger Time.
        /// </summary>
        TakeBackClip,

        /// <summary>
        /// Its Crawler Stagger Time is up: clear IsBusy, which the clip that never played would have cleared on its exit,
        /// so the game's StaggerCoroutine ends the stagger its own way.
        /// </summary>
        End,
    }

    /// <summary>How a crawler's cower is ended (CrawlReactionGuard.CowerStopFor).</summary>
    public enum CowerStop
    {
        /// <summary>Not cowering.</summary>
        None,

        /// <summary>
        /// Started this frame, before the animator ran: the game's BrainModuleFear.StopPanic is enough (its
        /// Creature.StopAnimation takes the clip's loop flag down before the animator ever sees it).
        /// </summary>
        Cancel,

        /// <summary>
        /// Its clips play already: cut them first (Creature.StopAnimation with interrupt). StopPanic alone stops them
        /// plainly, which lets them run on into the cower's end clip.
        /// </summary>
        Interrupt,
    }

    /// <summary>
    /// The game's reactions that play a standing full-body clip on a living, standing creature also reached crawlers
    /// (a crawler is a standing ragdoll held low). Windows headset run 2026-12-03, Achilles FRAME trace: animated hips
    /// 0.11 -> 0.80 m in the frame of a hit that did not kill, and a crawler cowering through its knockdown and return.
    /// - The stagger: BrainModuleHitReaction.TryPush on every hit that does not kill (its StaggerCoroutine sets the
    ///   animator's Hit trigger and IsBusy at once, inside the hit), ForceStaggerBehaviour (DMCS Charge Stagger), and the
    ///   parry recoil (the Hit trigger without Brain.currentStagger). Only its standing clip goes (Nadi, 2026-12-03:
    ///   "bau um"); the stagger runs on, so DMCS's Disarm Requires Stagger, judged at the start of the next hit (DMCS
    ///   HitInfo.RecordStart), still finds the crawler staggered, and the crawler pauses as a staggered NPC does.
    /// - The cower: BrainModuleFear.Panic (DMCS Disarm Strike's Cower, the game's SkillIntimidation), the full-body
    ///   dynamic clip HumanCower. Ended with the game's StopPanic, as a hit ends a panic (BrainModuleFear.CreatureHit):
    ///   without its clip a cowering crawler would only freeze.
    /// Both act before the animator runs. Read in ThunderRoad 1.4.0 (BrainModuleHitReaction, BrainModuleFear,
    /// Creature.PlayAnimation/StopAnimation) and ThunderRoad.Utilities (BusyState).
    /// </summary>
    public static class CrawlReactionGuard
    {
        /// <summary>
        /// The guard runs right before the animators (PreAnimatorHook). ScriptUpdate guards as well only for frames the
        /// hook does not cover: not installed, or it did not run last frame (something replaced the player loop). There
        /// it is one frame late for reactions started after Achilles' ScriptUpdate, such as DMCS's cower.
        /// </summary>
        public static bool GuardInScriptUpdate(bool hookInstalled, int hookLastFrame, int frame) =>
            !hookInstalled || hookLastFrame < frame - 1;

        /// <summary>
        /// The stagger on a crawler: a set Hit trigger is taken back (a new stagger, the parry recoil, or a second hit
        /// while one is held, which starts the hold again); a held stagger ends when its time is up.
        /// </summary>
        /// <param name="hitTriggerSet">The animator's Hit trigger waits for the animator.</param>
        /// <param name="held">A stagger of this crawler runs without its clip.</param>
        /// <param name="now">Time.time.</param>
        /// <param name="heldUntil">When the held stagger ends (Crawler Stagger Time after its hit).</param>
        public static StaggerStep StaggerStepFor(bool hitTriggerSet, bool held, float now, float heldUntil)
        {
            if (hitTriggerSet)
            {
                return StaggerStep.TakeBackClip;
            }
            return held && now >= heldUntil ? StaggerStep.End : StaggerStep.None;
        }

        /// <summary>
        /// A cower is cut when one of its clips already plays (the animator's FullBody layer, current or next clip), else
        /// cancelled. DMCS starts it in its ScriptUpdate, after Achilles' (run 20261203-155031), so without the player
        /// loop hook the animator takes the first clip in that frame and the guard sees the cower one frame later.
        /// </summary>
        public static CowerStop CowerStopFor(bool cowering, bool cowerClipPlays)
        {
            if (!cowering)
            {
                return CowerStop.None;
            }
            return cowerClipPlays ? CowerStop.Interrupt : CowerStop.Cancel;
        }

        /// <summary>
        /// IsBusy is cleared (after a stopped cower, at the end of a held stagger) only when nothing busy is left. The
        /// stagger and PlayAnimation set it at once, and only the animator's busy states clear it, on their exit
        /// (BusyState counts them per animator). A reaction whose clip never played leaves it set for good, and the AI's
        /// MoveTo and TurnTo fail while it is set: the crawler would stop moving. Kept while a busy state runs (it clears
        /// itself) or a dynamic clip plays or has just been started. The count does not see dynamic clips (it read 0
        /// while the cower's first clip played, run 20261203-155031), so the dynamic clip flag covers those. Kept too
        /// while a stagger is held: the game's StaggerCoroutine ends the stagger as soon as IsBusy goes, so a cower
        /// stopped meanwhile (DMCS disarms on the hand hit that staggers) would end the stagger early.
        /// </summary>
        public static bool ClearsBusy(bool busy, int busyStatesRunning, bool playingDynamicAnimation, bool staggerHeld) =>
            busy && busyStatesRunning == 0 && !playingDynamicAnimation && !staggerHeld;
    }
}
