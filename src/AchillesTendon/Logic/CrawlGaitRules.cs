using System;

namespace AchillesTendon.Logic
{
    /// <summary>
    /// Steady Crawl Pose. The game's Human animator switches the crawl pose between its
    /// idle state (sitting, LayingInjured) and its moving state (Crawling) at |Speed| or
    /// |Strafe| = 0.1, with no hysteresis (Dual Wield / 1handed Idle &lt;-&gt; Moving, read
    /// from the controller). The AI's small corrective moves sit right at that line, so the
    /// pose flips every 0.25-0.5 s and the physical hips hang between the two heights
    /// ("sitting in the air", measured with the CRAWL POSE log). This adds the missing
    /// hysteresis: it only counts as moving from Start up, and as still again below Stop.
    /// </summary>
    /// <summary>Animator Speed/Strafe to write for a kneeling NPC this frame.</summary>
    public struct CrawlGait
    {
        public float Speed;
        public float Strafe;
    }

    /// <summary>A crawler that stopped crawling (CrawlGaitRules.StopFor).</summary>
    public enum CrawlStop
    {
        /// <summary>After a forward crawl, within Sit Down Delay: stays on all fours (the Crawling clip).</summary>
        HoldOnAllFours,

        /// <summary>After a backward or sideways crawl: sits down at once.</summary>
        SitAtOnce,

        /// <summary>After a forward crawl, once Sit Down Delay is over.</summary>
        SitAfterDelay,
    }

    public static class CrawlGaitRules
    {
        /// <summary>
        /// Just above the animator's idle/moving switch at |Speed| 0.1 (Human controller): a
        /// still kneeling NPC stays in the moving blend tree (between Crouch_Idle at Speed 0
        /// and Crawling at 0.16) instead of falling back to the idle states, which sit or lie
        /// on the back. An engine threshold, not a tuning value.
        /// </summary>
        public const float KneelHoldSpeed = 0.12f;

        /// <summary>
        /// Kneel pose (Kneel Chance): always the forward moving blend tree, never the idle
        /// states or CrawlBackwards (both on the back); moving backwards or sideways plays the
        /// forward motion at its own speed. Headless it kneels upright (probes 20261117-192804,
        /// -195433), the pose Nadi kept (2026-11-17).
        /// </summary>
        public static CrawlGait KneelGait(bool moving, float speed, float strafe)
        {
            var magnitude = moving ? Math.Max(Math.Abs(speed), Math.Abs(strafe)) : 0f;
            return new CrawlGait { Speed = Math.Max(KneelHoldSpeed, magnitude), Strafe = 0f };
        }

        /// <summary>
        /// Where the Crawling clip sits in the low moving blend trees: (Strafe 0, Speed 0.156) in every Moving state of the
        /// Human controller (read from animations_assets_all.bundle, game 1.4.0). The other two samples there are
        /// Crouch_Idle at (0, 0), an upright kneel, and CrawlBackwards at (0, -0.521). At or beyond a sample its clip has
        /// the full weight; in between, the kneel is mixed in. An engine value, not a tuning value.
        /// </summary>
        public const float CrawlingSample = 0.1562029f;

        /// <summary>
        /// Sit Down Delay (Nadi 2026-11-30): a crawler that stops after crawling forward holds its crawl pose this long
        /// before it sits down, so the AI's short pauses between crawl bursts (median 0.33 s) do not turn it from face down
        /// onto its back and over again. After a backward or sideways crawl it sits at once (v0.8.26, Nadi 2026-12-04: a cut
        /// heel cannot kneel): the low moving tree has no still pose but the upright kneel, and sitting lies on the back as
        /// the backward crawl does. Forward means the last crawl went more forward than sideways.
        /// </summary>
        public static bool HoldsCrawlPose(bool moving, float sinceStopped, float sitDownDelay, float lastSpeed, float lastStrafe)
        {
            return !moving && StopFor(sinceStopped, sitDownDelay, lastSpeed, lastStrafe) == CrawlStop.HoldOnAllFours;
        }

        /// <summary>What a crawler that stopped does, and why (the GAIT log line names it).</summary>
        public static CrawlStop StopFor(float sinceStopped, float sitDownDelay, float lastSpeed, float lastStrafe)
        {
            var forward = lastSpeed > 0f && lastSpeed > Math.Abs(lastStrafe);
            if (!forward)
            {
                return CrawlStop.SitAtOnce;
            }
            return sinceStopped < sitDownDelay ? CrawlStop.HoldOnAllFours : CrawlStop.SitAfterDelay;
        }

        /// <summary>
        /// The held crawl pose: the Crawling clip itself (face down on all fours), never a blend with the upright kneel. The
        /// old hold at Speed 0.12 showed the kneel (animated hips 0.41 m against 0.27-0.31 m on the clip, Windows run
        /// 2026-12-03). The clip keeps moving in place: the Moving states have no speed parameter to freeze it.
        /// </summary>
        public static CrawlGait HoldGait()
        {
            return new CrawlGait { Speed = 0.16f, Strafe = 0f };
        }

        /// <summary>Crawl Animation: off in v0.8.20 (Nadi 2026-12-02: the crawl looked like swimming on the ground), on again
        /// since v0.8.21 (Nadi 2026-12-03, after the Windows headset run).</summary>
        public const bool DefaultCrawlAnimation = true;

        /// <summary>
        /// Whether the animator shows its Crawling clip. Off: a moving NPC keeps its resting pose (kneeling upright, or
        /// sitting) and shuffles along in it, so the pose no longer switches with every start and stop of the AI's moves.
        /// </summary>
        public static bool ShowsCrawl(bool crawlAnimation, bool moving) => crawlAnimation && moving;

        public static bool IsMoving(bool wasMoving, float speed, float strafe, float start, float stop)
        {
            var magnitude = Math.Max(Math.Abs(speed), Math.Abs(strafe));
            var stopAt = Math.Min(stop, start);
            return wasMoving ? magnitude >= stopAt : magnitude >= start;
        }
    }
}
