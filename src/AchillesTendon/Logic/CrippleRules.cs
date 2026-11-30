namespace AchillesTendon.Logic
{
    /// <summary>How a crippled NPC is kept down; rolled per NPC from Lie Flat Chance.</summary>
    public enum DownedPose
    {
        /// <summary>The game's own injured/crawl animations: lies injured, crawls when it moves.</summary>
        Crawl = 0,

        /// <summary>Full ragdoll on the ground (Destabilized), held there.</summary>
        LieFlat = 1,
    }

    /// <summary>What a heel cut does; rolled once from Instant Death Chance, before the pose.</summary>
    public enum CutOutcome
    {
        /// <summary>Crippled: down for good, then the pose rolls (lie flat, sit and crawl, kneel).</summary>
        Cripple = 0,

        /// <summary>The cut kills at once: the game's own death (dying animation, kill events) with the cutting hit.</summary>
        InstantDeath = 1,
    }

    /// <summary>How a crippled NPC is let up when the mod is turned off with Stand Up When Disabled (v0.8.13).</summary>
    public enum ReleaseAction
    {
        /// <summary>Lying on the ground already: the hold goes, and the game's own stand-up gets it up.</summary>
        RemoveHold,

        /// <summary>
        /// Crawl pose, a standing ragdoll held low: ending the crawl in place snapped the animator to the standing pose
        /// in one frame and the body sprang up without a get-up. It is put on the ground first (the game's knock-down),
        /// then the hold goes, and the game's own stand-up gets it up.
        /// </summary>
        KnockDownThenRemoveHold,
    }

    /// <summary>What to do with a crippled creature this frame.</summary>
    public enum CrippleAction
    {
        /// <summary>It lies on the ground: keep the no-stand-up hold in place.</summary>
        HoldDown,

        /// <summary>Crawl pose: keep the injured/crawl animation blend and the slow movement.</summary>
        HoldCrawl,

        /// <summary>It is up (or getting up) although crippled: knock it down again and hold it.</summary>
        Collapse,

        /// <summary>Remove the hold and stop tracking it; the game lets it stand up by itself.</summary>
        Release,

        /// <summary>Stop tracking it without touching it (dead or despawned; the game already cleared the hold).</summary>
        Forget,
    }

    /// <summary>What a crawler (sitting or kneeling) does this frame when it may have been knocked over.</summary>
    public enum CrawlerStep
    {
        /// <summary>Up in its crawl pose: crawl.</summary>
        Crawl,

        /// <summary>Knocked over and still falling, or held by something else: it stays down; the game must not stand it up.</summary>
        StayDown,

        /// <summary>Lies still: back into the crawl pose without the game's get-up clip; the pins start limp.</summary>
        StartReturn,

        /// <summary>On its way back: the pins fade in as in the game's own stand-up.</summary>
        Return,

        /// <summary>Back: the game's own pins, then the crawl as usual.</summary>
        EndReturn,
    }

    /// <summary>A crawler that may have been knocked over, as plain values taken from the game.</summary>
    public struct CrawlerState
    {
        /// <summary>The ragdoll is destabilized: knocked over.</summary>
        public bool KnockedOver;

        /// <summary>The game's own stand-up runs (Ragdoll.standingUp).</summary>
        public bool GettingUp;

        /// <summary>It lies still on the ground (Creature.fallState StabilizedOnGround), what the game's stand-up waits for.</summary>
        public bool LiesStill;

        /// <summary>Grabbed, held by telekinesis, under another no-stand-up hold, swimming or knocked out: the game would not stand it up either.</summary>
        public bool HeldElsewhere;

        /// <summary>The return into the crawl pose runs.</summary>
        public bool Returning;

        public float SinceReturn;

        /// <summary>How long the pins fade in: the game's own stand-up time (Ragdoll.preStandUpDuration).</summary>
        public float ReturnDuration;
    }

    /// <summary>Rotation drive of one animation pin (Ragdoll.Bone.SetPinRotationForce).</summary>
    public struct PinDrive
    {
        public float Spring;
        public float Damper;
        public float MaxForce;
    }

    /// <summary>A crippled creature, as plain values taken from the game.</summary>
    public struct CrippledCreatureState
    {
        /// <summary>False once the creature was despawned or is no longer active.</summary>
        public bool Exists;

        public bool IsKilled;

        /// <summary>Lying on the ground (destabilized) and not in the middle of getting up.</summary>
        public bool IsDown;
    }

    public static class CrippleRules
    {
        /// <summary>Instant Death Chance (Nadi, 2026-11-20): whether a heel cut kills at once or cripples.</summary>
        public static CutOutcome OutcomeFor(float instantDeathChance, float roll)
        {
            return Chance.Hits(instantDeathChance, roll) ? CutOutcome.InstantDeath : CutOutcome.Cripple;
        }

        /// <summary>
        /// The animator's Injured value for a crawling NPC (Clutch Chest Chance, Nadi 2026-11-24). Sitting:
        /// 1 = the idle pose LayingInjured (clutches the chest), 0 = Laying (lies back plainly). A kneeler
        /// keeps 1, the blend its pose was built and filmed with.
        /// </summary>
        public static float InjuredBlend(bool kneeling, bool clutchChest)
        {
            return kneeling || clutchChest ? 1f : 0f;
        }

        /// <summary>Lie Flat Chance (Nadi, 2026-11-17): the pose of a freshly crippled NPC.</summary>
        public static DownedPose PoseFor(float lieFlatChance, float roll)
        {
            return Chance.Hits(lieFlatChance, roll) ? DownedPose.LieFlat : DownedPose.Crawl;
        }

        /// <summary>
        /// Whether a heel hit cripples its target. Only NPCs for now: the player
        /// collapse belongs to build step 6, so a player heel hit is only reported.
        /// </summary>
        public static bool ShouldCripple(HeelHitResult result, bool targetIsPlayer, bool targetIsKilled, bool alreadyCrippled)
        {
            return result.IsHeelHit && !targetIsPlayer && !targetIsKilled && !alreadyCrippled;
        }

        /// <summary>Stand Up When Disabled: every crippled NPC gets up through the game's own stand-up (2026-11-30).</summary>
        public static ReleaseAction ReleaseFor(bool crawling)
        {
            return crawling ? ReleaseAction.KnockDownThenRemoveHold : ReleaseAction.RemoveHold;
        }

        /// <summary>
        /// A crawler knocked over goes back into its crawl pose without the game's get-up clip (Nadi, 2026-11-30): that clip
        /// raised it to full height before the crawl pose dropped it again. It stays down while it falls, then returns.
        /// </summary>
        public static CrawlerStep CrawlerStepFor(CrawlerState state)
        {
            if (state.KnockedOver || state.GettingUp)
            {
                return state.KnockedOver && state.LiesStill && !state.HeldElsewhere ? CrawlerStep.StartReturn : CrawlerStep.StayDown;
            }
            if (state.Returning)
            {
                return state.SinceReturn >= state.ReturnDuration ? CrawlerStep.EndReturn : CrawlerStep.Return;
            }
            return CrawlerStep.Crawl;
        }

        /// <summary>Per-frame decision for one crippled creature.</summary>
        public static CrippleAction Decide(CrippledCreatureState state, bool tendonEnabled, bool standUpWhenDisabled, DownedPose pose)
        {
            if (!state.Exists || state.IsKilled)
            {
                return CrippleAction.Forget;
            }
            var hold = pose == DownedPose.Crawl ? CrippleAction.HoldCrawl : CrippleAction.HoldDown;
            if (!tendonEnabled)
            {
                return standUpWhenDisabled ? CrippleAction.Release : hold;
            }
            if (pose == DownedPose.Crawl)
            {
                // Crawling needs a standing ragdoll: a crawler knocked over is brought back into
                // the crawl pose by the controller (CrawlerStepFor), not knocked down again.
                return CrippleAction.HoldCrawl;
            }
            return state.IsDown ? CrippleAction.HoldDown : CrippleAction.Collapse;
        }

        /// <summary>
        /// Leg Strength: the legs' rotation pins while crawling, from the ragdoll's own
        /// standing values. Spring and max force scale with the multiplier, the damper with
        /// its square root (critical damping grows with sqrt(spring), so the damping ratio
        /// stays the game's). Below x1 counts as x1.
        /// </summary>
        public static PinDrive LegPin(float multiplier, float spring, float damper, float maxForce)
        {
            var m = System.Math.Max(1f, multiplier);
            return new PinDrive
            {
                Spring = spring * m,
                Damper = damper * (float)System.Math.Sqrt(m),
                MaxForce = maxForce * m,
            };
        }

        /// <summary>
        /// Crawl Turn Speed: the locomotion turn speed of a crawling NPC, from the game's own value.
        /// The game's AI turns an NPC by a share of the remaining angle each frame, in proportion to
        /// locomotion.turnSpeed (BrainModuleMove.UpdateTurn, 1.3.2), so the factor slows the whole
        /// turn. Never faster than the game; below the menu's minimum counts as the minimum, since an
        /// NPC that can hardly turn would never face the player and never swing.
        /// </summary>
        public static float CrawlTurnSpeed(float gameTurnSpeed, float factor)
        {
            var f = System.Math.Min(1f, System.Math.Max(OptionSpecs.CrawlTurnSpeed.Min, factor));
            return gameTurnSpeed * f;
        }
    }
}
