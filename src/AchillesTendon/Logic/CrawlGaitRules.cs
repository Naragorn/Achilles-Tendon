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

    /// <summary>Where a sitting-down crawler's slide of Speed/Strafe to 0 starts (CrawlGaitRules.SitFrom).</summary>
    public struct SitFade
    {
        public float Speed;
        public float Strafe;

        /// <summary>Seconds since the slide started.</summary>
        public float Since;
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

        /// <summary>
        /// Below this the slide to 0 ends at 0 (SitGait): far under the animator's Moving -> Idle line at 0.1.
        /// </summary>
        public const float SitSettledBelow = 0.01f;

        /// <summary>
        /// Where the slide to 0 starts when a crawler sits down: after a backward or sideways crawl at the last crawl
        /// frame's values, from the moment it stopped; after the Sit Down Delay hold at the hold's values, from the end of
        /// the delay. The hold itself does not slide (Since 0: the hold's values).
        /// </summary>
        public static SitFade SitFrom(CrawlStop stop, float sinceStopped, float sitDownDelay, float lastSpeed, float lastStrafe)
        {
            switch (stop)
            {
                case CrawlStop.SitAtOnce:
                    return new SitFade { Speed = lastSpeed, Strafe = lastStrafe, Since = sinceStopped };
                case CrawlStop.SitAfterDelay:
                    var hold = HoldGait();
                    return new SitFade { Speed = hold.Speed, Strafe = hold.Strafe, Since = sinceStopped - sitDownDelay };
                default:
                    var held = HoldGait();
                    return new SitFade { Speed = held.Speed, Strafe = held.Strafe, Since = 0f };
            }
        }

        /// <summary>
        /// v0.8.27 (Windows run 2026-12-04): Speed/Strafe for a crawler sitting down. They slide to 0 over the game's own
        /// damping time (Creature.animationDampTime, 0.1 s, the time the game's locomotion damps them with) instead of
        /// jumping there in one frame: in the frame they jumped, the animator was still in its Moving state and showed the
        /// tree's (0, 0) sample at full weight before it faded into sitting (animated hips 0.08 -> 0.41 m in one frame).
        /// The animator itself fades Moving -> Idle once both are below 0.1. No damping time: 0 at once.
        /// </summary>
        public static CrawlGait SitGait(SitFade from, float dampTime)
        {
            if (dampTime <= 0f)
            {
                return new CrawlGait();
            }
            var left = (float)Math.Exp(-Math.Max(0f, from.Since) / dampTime);
            var speed = from.Speed * left;
            var strafe = from.Strafe * left;
            if (Math.Max(Math.Abs(speed), Math.Abs(strafe)) < SitSettledBelow)
            {
                return new CrawlGait();
            }
            return new CrawlGait { Speed = speed, Strafe = strafe };
        }

        /// <summary>
        /// v0.8.27: how a sitting crawler's Speed/Strafe may move inside the low tree's band between its still pose (0, 0)
        /// and the Crawling sample (0.156). Since the still pose lies on the back (SitClipRules), that band spans face down
        /// on all fours (animated hips 0.40 m) and lying back (0.11 m); the game damps the values across it in 1-3 frames
        /// (a crawl reversal after the Sit Down Delay hold: hips 0.40 -> 0.20 -> 0.07 m in two frames, harness run
        /// 20261204-145923). Inside the band, or entering or leaving it, the values move at most CrawlingSample per damping
        /// time (Creature.animationDampTime, 0.1 s), so the band takes at least that long, the game's own crossfade time.
        /// Outside the band (both values beyond the sample in max-norm) the written values pass unchanged. No damping time
        /// or no last value: unchanged.
        /// </summary>
        public static CrawlGait ThroughBand(float lastSpeed, float lastStrafe, float speed, float strafe, float deltaTime, float dampTime)
        {
            var target = new CrawlGait { Speed = speed, Strafe = strafe };
            if (dampTime <= 0f || deltaTime < 0f)
            {
                return target;
            }
            var lastOutside = Math.Max(Math.Abs(lastSpeed), Math.Abs(lastStrafe)) >= CrawlingSample;
            var outside = Math.Max(Math.Abs(speed), Math.Abs(strafe)) >= CrawlingSample;
            if (lastOutside && outside && Math.Sign(lastSpeed) == Math.Sign(speed))
            {
                return target;
            }
            var step = CrawlingSample / dampTime * deltaTime;
            var change = Math.Max(Math.Abs(speed - lastSpeed), Math.Abs(strafe - lastStrafe));
            if (change <= step)
            {
                return target;
            }
            var share = step / change;
            return new CrawlGait { Speed = lastSpeed + (speed - lastSpeed) * share, Strafe = lastStrafe + (strafe - lastStrafe) * share };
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
