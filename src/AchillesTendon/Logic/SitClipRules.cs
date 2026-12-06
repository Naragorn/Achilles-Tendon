namespace AchillesTendon.Logic
{
    /// <summary>What the crawler's override controller does with the kneel sample this frame (SitClipRules.StepFor).</summary>
    public enum SitClipStep
    {
        None,

        /// <summary>Put the lying pose into the kneel sample.</summary>
        Apply,

        /// <summary>Put the game's kneel back.</summary>
        Restore,

        /// <summary>The creature has a new override controller (it holds the game's clip): drop the record.</summary>
        Forget,

        /// <summary>A new override controller while still wanted: drop the record and apply on the new one.</summary>
        Reapply,
    }

    /// <summary>
    /// v0.8.27: a sitting crawler never kneels upright (Nadi 2026-12-04: a cut heel cannot kneel). Every low Moving blend
    /// tree of the game's Human controller has the upright kneel Crouch_Idle at (Speed 0, Strafe 0), between Crawling
    /// (0, 0.156) and CrawlBackwards (0, -0.521); Bow has no Idle state at all and kneels there when still (read from
    /// animations_assets_all.bundle, game 1.4.0). Any stop, slow start or turn of direction passes through it, and the
    /// Moving -> Idle crossfade into sitting starts from it. Each creature has its own AnimatorOverrideController
    /// (Creature.ApplyAnimatorController); for a sitting crawler that sample plays the plain lying pose Laying instead, the
    /// Idle trees' pose at Injured 0. Clutching crawlers (Injured 1) sit in LayingInjured, which the Idle trees play
    /// mirrored; an override clip cannot carry a mirror flag, so they fade from lying back to clutching the chest.
    /// The game's own ApplyOverrides calls (dynamic clips, Creature.UpdateOverrideClip) list only its 17 placeholder
    /// clips, so they leave this one alone (read in 1.4.0).
    /// </summary>
    public static class SitClipRules
    {
        /// <summary>The kneel sample's clip in the Human controller.</summary>
        public const string KneelSampleClip = "Crouch_Idle";

        /// <summary>The lying pose put in its place.</summary>
        public const string SitSampleClip = "Laying";

        /// <summary>
        /// v1.0: the forward crawl's clip. Every crawl clip plays upright in this rig (the clip's body rotation is lost, the
        /// game runs the animator without root motion), so the face-down Crawling looks like an upright kneel.
        /// </summary>
        public const string ForwardCrawlClip = "Crawling";

        /// <summary>The scoot on the back put in its place: a sitting crawler drags itself forward on its backside.</summary>
        public const string BackCrawlClip = "CrawlBackwards";

        /// <summary>Sitting crawlers only: a kneeler's whole pose is the upright kneel (Kneel Chance).</summary>
        public static bool Wants(bool crawling, bool kneeler) => crawling && !kneeler;

        /// <param name="applied">The swap is on a controller of this creature.</param>
        /// <param name="sameController">That controller is still the creature's.</param>
        public static SitClipStep StepFor(bool wants, bool applied, bool sameController)
        {
            if (applied && !sameController)
            {
                return wants ? SitClipStep.Reapply : SitClipStep.Forget;
            }
            if (wants && !applied)
            {
                return SitClipStep.Apply;
            }
            if (!wants && applied)
            {
                return SitClipStep.Restore;
            }
            return SitClipStep.None;
        }
    }
}
