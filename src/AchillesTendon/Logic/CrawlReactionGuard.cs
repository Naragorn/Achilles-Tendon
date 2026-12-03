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

    /// <summary>How a standing full-body clip on a crawler is ended, the cower's or the stun's (CrawlReactionGuard.ClipStopFor).</summary>
    public enum ClipStop
    {
        /// <summary>Nothing started.</summary>
        None,

        /// <summary>
        /// Started this frame, before the animator ran: a plain Creature.StopAnimation is enough (the cower's through
        /// BrainModuleFear.StopPanic); it takes the clip's loop flag (DynamicLoop3) down before the animator ever sees it.
        /// </summary>
        Cancel,

        /// <summary>
        /// Its clips play already: cut them (Creature.StopAnimation with interrupt). A plain stop lets them run on into
        /// their end clip, standing too.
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
    /// - The stun (the player's Discombobulate skill, a blunt head hit): the stagger coroutine plays HumanStun 0.2 s
    ///   after the hit (SkillDiscombobulate.StunCreature plays it itself when no hit caused the stun). Only its clip
    ///   goes; the stun runs on (brain off, eyes shut, no moving, SkillDiscombobulate's wake-up timer).
    /// All act before the animator runs. Read in ThunderRoad 1.4.0 (BrainModuleHitReaction, BrainModuleFear,
    /// SkillDiscombobulate, Creature.PlayAnimation/StopAnimation) and ThunderRoad.Utilities (BusyState).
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
        /// while one is held, which starts the hold again); a held stagger ends when its time is up and the crawler's
        /// brain is on. A stunned NPC stays staggered through its stun in the game (the stagger waits for the stun clip,
        /// which a crawler does not get), so a stunned crawler's stagger is held until its brain comes back.
        /// </summary>
        /// <param name="hitTriggerSet">The animator's Hit trigger waits for the animator.</param>
        /// <param name="held">A stagger of this crawler runs without its clip.</param>
        /// <param name="now">Time.time.</param>
        /// <param name="heldUntil">When the held stagger ends (Crawler Stagger Time after its hit).</param>
        /// <param name="brainOff">Brain.isUnconscious: stunned, or waking from a stun (SkillDiscombobulate.EndStun switches
        /// the brain on after 75 % of the stun's end clip).</param>
        public static StaggerStep StaggerStepFor(bool hitTriggerSet, bool held, float now, float heldUntil, bool brainOff)
        {
            if (hitTriggerSet)
            {
                return StaggerStep.TakeBackClip;
            }
            return held && now >= heldUntil && !brainOff ? StaggerStep.End : StaggerStep.None;
        }

        /// <summary>
        /// A standing clip is cut when one of its clips already plays (the animator's FullBody layer, current or next
        /// clip), else cancelled. DMCS starts its cower in its ScriptUpdate, after Achilles' (run 20261203-155031), so
        /// without the player loop hook the animator takes the first clip in that frame and the guard sees it one frame
        /// later.
        /// </summary>
        /// <param name="started">The reaction runs: cowering (BrainModuleFear.isCowering), or the stun's clips are set as the
        /// playing three-clip animation (Creature.isPlayingDynamicAnimation, DynamicLoop3, its loop clip).</param>
        /// <param name="clipPlays">One of its clips is on the animator's FullBody layer.</param>
        public static ClipStop ClipStopFor(bool started, bool clipPlays)
        {
            if (!started)
            {
                return ClipStop.None;
            }
            return clipPlays ? ClipStop.Interrupt : ClipStop.Cancel;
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

        /// <summary>
        /// A standing full-body clip left over on a crawler: one of the creature's dynamic clips (Creature.PlayAnimation's
        /// override slots) on the animator's FullBody layer while its owner's flags are already down, so the cower and stun
        /// checks above never see it. Windows run 2026-12-03: Throat Balls' stun loop played on for 15 s after its reaction
        /// ended (isPlayingDynamicAnimation False, and Creature.StopAnimation skips a clip once that flag is down), and the
        /// cutting hit's own StopPanic let the cower's standing end clip play for 2 s (isCowering False). It is cut with the
        /// animator's interrupt once: not while the kneeler's own fall plays, not while an interrupt already waits for the
        /// animator, and not while the layer fades out of the clip to nothing.
        /// </summary>
        /// <param name="ownFall">The kneeler's fall forward (CrippleController.FallForward) owns the layer.</param>
        /// <param name="dynamicClipCurrent">The layer's current clip is one of the creature's dynamic clips.</param>
        /// <param name="dynamicClipNext">The layer fades into one of them.</param>
        /// <param name="inTransition">The layer is in a transition.</param>
        /// <param name="interruptPending">The animator's DynamicInterrupt trigger is set and not yet taken.</param>
        public static bool CutsLeftoverClip(bool ownFall, bool dynamicClipCurrent, bool dynamicClipNext, bool inTransition, bool interruptPending)
        {
            if (ownFall || interruptPending)
            {
                return false;
            }
            if (dynamicClipNext)
            {
                return true;
            }
            return dynamicClipCurrent && !inTransition;
        }
    }
}
