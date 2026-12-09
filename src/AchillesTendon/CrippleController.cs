using System.Collections.Generic;
using AchillesTendon.Logic;
using ThunderRoad;

namespace AchillesTendon
{
    /// <summary>
    /// Build step 3: a cut tendon takes the NPC down for good, either into the game's
    /// own injured/crawl animations (Downed Pose = Crawl) or flat on the ground (Lie Flat).
    ///
    /// Engine facts this relies on (ThunderRoad.dll 1.3.2, see README):
    /// - Knock-down: the same calls as Creature.PushFallback, CancelGetUp(false)
    ///   then Ragdoll.SetState(Destabilized).
    /// - Stand-up: only BrainModuleHitReaction.OnCycle calls Ragdoll.StandUp, and
    ///   only while Brain.noStandupModifiers is empty. Holding a modifier keeps the
    ///   NPC down; removing it lets the game stand it up by itself.
    /// - Brain.Stop clears all modifiers (death, despawn, and catching fire), so the
    ///   hold is re-applied every frame instead of once.
    /// </summary>
    internal sealed class CrippleController
    {
        private readonly HashSet<Creature> crippled = new HashSet<Creature>();
        private readonly HashSet<Creature> crawling = new HashSet<Creature>();

        // Crawling NPCs whose own melee AI we switched off, with the value to restore.
        private readonly Dictionary<Creature, bool> meleeBefore = new Dictionary<Creature, bool>();

        // Crawling NPCs whose defense's blocking IK we switched off (CrawlHeightGuard), with the values to restore.
        private readonly Dictionary<Creature, KeyValuePair<bool, bool>> defenseIKBefore = new Dictionary<Creature, KeyValuePair<bool, bool>>();

        // Crawlers pick a weapon up by reaching, not with the game's standing pickup clip (GroundPickupRules).
        private readonly GroundPickup groundPickup = new GroundPickup();

        // Sitting crawlers lie back where the game's low moving tree kneels upright (SitClipRules).
        private readonly SitClip sitClip = new SitClip();

        // Crawl Turn Speed: crawling NPCs whose locomotion.turnSpeed we lowered, with the game's value.
        private readonly Dictionary<Creature, float> turnSpeedBefore = new Dictionary<Creature, float>();

        // Steady crawl pose: crawling NPCs that currently count as moving (CrawlGaitRules).
        private readonly HashSet<Creature> gaitMoving = new HashSet<Creature>();
        private readonly List<Creature> scratch = new List<Creature>();

        // Debug Logging only: when each crawling NPC last wrote a CRAWL POSE line.
        private readonly Dictionary<Creature, float> lastPoseLog = new Dictionary<Creature, float>();
        private const float PoseLogInterval = 0.5f;

        // Debug Logging only: crippled NPCs that died, watched for DeathWatchSeconds (DEATH POSE).
        private readonly Dictionary<Creature, float> deathWatch = new Dictionary<Creature, float>();
        private readonly Dictionary<Creature, float> deathLastLog = new Dictionary<Creature, float>();
        private readonly List<Creature> deathScratch = new List<Creature>();
        private const float DeathWatchSeconds = 6f;

        // Lie Flat Chance, rolled per NPC when its tendon is cut.
        private readonly Dictionary<Creature, DownedPose> poses = new Dictionary<Creature, DownedPose>();

        // Kneel Chance, rolled per crawling NPC when its tendon is cut.
        private readonly HashSet<Creature> kneel = new HashSet<Creature>();

        // Clutch Chest Chance, rolled per sitting crawler when its tendon is cut: these lie back plainly.
        private readonly HashSet<Creature> plainLying = new HashSet<Creature>();

        // Debug Logging only: FRAME lines after each visible switch (PoseTrace).
        private readonly PoseTrace trace = new PoseTrace();

        // Debug Logging only: who held each crawler's ragdoll last frame (GrabTraceRules), for the GRABBED / LET GO lines.
        private readonly Dictionary<Creature, GrabHold> grabSeen = new Dictionary<Creature, GrabHold>();

        // Crawlers knocked over and not yet back in their crawl pose, and since when the return runs (CrawlerStepFor).
        private readonly HashSet<Creature> knockedDown = new HashSet<Creature>();
        private readonly Dictionary<Creature, float> returning = new Dictionary<Creature, float>();

        // Sit Down Delay: when each sitting crawler stopped, the animator's direction of its last crawl, and the pose each
        // crawler shows (GAIT lines).
        private readonly Dictionary<Creature, float> stoppedAt = new Dictionary<Creature, float>();
        private readonly Dictionary<Creature, UnityEngine.Vector2> lastCrawlDirection = new Dictionary<Creature, UnityEngine.Vector2>();
        private readonly Dictionary<Creature, string> gaitShown = new Dictionary<Creature, string>();

        // The Speed/Strafe each sitting crawler's gait wrote last frame (CrawlGaitRules.ThroughBand).
        private readonly Dictionary<Creature, UnityEngine.Vector2> gaitWritten = new Dictionary<Creature, UnityEngine.Vector2>();

        // Kneelers whose fall-forward clip still holds the body standing (FallForwardRules).
        private sealed class Fall
        {
            public UnityEngine.AnimationClip Clip;
            public float Start;
            public FallPhase Phase;
        }

        private readonly Dictionary<Creature, Fall> falls = new Dictionary<Creature, Fall>();

        // A sitter's sink from its height at the cut to the crawl height (CollapseSinkRules): start time and start height.
        private readonly Dictionary<Creature, KeyValuePair<float, float>> sinking = new Dictionary<Creature, KeyValuePair<float, float>>();
        private const string FullBodyLayer = "FullBody";

        // Diagnosis of the fast turn after a hit from behind (Debug Logging, TURN lines): when the watch
        // started and the yaw seen in the last frame.
        private readonly Dictionary<Creature, float> turnWatch = new Dictionary<Creature, float>();
        private readonly Dictionary<Creature, float> turnLastYaw = new Dictionary<Creature, float>();
        private readonly List<Creature> turnScratch = new List<Creature>();
        private readonly List<Creature> guardScratch = new List<Creature>();

        // Crawlers whose stagger runs without its standing clip, and when it ends (CrawlReactionGuard.StaggerStepFor).
        private readonly Dictionary<Creature, float> staggerHeldUntil = new Dictionary<Creature, float>();

        // Crawlers whose brain is off (Brain.isUnconscious, e.g. the player's Discombobulate stun), for the BRAIN OFF/ON
        // lines and their pose windows (Debug Logging).
        private readonly HashSet<Creature> brainOff = new HashSet<Creature>();

        // The stun's clips when the NPC's hit reaction names none (as SkillDiscombobulate.StunCreature falls back).
        private const string DefaultStunAnimationId = "HumanStun";

        // SkillDiscombobulate keeps a stun in this creature variable: (wake time, stun time, refresh count). Read in 1.4.0.
        private const string StunWakeTimeVariable = "StunWakeTime";
        private const float TurnWatchSeconds = 2f;
        // 0.5 degrees: with Crawl Turn Speed 25 % a frame turns only 2-6 degrees, so 2 cut the turn's tail off.
        private const float TurnLogMinDegrees = 0.5f;

        // The game's stab deaths (bas.jsondb, 1.3.2): with moveDirection Forward they are
        // DeathKneelForward 1-3, which end face down (clip root rotation, read from
        // animations_assets_all.bundle).
        private const string FallForwardAnimationId = "HumanStabDeaths";
        private const string FallForwardClipName = "KneelForward";

        public bool IsCrippled(Creature creature) => crippled.Contains(creature);

        public void Cripple(Creature creature)
        {
            crippled.Add(creature);
            trace.Watch(creature, "CUT", 3f);
            trace.SeedJump(creature);
            // GuardReactions acts before the animator (PreAnimatorHook, right before the frame's animation step): true
            // while the creature's animator updates in that step (Normal), not in the physics step (AnimatePhysics).
            ModLog.Verbose("ANIMATOR | " + GameAdapters.Label(creature) + " | update mode "
                + (creature.animator != null ? creature.animator.updateMode.ToString() : "-"));
            CancelAttack(creature);
            var roll = UnityEngine.Random.value;
            var pose = CrippleRules.PoseFor(ModOptions.LieFlatChance, roll);
            poses[creature] = pose;
            var rolled = " (roll " + roll.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + ", lie flat chance " + OptionSpecs.LieFlatChance.Label(ModOptions.LieFlatChance) + ")";
            if (pose == DownedPose.Crawl)
            {
                var kneelRoll = UnityEngine.Random.value;
                var onKnees = Chance.Hits(ModOptions.KneelChance, kneelRoll);
                if (onKnees)
                {
                    kneel.Add(creature);
                }
                var clutchRoll = UnityEngine.Random.value;
                var clutch = Chance.Hits(ModOptions.ClutchChestChance, clutchRoll);
                if (!onKnees && !clutch)
                {
                    plainLying.Add(creature);
                }
                // The fall clip first: from the first crawl frame on, the body stays standing under it (FallHoldsStanding).
                if (onKnees)
                {
                    FallForward(creature);
                }
                else
                {
                    StartSink(creature);
                }
                Crawl(creature, 1f);
                ModLog.Verbose("COLLAPSE | " + GameAdapters.Label(creature) + " | tendon cut, down to the injured/crawl pose" + rolled
                    + " | " + (onKnees ? "kneel" : "sit") + " (roll " + kneelRoll.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                    + ", kneel chance " + OptionSpecs.KneelChance.Label(ModOptions.KneelChance) + ")"
                    + (onKnees ? "" : " | " + (clutch ? "clutching chest" : "lying back") + " (roll " + clutchRoll.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                        + ", clutch chest chance " + OptionSpecs.ClutchChestChance.Label(ModOptions.ClutchChestChance) + ")"));
            }
            else
            {
                Collapse(creature);
                ModLog.Verbose("COLLAPSE | " + GameAdapters.Label(creature) + " | tendon cut, held on the ground" + rolled);
            }
        }

        /// <summary>
        /// Debug Logging only: for the next 2 s, logs every frame in which the NPC's yaw changes by more than
        /// 0.5 degrees (TURN lines), with what may be turning it. Started on every player hit on an NPC, so a
        /// refused hit (the NPC stays up) shows the game's own turn for comparison.
        /// </summary>
        public void WatchTurns(Creature creature)
        {
            if (!ModOptions.DebugLogging || creature == null)
            {
                return;
            }
            turnWatch[creature] = UnityEngine.Time.time;
            turnLastYaw[creature] = creature.transform.eulerAngles.y;
            ModLog.Verbose("TURN | " + GameAdapters.Label(creature) + " | watch start | yaw="
                + creature.transform.eulerAngles.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                + " | to player " + AngleToPlayer(creature).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " deg"
                + " | locomotion turnSpeed=" + creature.locomotion.turnSpeed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }

        private void LogTurns()
        {
            if (turnWatch.Count == 0)
            {
                return;
            }
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var now = UnityEngine.Time.time;
            turnScratch.Clear();
            turnScratch.AddRange(turnWatch.Keys);
            foreach (var creature in turnScratch)
            {
                if (creature == null || now - turnWatch[creature] > TurnWatchSeconds)
                {
                    turnWatch.Remove(creature);
                    turnLastYaw.Remove(creature);
                    continue;
                }
                var yaw = creature.transform.eulerAngles.y;
                var change = UnityEngine.Mathf.DeltaAngle(turnLastYaw[creature], yaw);
                turnLastYaw[creature] = yaw;
                if (UnityEngine.Mathf.Abs(change) < TurnLogMinDegrees)
                {
                    continue;
                }
                var instance = creature.brain != null ? creature.brain.instance : null;
                var move = instance != null ? instance.GetModule<BrainModuleMove>(autoAddModuleIfMissing: false) : null;
                var defense = instance != null ? instance.GetModule<BrainModuleDefense>(autoAddModuleIfMissing: false) : null;
                var requests = string.Empty;
                if (move != null)
                {
                    foreach (var request in move.turnRequests)
                    {
                        requests += (request.handler != null ? request.handler.GetType().Name : "null") + "/" + request.turnMode
                            + " x" + request.turnSpeedRatio.ToString("0.##", ci) + " ";
                    }
                }
                var exclusive = move != null && move.exclusiveHandlerStack.Count > 0 && move.exclusiveHandlerStack[0] != null
                    ? move.exclusiveHandlerStack[0].GetType().Name
                    : "-";
                ModLog.Verbose("TURN | " + GameAdapters.Label(creature)
                    + " | t=" + (now - turnWatch[creature]).ToString("0.000", ci) + " s"
                    + " | yaw=" + yaw.ToString("0.0", ci) + " change=" + change.ToString("0.0", ci) + " deg in " + UnityEngine.Time.deltaTime.ToString("0.000", ci) + " s"
                    + " | to player " + AngleToPlayer(creature).ToString("0", ci) + " deg"
                    + " | busy=" + creature.IsAnimatorBusy() + " dynamicAnim=" + creature.isPlayingDynamicAnimation
                    + " defending=" + (creature.brain != null && creature.brain.isDefending)
                    + " | requests=" + (requests.Length > 0 ? requests : "none ") + "| exclusive=" + exclusive
                    + " | turnSpeed=" + creature.locomotion.turnSpeed.ToString("0.00", ci)
                    + " move x" + (move != null ? move.baseTurnSpeedMultiplier.ToString("0.##", ci) : "-")
                    + " defense ratio=" + (defense != null ? defense.turnSpeedRatio.ToString("0.##", ci) : "-")
                    + " | state=" + creature.state + " crippled=" + crippled.Contains(creature));
            }
        }

        // Signed horizontal angle from the NPC's facing to the player, degrees (0 = facing the player).
        private static float AngleToPlayer(Creature creature)
        {
            var player = Player.local != null ? Player.local.creature : null;
            if (player == null)
            {
                return float.NaN;
            }
            var to = player.transform.position - creature.transform.position;
            to.y = 0f;
            var forward = creature.transform.forward;
            forward.y = 0f;
            return UnityEngine.Vector3.SignedAngle(forward, to, UnityEngine.Vector3.up);
        }

        private DownedPose PoseOf(Creature creature)
        {
            return poses.TryGetValue(creature, out var pose) ? pose : DownedPose.Crawl;
        }

        /// <summary>Crippled and in the crawl pose (a standing ragdoll kept low).</summary>
        public bool IsCrawling(Creature creature) => crawling.Contains(creature);

        /// <summary>Crawling and up in the crawl pose: not knocked over and not on its way back (only then it swings).</summary>
        public bool IsCrawlingUp(Creature creature) => crawling.Contains(creature) && !knockedDown.Contains(creature);

        /// <summary>Crippled and either crawling or lying on the ground.</summary>
        public bool IsDowned(Creature creature) => crawling.Contains(creature) || (crippled.Contains(creature) && StateOf(creature).IsDown);

        /// <param name="crawlSpeedFactor">Weakening from the bleed-out, multiplies Crawl Speed.</param>
        public void Update(System.Func<Creature, float> crawlSpeedFactor)
        {
            LogDeathPoses();
            LogTurns();
            if (crippled.Count == 0)
            {
                return;
            }
            scratch.Clear();
            scratch.AddRange(crippled);
            foreach (var creature in scratch)
            {
                var action = CrippleRules.Decide(StateOf(creature), ModOptions.TendonEnabled, ModOptions.StandUpWhenDisabled, PoseOf(creature));
                switch (action)
                {
                    case CrippleAction.HoldCrawl:
                        Crawl(creature, crawlSpeedFactor(creature));
                        break;
                    case CrippleAction.HoldDown:
                        StopCrawl(creature);
                        Hold(creature);
                        break;
                    case CrippleAction.Collapse:
                        StopCrawl(creature);
                        Collapse(creature);
                        ModLog.Verbose("RE-COLLAPSE | " + GameAdapters.Label(creature) + " | was getting up while crippled");
                        break;
                    case CrippleAction.Release:
                        LetUp(creature);
                        Untrack(creature);
                        break;
                    case CrippleAction.Forget:
                        if (creature != null)
                        {
                            if (ModOptions.DebugLogging && creature.isKilled)
                            {
                                deathWatch[creature] = UnityEngine.Time.time;
                                deathLastLog[creature] = float.NegativeInfinity;
                            }
                            StopCrawl(creature);
                        }
                        Untrack(creature);
                        break;
                }
            }
        }

        /// <summary>After the animator ran: the FRAME lines of Debug Logging.</summary>
        public void LateUpdate()
        {
            trace.LateUpdate(crawling);
        }

        /// <summary>
        /// Lets every crippled NPC up again (mod disabled or unloaded), the same way as Release and Forget. The game
        /// 1.3.2 never calls ScriptDisable or ScriptUnload (no caller in ThunderRoad.dll), so this only runs if a later
        /// version or another mod does.
        /// </summary>
        public void ReleaseAll()
        {
            scratch.Clear();
            scratch.AddRange(crippled);
            foreach (var creature in scratch)
            {
                if (StateOf(creature).Exists && !creature.isKilled)
                {
                    LetUp(creature);
                }
                else if (creature != null)
                {
                    StopCrawl(creature);
                }
                Untrack(creature);
            }
            trace.Clear();
        }

        // Mod off with Stand Up When Disabled: the NPC gets up through the game's own stand-up
        // (BrainModuleHitReaction.OnCycle, once it lies still and no hold is left). A crawler is a standing ragdoll held
        // low: ending its crawl in place set the animator's Height from the crawl value to 1 in one frame and the body
        // sprang up without a get-up. It is put on the ground first (CrippleRules.ReleaseFor), which also gives its legs
        // the game's pins back (Ragdoll.SetState), and the clips the mod may have started end with the game's own abort
        // (the kneeler's fall forward, a ground swing).
        private void LetUp(Creature creature)
        {
            trace.Watch(creature, "RELEASE", 6f);
            var action = CrippleRules.ReleaseFor(crawling.Contains(creature));
            StopCrawl(creature);
            if (action == ReleaseAction.KnockDownThenRemoveHold)
            {
                creature.StopAnimation(interrupt: true);
                KnockDown(creature);
            }
            Release(creature);
            ModLog.Verbose("RELEASE | " + GameAdapters.Label(creature) + " | feature off, "
                + (action == ReleaseAction.KnockDownThenRemoveHold ? "put on the ground, " : string.Empty) + "the game stands it up");
        }

        // Every per-NPC record is dropped here, so no exit path (Release, Forget, ReleaseAll) leaves one behind.
        private void Untrack(Creature creature)
        {
            crippled.Remove(creature);
            poses.Remove(creature);
            kneel.Remove(creature);
            plainLying.Remove(creature);
            crawling.Remove(creature);
            meleeBefore.Remove(creature);
            // Put back, not only forgotten: creatures are pooled, the next spawn must block as the game wants.
            RestoreDefense(creature);
            groundPickup.Release(creature);
            sitClip.Release(creature);
            turnSpeedBefore.Remove(creature);
            gaitMoving.Remove(creature);
            lastPoseLog.Remove(creature);
            knockedDown.Remove(creature);
            returning.Remove(creature);
            returnWatch.Remove(creature);
            stoppedAt.Remove(creature);
            lastCrawlDirection.Remove(creature);
            gaitWritten.Remove(creature);
            gaitShown.Remove(creature);
            grabSeen.Remove(creature);
            falls.Remove(creature);
            sinking.Remove(creature);
            EndHeldStagger(creature);
            brainOff.Remove(creature);
        }

        private static CrippledCreatureState StateOf(Creature creature)
        {
            if (creature == null || !Creature.allActive.Contains(creature))
            {
                return new CrippledCreatureState { Exists = false };
            }
            return new CrippledCreatureState
            {
                Exists = true,
                IsKilled = creature.isKilled,
                IsDown = creature.state == Creature.State.Destabilized && !creature.ragdoll.standingUp,
            };
        }

        private void Collapse(Creature creature)
        {
            KnockDown(creature);
            Hold(creature);
        }

        // The game's own knock-down, the calls Creature.PushFallback makes.
        private static void KnockDown(Creature creature)
        {
            if (creature.ragdoll.standingUp)
            {
                creature.ragdoll.CancelGetUp(resetState: false);
            }
            creature.ragdoll.SetState(Ragdoll.State.Destabilized);
        }

        // Crawl pose, the same animator settings Burning uses for a burning NPC that drops:
        // a low Height and Injured = 1 blend the base layer's idle states into
        // Laying/LayingInjured and its moving states into Crawling/CrawlBackwards
        // (Human animator controller, read from animations_assets_all.bundle). The body
        // stays a standing ragdoll, so the AI keeps moving (slowly) and attacking.
        // Re-applied every frame: the game resets Height on state changes and while blocking.
        private void Crawl(Creature creature, float speedFactor)
        {
            if (CrawlReactionGuard.GuardInScriptUpdate(PreAnimatorHook.Installed, PreAnimatorHook.LastFrame, UnityEngine.Time.frameCount))
            {
                GuardReactions(creature, "frame");
            }
            LogPose(creature);
            TrackReturn(creature);
            TraceGrab(creature);
            GuardDefense(creature);
            groundPickup.Guard(creature);
            // Knocked over (a hard hit, a kick, a push): down until it lies still, then back into the crawl pose without the
            // game's get-up clip (CrippleRules.CrawlerStepFor). Meanwhile it does not move, its legs keep the game's pins
            // and it does not swing (IsCrawlingUp).
            var step = CrippleRules.CrawlerStepFor(CrawlerStateOf(creature));
            switch (step)
            {
                case CrawlerStep.StayDown:
                    StayDown(creature);
                    break;
                case CrawlerStep.StartReturn:
                    StartReturn(creature);
                    break;
                case CrawlerStep.Return:
                    FadeInPins(creature);
                    break;
                case CrawlerStep.EndReturn:
                    EndReturn(creature);
                    break;
                default:
                    if (creature.brain != null)
                    {
                        creature.brain.RemoveNoStandUpModifier(this);
                    }
                    break;
            }
            var down = step == CrawlerStep.StayDown || step == CrawlerStep.StartReturn || step == CrawlerStep.Return;
            creature.SetAnimatorHeightRatio(CrawlHeight(creature, down));
            creature.animator.SetFloat(Brain.hashInjured, CrippleRules.InjuredBlend(kneel.Contains(creature), !plainLying.Contains(creature)));
            creature.locomotion.SetAllSpeedModifiers(this, down ? 0f : ModOptions.CrawlSpeed * speedFactor);
            creature.ragdoll.forcePhysic.Add(this);
            crawling.Add(creature);
            sitClip.Guard(creature, SitClipRules.Wants(crawling: true, kneeler: kneel.Contains(creature)));
            SteadyGait(creature, down);
            if (!down)
            {
                SetLegStrength(creature, ModOptions.LegStrength);
            }
            SetTurnSpeed(creature);
            // The AI's own attack clips move the whole body and raise a crawling NPC
            // upright (headless pictures), so its melee is off while crawling; swings come
            // from GroundFightController on the upper-body layer (Ground Attacks).
            var melee = Melee(creature);
            if (melee != null && !meleeBefore.ContainsKey(creature))
            {
                meleeBefore[creature] = melee.meleeEnabled;
            }
            if (melee != null)
            {
                melee.meleeEnabled = false;
            }
        }

        // Steady crawl pose (always on since v0.8.11), see CrawlGaitRules. Runs in ScriptUpdate, which the game calls
        // after every Creature.ManagedUpdate in the same frame (UpdateManager.Update, then
        // ThunderScriptLoop), so it overrides that frame's Speed/Strafe from
        // Creature.UpdateLocomotionAnimation. Decided on the raw local velocity the game
        // derives them from, not on the animator values: those are damped and, once zeroed
        // here, would only creep back up from 0.
        // still: knocked over or on its way back into the crawl, where it holds its resting pose.
        private void SteadyGait(Creature creature, bool still)
        {
            if (kneel.Contains(creature))
            {
                KneelGait(creature, still);
                return;
            }
            var raw = RawGait(creature);
            var was = gaitMoving.Contains(creature);
            var moving = !still && CrawlGaitRules.IsMoving(was, raw.x, raw.y, ModOptions.CrawlStartSpeed, ModOptions.CrawlStopSpeed);
            var animator = creature.animator;
            if (moving && !CrawlGaitRules.ShowsCrawl(ModOptions.CrawlAnimation, moving))
            {
                // Crawl Animation off: it moves on in its sitting pose, the crawl clip never shows.
                gaitMoving.Add(creature);
                stoppedAt.Remove(creature);
                lastCrawlDirection.Remove(creature);
                WriteGait(creature, 0f, 0f, throughBand: false);
                ShowGait(creature, "sitting", raw);
                return;
            }
            if (moving)
            {
                gaitMoving.Add(creature);
                stoppedAt.Remove(creature);
                // The game's own (damped) values this frame, slowed only across the band to the lying pose: the direction
                // a pause holds.
                lastCrawlDirection[creature] = WriteGait(creature, animator.GetFloat(Creature.hashSpeed), animator.GetFloat(Creature.hashStrafe), throughBand: true);
                ShowGait(creature, "crawling", raw);
                return;
            }
            gaitMoving.Remove(creature);
            if (was)
            {
                stoppedAt[creature] = UnityEngine.Time.time;
            }
            // Sit Down Delay: the AI crawls in bursts, and a crawler that sat down in every pause went knees -> seat ->
            // knees within half a second (Nadi 2026-11-30). A pause after a forward crawl holds the Crawling clip; after a
            // backward or sideways crawl it sits at once, since any hold there mixes in the upright kneel (v0.8.26).
            var since = stoppedAt.TryGetValue(creature, out var at) ? UnityEngine.Time.time - at : float.PositiveInfinity;
            if (still || !lastCrawlDirection.TryGetValue(creature, out var direction))
            {
                // Knocked over or on its way back: at once (the return resets the animator, Ragdoll.SetState).
                WriteGait(creature, 0f, 0f, throughBand: !still);
                ShowGait(creature, "sitting", raw);
                return;
            }
            var stop = CrawlGaitRules.StopFor(since, ModOptions.SitDownDelay, direction.x, direction.y);
            if (stop == CrawlStop.HoldOnAllFours)
            {
                var hold = CrawlGaitRules.HoldGait();
                WriteGait(creature, hold.Speed, hold.Strafe, throughBand: true);
                ShowGait(creature, "pausing on all fours after a forward crawl", raw, direction);
                return;
            }
            // v0.8.27: the stop slides Speed/Strafe to 0 over the game's damping time instead of in one frame, which showed
            // the tree's (0, 0) sample at full weight for a frame (CrawlGaitRules.SitGait).
            var sit = CrawlGaitRules.SitGait(CrawlGaitRules.SitFrom(stop, since, ModOptions.SitDownDelay, direction.x, direction.y), creature.animationDampTime);
            WriteGait(creature, sit.Speed, sit.Strafe, throughBand: true);
            ShowGait(creature, stop == CrawlStop.SitAtOnce ? "sitting at once after a backward or sideways crawl" : "sitting after Sit Down Delay", raw, direction);
        }

        // A sitting crawler's Speed/Strafe for this frame. throughBand: across the low tree's band between the Crawling
        // sample and the lying pose the values move no faster than the game's damping time allows (ThroughBand).
        private UnityEngine.Vector2 WriteGait(Creature creature, float speed, float strafe, bool throughBand)
        {
            var gait = new CrawlGait { Speed = speed, Strafe = strafe };
            if (throughBand && gaitWritten.TryGetValue(creature, out var last))
            {
                gait = CrawlGaitRules.ThroughBand(last.x, last.y, speed, strafe, UnityEngine.Time.deltaTime, creature.animationDampTime);
            }
            creature.animator.SetFloat(Creature.hashSpeed, gait.Speed);
            creature.animator.SetFloat(Creature.hashStrafe, gait.Strafe);
            var written = new UnityEngine.Vector2(gait.Speed, gait.Strafe);
            gaitWritten[creature] = written;
            return written;
        }

        // GAIT lines (Debug Logging) and a FRAME window on every change of the pose a crawler shows.
        // lastCrawl: the animator's Speed/Strafe of the last crawl frame, which decides a stop (CrawlGaitRules.StopFor).
        private void ShowGait(Creature creature, string shown, UnityEngine.Vector2 raw, UnityEngine.Vector2? lastCrawl = null)
        {
            if (gaitShown.TryGetValue(creature, out var before) && before == shown)
            {
                return;
            }
            gaitShown[creature] = shown;
            if (before == null && shown == "sitting")
            {
                // The crawl pose starts sitting (the cut, a return): no switch to show.
                return;
            }
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            ModLog.Verbose("GAIT | " + GameAdapters.Label(creature) + " | " + shown
                + " | raw speed=" + raw.x.ToString("0.00", ci)
                + " strafe=" + raw.y.ToString("0.00", ci)
                + (lastCrawl.HasValue
                    ? " | last crawl speed=" + lastCrawl.Value.x.ToString("0.00", ci) + " strafe=" + lastCrawl.Value.y.ToString("0.00", ci)
                    : string.Empty));
            trace.Watch(creature, "GAIT " + shown.Split(' ')[0], 2f);
        }

        // Kneel pose: always the forward moving blend tree, never the idle states or
        // CrawlBackwards, which sit or lie on the back (CrawlGaitRules.KneelGait). Start/stop
        // use the same hysteresis as the steady crawl pose.
        private void KneelGait(Creature creature, bool still)
        {
            var raw = RawGait(creature);
            var was = gaitMoving.Contains(creature);
            var moving = !still && CrawlGaitRules.IsMoving(was, raw.x, raw.y, ModOptions.CrawlStartSpeed, ModOptions.CrawlStopSpeed);
            var crawls = CrawlGaitRules.ShowsCrawl(ModOptions.CrawlAnimation, moving);
            ShowGait(creature, crawls ? "crawling" : "kneeling", raw);
            if (moving)
            {
                gaitMoving.Add(creature);
            }
            else
            {
                gaitMoving.Remove(creature);
            }
            var gait = CrawlGaitRules.KneelGait(crawls, raw.x, raw.y);
            creature.animator.SetFloat(Creature.hashSpeed, gait.Speed);
            creature.animator.SetFloat(Creature.hashStrafe, gait.Strafe);
        }

        // A cut in the middle of the NPC's own swing: the game cancels a running attack only for a hit of at least 5-10 %
        // of the NPC's health (BrainModuleMelee.OnDamageReceived; 5 % easy, 8 % medium, 10 % hard brains, bas.jsondb
        // 1.3.2), so after a lighter cut (a blade's edge the game scores as blunt deals 0.1-0.4) the full-body attack
        // clip played on and could hold the NPC upright over its crawl pose until the swing ended. The module's own
        // cancel, the call that damage check makes.
        private static void CancelAttack(Creature creature)
        {
            var melee = Melee(creature);
            if (melee == null || creature.brain == null || !creature.brain.isAttacking)
            {
                return;
            }
            melee.StopAttack(melee, melee.attack, melee.attackCount);
            ModLog.Verbose("ATTACK CANCELLED | " + GameAdapters.Label(creature) + " | cut during its swing");
        }

        private CrawlerState CrawlerStateOf(Creature creature)
        {
            var ragdoll = creature.ragdoll;
            var isReturning = returning.TryGetValue(creature, out var since);
            return new CrawlerState
            {
                KnockedOver = ragdoll.state == Ragdoll.State.Destabilized,
                GettingUp = ragdoll.standingUp,
                LiesStill = creature.fallState == Creature.FallState.StabilizedOnGround,
                HeldElsewhere = ragdoll.isGrabbed || ragdoll.isTkGrabbed || creature.isSwimming || HeldDownByOthers(creature) || KnockedOut(creature),
                Returning = isReturning,
                SinceReturn = isReturning ? UnityEngine.Time.time - since : 0f,
                ReturnDuration = ragdoll.preStandUpDuration,
            };
        }

        // Another system's no-stand-up hold (electrocution, a gravity zone, being grabbed): the game would not stand it
        // up now either.
        private bool HeldDownByOthers(Creature creature)
        {
            if (creature.brain == null)
            {
                return false;
            }
            foreach (var holder in creature.brain.noStandupModifiers)
            {
                if (!ReferenceEquals(holder, this))
                {
                    return true;
                }
            }
            return false;
        }

        // Knocked out by a hard blow: the game's own stand-up waits out BrainModuleHitReaction's knockout time first.
        private static bool KnockedOut(Creature creature)
        {
            var instance = creature.brain != null ? creature.brain.instance : null;
            var hitReaction = instance != null ? instance.GetModule<BrainModuleHitReaction>(autoAddModuleIfMissing: false) : null;
            return hitReaction != null && UnityEngine.Time.time - hitReaction.knockoutTime <= hitReaction.knockoutDuration;
        }

        // Knocked over: it stays down until it lies still. If the game's stand-up began anyway, it is cancelled the
        // game's own way, which puts the body down again: its get-up clip is what raised the crawler to full height
        // (hips 0.84 m, run 20261130-094226) before the crawl pose dropped it within 0.3 s.
        private void StayDown(Creature creature)
        {
            returning.Remove(creature);
            if (creature.ragdoll.standingUp)
            {
                creature.ragdoll.CancelGetUp(resetState: true);
                ModLog.Verbose("GET-UP CANCELLED | " + GameAdapters.Label(creature) + " | crawler, back down");
            }
            Hold(creature);
            if (falls.TryGetValue(creature, out var fall) && CrawlHeightGuard.KnockdownDropsFall(fall.Phase))
            {
                // Down already: back in the crawl the pending clip would hold it standing again (headset run 2026-12-01).
                falls.Remove(creature);
                creature.StopAnimation();
                ModLog.Verbose("FALL FORWARD | " + GameAdapters.Label(creature) + " | dropped: knocked down before it ended");
            }
            if (knockedDown.Add(creature))
            {
                ModLog.Verbose("KNOCKED DOWN | " + GameAdapters.Label(creature) + " | crawler on the ground, stays down until it lies still");
                trace.Watch(creature, "KNOCKED DOWN", 9f);
            }
        }

        // Lies still: back into the crawl pose the way the game's stand-up begins (Ragdoll.StandUpCoroutine moves the
        // creature under the hips, makes the ragdoll stand, takes away the standing parts' zero gravity so the limp body
        // stays on the ground, and starts the pins at 0), but without its get-up clip: the animator's GetUp value stays
        // 0, so the crawl pose is what the pins pull the body into.
        private void StartReturn(Creature creature)
        {
            var ragdoll = creature.ragdoll;
            ragdoll.SetBodyPositionToHips();
            FaceForPose(creature);
            var lying = WatchReturn(creature);
            ragdoll.SetState(Ragdoll.State.Standing);
            ragdoll.RemovePhysicModifier(ragdoll);
            ragdoll.SetPinForceMultiplier(0f, 0f, 0f, 0f);
            if (creature.brain != null)
            {
                creature.brain.RemoveNoStandUpModifier(this);
            }
            returning[creature] = UnityEngine.Time.time;
            ModLog.Verbose("BACK TO CRAWL | " + GameAdapters.Label(creature) + " | lies still, pins fade in over "
                + ragdoll.preStandUpDuration.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s (the game's stand-up time) | " + lying);
            trace.Watch(creature, "BACK TO CRAWL", ragdoll.preStandUpDuration + 2f);
        }

        // The game's own fade of a stand-up: its curve over its stand-up time (Ragdoll.standUpCurve, preStandUpDuration).
        private void FadeInPins(Creature creature)
        {
            var ragdoll = creature.ragdoll;
            var since = UnityEngine.Time.time - returning[creature];
            var share = ragdoll.standUpCurve != null && ragdoll.preStandUpDuration > 0f
                ? ragdoll.standUpCurve.Evaluate(since / ragdoll.preStandUpDuration)
                : 1f;
            ragdoll.SetPinForceMultiplier(share, share, share, share);
        }

        // Back in the crawl: the game's own pins at the end of a stand-up (Ragdoll.ResetPinForce); Leg Strength follows.
        private void EndReturn(Creature creature)
        {
            returning.Remove(creature);
            knockedDown.Remove(creature);
            creature.ragdoll.ResetPinForce();
            if (creature.brain != null)
            {
                creature.brain.RemoveNoStandUpModifier(this);
            }
            ModLog.Verbose("BACK TO CRAWL | " + GameAdapters.Label(creature) + " | done");
            if (returnWatch.TryGetValue(creature, out var watch))
            {
                watch.DoneAt = UnityEngine.Time.time;
            }
        }

        // v1.0.2: SetBodyPositionToHips faces the creature for the game's get-up clips (face down: head first). A sitting
        // crawler's pose lies on its back, so it faces from its head to its hips instead (ReturnFacingRules): the head
        // stays where it lies and the body rolls about its length, where it used to swing over its hips. The parts keep
        // their place while the creature turns, as in the game's method.
        // Harness probe (harness/probe/return-roll.txt): ACHILLES_GAME_FACING=1 keeps the game's facing, to film the old swing.
        private static readonly bool GameFacingProbe = System.Environment.GetEnvironmentVariable("ACHILLES_GAME_FACING") == "1";

        private void FaceForPose(Creature creature)
        {
            var ragdoll = creature.ragdoll;
            if (GameFacingProbe || ragdoll.rootPart == null || ragdoll.headPart == null)
            {
                return;
            }
            var game = GameAdapters.ToVec3(creature.transform.forward);
            var forward = ReturnFacingRules.Forward(game, GameAdapters.ToVec3(ragdoll.rootPart.transform.position),
                GameAdapters.ToVec3(ragdoll.headPart.transform.position), poseOnBack: !kneel.Contains(creature));
            if (forward.Equals(game))
            {
                return;
            }
            foreach (var part in ragdoll.parts)
            {
                part.transform.SetParent(null, worldPositionStays: true);
            }
            creature.transform.rotation = UnityEngine.Quaternion.LookRotation(new UnityEngine.Vector3(forward.X, 0f, forward.Z), UnityEngine.Vector3.up);
            foreach (var part in ragdoll.parts)
            {
                part.transform.SetParent(part.root, worldPositionStays: true);
            }
        }

        // v1.0.2 (Debug Logging): how a knocked-over crawler's body comes into its crawl pose. At the start: face up or
        // down, and how far its head lies from where the pose puts it (ReturnFacingRules.HeadOffPose). Until 3 s after the
        // return: how high the hips came and how far the legs (hips to feet) turned at most, seen from the creature (a body swung
        // over its hips turns them around; one that rolls about its length and sits up keeps them, and a crawler turning
        // towards the player takes them along).
        private sealed class ReturnWatch
        {
            public UnityEngine.Vector3 Line;
            public float Peak;
            public float Turn;
            public float DoneAt = -1f;
        }

        private const float ReturnWatchSeconds = 3f;

        // From the hips to the middle of the feet, in the creature's own frame.
        private static UnityEngine.Vector3 LegsLine(Creature creature)
        {
            var ragdoll = creature.ragdoll;
            var left = ragdoll.GetPart(RagdollPart.Type.LeftFoot);
            var right = ragdoll.GetPart(RagdollPart.Type.RightFoot);
            if (ragdoll.rootPart == null || left == null || right == null)
            {
                return UnityEngine.Vector3.zero;
            }
            var feet = (left.transform.position + right.transform.position) * 0.5f;
            return creature.transform.InverseTransformDirection(feet - ragdoll.rootPart.transform.position);
        }

        private readonly Dictionary<Creature, ReturnWatch> returnWatch = new Dictionary<Creature, ReturnWatch>();

        private string WatchReturn(Creature creature)
        {
            var ragdoll = creature.ragdoll;
            if (!ModOptions.DebugLogging || ragdoll.rootPart == null || ragdoll.headPart == null)
            {
                returnWatch.Remove(creature);
                return "lying n/a";
            }
            var hips = ragdoll.rootPart.transform.position;
            var head = ragdoll.headPart.transform.position;
            var faceUp = ragdoll.rootPart.physicBody != null && ragdoll.rootPart.physicBody.transform.forward.y > 0f;
            var off = ReturnFacingRules.HeadOffPose(GameAdapters.ToVec3(creature.transform.forward), GameAdapters.ToVec3(hips), GameAdapters.ToVec3(head));
            returnWatch[creature] = new ReturnWatch { Line = LegsLine(creature), Peak = hips.y - creature.transform.position.y };
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return "lies face " + (faceUp ? "up" : "down") + ", its head " + (float.IsNaN(off) ? "n/a" : off.ToString("0", ci) + " deg")
                + " off where a pose on the back puts it" + (!kneel.Contains(creature) && ReturnFacingRules.IsReversed(off) ? " (REVERSED)" : string.Empty)
                + ", " + (kneel.Contains(creature) ? "kneeler (upright pose, keeps the game's facing)" : "sitter");
        }

        private void TrackReturn(Creature creature)
        {
            if (!returnWatch.TryGetValue(creature, out var watch))
            {
                return;
            }
            var ragdoll = creature.ragdoll;
            if (ragdoll.rootPart == null || ragdoll.headPart == null)
            {
                returnWatch.Remove(creature);
                return;
            }
            var hips = ragdoll.rootPart.transform.position;
            watch.Peak = UnityEngine.Mathf.Max(watch.Peak, hips.y - creature.transform.position.y);
            var now = ReturnFacingRules.LineTurn(GameAdapters.ToVec3(watch.Line), Vec3.Zero, GameAdapters.ToVec3(LegsLine(creature)));
            if (!float.IsNaN(now))
            {
                watch.Turn = UnityEngine.Mathf.Max(watch.Turn, now);
            }
            if (watch.DoneAt < 0f || UnityEngine.Time.time - watch.DoneAt < ReturnWatchSeconds)
            {
                return;
            }
            returnWatch.Remove(creature);
            var turn = watch.Turn;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            ModLog.Verbose("BACK TO CRAWL | " + GameAdapters.Label(creature) + " | " + ReturnWatchSeconds.ToString("0", ci) + " s later: its legs turned up to "
                + turn.ToString("0", ci) + " deg against its own facing" + (ReturnFacingRules.IsReversed(turn) ? " (SWUNG OVER ITS HIPS)" : string.Empty) + ", hips up to " + watch.Peak.ToString("0.00", ci) + " m");
        }

        // Falls forward with one of the game's own face-down stab deaths, played as a
        // one-shot on the FullBody layer (Creature.PlayAnimation); when it ends the animator
        // goes back to the base layer, where KneelGait keeps it kneeling.
        private void FallForward(Creature creature)
        {
            var data = Catalog.GetData<AnimationData>(FallForwardAnimationId, logWarning: false);
            AnimationData.Clip clip = null;
            if (data != null)
            {
                // Pick(Forward) returned Sword1h_Death_back in the first probe (run
                // 20261117-192804), so the face-down clips are chosen by name.
                var candidates = new List<AnimationData.Clip>();
                var listed = string.Empty;
                foreach (var c in data.animationClips)
                {
                    listed += (c.animationClip != null ? c.animationClip.name : "null") + "/" + c.moveDirection + " ";
                    if (c.animationClip != null && c.animationClip.name.IndexOf(FallForwardClipName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        candidates.Add(c);
                    }
                }
                ModLog.Verbose("FALL FORWARD clips | " + FallForwardAnimationId + " | " + listed);
                clip = candidates.Count > 0 ? candidates[UnityEngine.Random.Range(0, candidates.Count)] : null;
            }
            if (clip == null || clip.animationClip == null)
            {
                ModLog.Verbose("FALL FORWARD skipped | " + GameAdapters.Label(creature) + " | no forward clip in " + FallForwardAnimationId);
                return;
            }
            creature.PlayAnimation(clip.animationClip, loop: false);
            falls[creature] = new Fall { Clip = clip.animationClip, Start = UnityEngine.Time.time, Phase = FallPhase.Starting };
            ModLog.Verbose("FALL FORWARD | " + GameAdapters.Label(creature) + " | clip=" + clip.animationClip.name);
        }

        // A sitter sinks from its height at the cut (CollapseSinkRules); nothing to sink when it was low already.
        private void StartSink(Creature creature)
        {
            var from = creature.GetAnimatorHeightRatio();
            if (!CollapseSinkRules.Sinks(from, ModOptions.CrawlBodyHeight))
            {
                return;
            }
            sinking[creature] = new KeyValuePair<float, float>(UnityEngine.Time.time, from);
            ModLog.Verbose("SINK | " + GameAdapters.Label(creature) + " | height " + from.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " -> " + ModOptions.CrawlBodyHeight.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " over "
                + CollapseSinkRules.Seconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s, as a falling body");
        }

        // The crawl pose's Height this frame: standing under a kneeler's fall clip, sinking after a sitter's cut, else the crawl height.
        private float CrawlHeight(Creature creature, bool down)
        {
            if (!down && FallHoldsStanding(creature))
            {
                return 1f;
            }
            if (down || !sinking.TryGetValue(creature, out var sink))
            {
                sinking.Remove(creature);
                return ModOptions.CrawlBodyHeight;
            }
            var elapsed = UnityEngine.Time.time - sink.Key;
            if (CollapseSinkRules.Done(elapsed))
            {
                sinking.Remove(creature);
            }
            return CollapseSinkRules.HeightAt(sink.Value, ModOptions.CrawlBodyHeight, elapsed);
        }

        // The kneeler's fall forward plays on the animator's FullBody layer (the layer BrainModuleDeath watches for its own
        // full-body clips). Until it starts to fade out, the base layer keeps the standing height, as the game does under
        // its death clips: the crawl pose underneath had dropped the body at once and the clip, fading in from standing,
        // pulled it back up (it went down twice, Nadi 2026-11-30). Then the kneel pose is underneath before the clip lets go.
        private bool FallHoldsStanding(Creature creature)
        {
            if (!falls.TryGetValue(creature, out var fall))
            {
                return false;
            }
            var animator = creature.animator;
            var layer = animator.GetLayerIndex(FullBodyLayer);
            var isCurrent = layer >= 0 && HasClip(animator.GetCurrentAnimatorClipInfo(layer), fall.Clip);
            var isNext = layer >= 0 && HasClip(animator.GetNextAnimatorClipInfo(layer), fall.Clip);
            var inTransition = layer >= 0 && animator.IsInTransition(layer);
            var phase = FallForwardRules.Next(fall.Phase, isCurrent, isNext, inTransition, UnityEngine.Time.time - fall.Start, fall.Clip.length);
            if (phase != fall.Phase)
            {
                fall.Phase = phase;
                ModLog.Verbose("FALL FORWARD | " + GameAdapters.Label(creature) + " | " + phase
                    + (phase == FallPhase.Done ? ", kneel pose underneath" : string.Empty));
            }
            if (FallForwardRules.HoldsStandingHeight(phase))
            {
                return true;
            }
            falls.Remove(creature);
            return false;
        }

        private static bool HasClip(UnityEngine.AnimatorClipInfo[] infos, UnityEngine.AnimationClip clip)
        {
            foreach (var info in infos)
            {
                if (info.clip == clip)
                {
                    return true;
                }
            }
            return false;
        }

        private const RagdollPart.Type LegParts =
            RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot;

        // Leg Strength. After a crawl stops, only the lower legs touch the ground while the
        // hips hang 0.3 m above the sitting pose for 3-4 s (CRAWL BODY log): the body rests
        // on its shins and the leg pins fold them into the sitting pose only slowly. From the
        // ragdoll's own standing values (Bone.ResetPinForce uses the same three). Re-applied
        // every frame: the game resets pins on ragdoll state changes (Ragdoll.ResetPinForce).
        private static void SetLegStrength(Creature creature, float multiplier)
        {
            var ragdoll = creature.ragdoll;
            var pin = CrippleRules.LegPin(multiplier, ragdoll.springRotationForce, ragdoll.damperRotationForce, ragdoll.maxRotationForce);
            foreach (var part in ragdoll.parts)
            {
                if (part != ragdoll.rootPart && (part.type & LegParts) != 0 && !part.isSliced && part.bone != null && part.bone.animationJoint != null)
                {
                    part.bone.SetPinRotationForce(pin.Spring, pin.Damper, pin.MaxForce);
                }
            }
        }

        // Crawl Turn Speed. The game's AI turns a crippled NPC as fast as a standing one: at 90 fps a
        // half turn in 0.17 s (run 20261120-112856). BrainModuleMove.UpdateTurn turns by a share of the
        // remaining angle that is proportional to locomotion.turnSpeed, and for NPCs nothing in the
        // game writes that field (only Player.CopyLocomotionValuesFrom), so the game's value is kept
        // here and put back in StopCrawl: the game reuses a dead NPC's object for a new spawn.
        // Re-applied every frame, so a menu change applies at once.
        private void SetTurnSpeed(Creature creature)
        {
            var locomotion = creature.locomotion;
            if (!turnSpeedBefore.TryGetValue(creature, out var game))
            {
                game = locomotion.turnSpeed;
                turnSpeedBefore[creature] = game;
            }
            var target = CrippleRules.CrawlTurnSpeed(game, ModOptions.CrawlTurnSpeed);
            if (locomotion.turnSpeed.Equals(target))
            {
                return;
            }
            locomotion.turnSpeed = target;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            ModLog.Verbose("TURN SPEED | " + GameAdapters.Label(creature) + " | " + target.ToString("0.00", ci)
                + " (Crawl Turn Speed " + OptionSpecs.CrawlTurnSpeed.Label(ModOptions.CrawlTurnSpeed)
                + ", game " + game.ToString("0.00", ci) + ")");
        }

        private void RestoreTurnSpeed(Creature creature)
        {
            if (!turnSpeedBefore.TryGetValue(creature, out var game))
            {
                return;
            }
            turnSpeedBefore.Remove(creature);
            creature.locomotion.turnSpeed = game;
            ModLog.Verbose("TURN SPEED | " + GameAdapters.Label(creature) + " | "
                + game.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " restored");
        }

        // Forward (x) and sideways (y) speed in the creature's own frame, as
        // Creature.UpdateLocomotionAnimation computes Speed/Strafe (without its in-air factor).
        private static UnityEngine.Vector2 RawGait(Creature creature)
        {
            var local = creature.transform.InverseTransformDirection(creature.currentLocomotion.velocity);
            var scale = creature.transform.lossyScale;
            return new UnityEngine.Vector2(local.z / scale.z, local.x / scale.x);
        }

        // Which animator layers drive the crawler (Debug Logging, with CRAWL POSE): the forward crawl looks like an
        // upright kneel with the sword in guard (showcase run 20261206-160255, probe crawl-upright with ground attacks
        // off); each layer's weight and the clips it plays, with their blend weights.
        private static void LogLayers(Creature creature, System.Globalization.CultureInfo ci)
        {
            var animator = creature.animator;
            var text = new System.Text.StringBuilder("LAYERS | " + GameAdapters.Label(creature));
            for (var i = 0; i < animator.layerCount; i++)
            {
                var weight = i == 0 ? 1f : animator.GetLayerWeight(i);
                text.Append(" | ").Append(i).Append(' ').Append(animator.GetLayerName(i)).Append(" w=").Append(weight.ToString("0.00", ci));
                if (weight <= 0f)
                {
                    continue;
                }
                foreach (var clip in animator.GetCurrentAnimatorClipInfo(i))
                {
                    if (clip.clip != null && clip.weight > 0.01f)
                    {
                        text.Append(' ').Append(clip.clip.name).Append('@').Append(clip.weight.ToString("0.00", ci));
                    }
                }
            }
            text.Append(" | lean ").Append(Lean(creature, true)).Append(" animated ").Append(Lean(creature, false));
            ModLog.Verbose(text.ToString());
        }

        // Debug Logging: the hips-to-head line's angle from vertical, physical or animated (0 upright, 90 face down or on its back).
        private static string Lean(Creature creature, bool physical)
        {
            RagdollPart hips = creature.ragdoll.rootPart, head = null;
            foreach (var part in creature.ragdoll.parts)
            {
                if (part.type == RagdollPart.Type.Head)
                {
                    head = part;
                }
            }
            if (hips == null || head == null || hips.bone == null || head.bone == null || hips.bone.animation == null || head.bone.animation == null)
            {
                return "-";
            }
            var from = physical ? hips.transform.position : hips.bone.animation.position;
            var to = physical ? head.transform.position : head.bone.animation.position;
            var line = to - from;
            return UnityEngine.Vector3.Angle(line, UnityEngine.Vector3.up).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " deg h"
                + line.y.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }

        // Diagnosis of the "floating sit" (Debug Logging): what the animator's Height was
        // before this frame's write (another module may have changed it since the last
        // frame), how high the hips are above the creature's ground point, and which AI
        // states were active.
        private void LogPose(Creature creature)
        {
            if (!ModOptions.DebugLogging)
            {
                return;
            }
            var now = UnityEngine.Time.time;
            if (lastPoseLog.TryGetValue(creature, out var last) && now - last < PoseLogInterval)
            {
                return;
            }
            lastPoseLog[creature] = now;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var hips = creature.ragdoll.rootPart != null
                ? creature.ragdoll.rootPart.transform.position.y - creature.transform.position.y
                : float.NaN;
            var brain = creature.brain;
            LogLayers(creature, ci);
            ModLog.Verbose("CRAWL POSE | " + GameAdapters.Label(creature)
                + " | height before=" + creature.GetAnimatorHeightRatio().ToString("0.00", ci)
                + " set=" + ModOptions.CrawlBodyHeight.ToString("0.00", ci)
                + " | hips=" + hips.ToString("0.00", ci) + " m"
                + " animated hips=" + AnimatedHeight(creature, creature.ragdoll.rootPart).ToString("0.00", ci)
                + " feet=" + FootHeights(creature, ci)
                + " | " + RootPin(creature, ci)
                + " | under hips: " + UnderHips(creature, ci)
                + " | grounded=" + creature.locomotion.isGrounded
                + " | defending=" + (brain != null && brain.isDefending)
                + " dodging=" + (brain != null && brain.isDodging)
                + " dynamicAnim=" + creature.isPlayingDynamicAnimation
                + " block=" + creature.animator.GetFloat(Brain.hashBlock).ToString("0.00", ci)
                + " | anim state=" + creature.animator.GetCurrentAnimatorStateInfo(0).shortNameHash
                + " next=" + (creature.animator.IsInTransition(0) ? creature.animator.GetNextAnimatorStateInfo(0).shortNameHash.ToString(ci) : "-")
                + " transition=" + (creature.animator.IsInTransition(0) ? creature.animator.GetAnimatorTransitionInfo(0).normalizedTime.ToString("0.00", ci) : "-")
                + " speed=" + creature.animator.GetFloat(Creature.hashSpeed).ToString("0.00", ci)
                + " strafe=" + creature.animator.GetFloat(Creature.hashStrafe).ToString("0.00", ci)
                + " | move=" + creature.currentLocomotion.horizontalSpeed.ToString("0.00", ci) + " m/s"
                + " turn=" + creature.currentLocomotion.angularSpeed.ToString("0.0", ci) + " deg/s"
                + " raw speed=" + RawGait(creature).x.ToString("0.00", ci) + " strafe=" + RawGait(creature).y.ToString("0.00", ci)
                + " gait=" + (gaitMoving.Contains(creature) ? "moving" : "still")
                + " still pose=" + SitClip.Current(creature)
                + " | state=" + creature.state + " ragdoll=" + creature.ragdoll.state
                + " grab=" + GrabTraceRules.Label(GrabTraceRules.HoldOf(creature.ragdoll.isGrabbed, creature.ragdoll.isTkGrabbed)));
            ModLog.Verbose("CRAWL BODY | " + GameAdapters.Label(creature) + " | " + BodySupport(creature, ci));
        }

        // Debug Logging only: a GRABBED / LET GO / GRAB CHANGED line and a pose window when the player's hand or telekinesis
        // takes or leaves a crawler (GrabTraceRules). A crawler rose to hips 0.76 m during its return with its pins at
        // 0-2 % (headset log 2026-12-03 21:54:58); whether it was held up could not be read from that log.
        private void TraceGrab(Creature creature)
        {
            if (!ModOptions.DebugLogging)
            {
                return;
            }
            var ragdoll = creature.ragdoll;
            var hold = GrabTraceRules.HoldOf(ragdoll.isGrabbed, ragdoll.isTkGrabbed);
            grabSeen.TryGetValue(creature, out var before);
            var change = GrabTraceRules.ChangeEvent(before, hold);
            if (change == null)
            {
                return;
            }
            grabSeen[creature] = hold;
            ModLog.Verbose(change + " | " + GameAdapters.Label(creature) + " | " + GrabTraceRules.Label(before) + " -> "
                + GrabTraceRules.Label(hold) + " | ragdoll=" + ragdoll.state + " returning=" + returning.ContainsKey(creature)
                + " knocked down=" + knockedDown.Contains(creature));
            trace.Watch(creature, change, 3f);
        }

        // Diagnosis of a dead crippled NPC hanging stiffly above the ground (2026-11-17):
        // ragdoll state, animator, and per part the lowest collider point above the terrain
        // (cm), vertical velocity and the animation pin's rotation spring.
        private void LogDeathPoses()
        {
            if (deathWatch.Count == 0)
            {
                return;
            }
            var now = UnityEngine.Time.time;
            deathScratch.Clear();
            deathScratch.AddRange(deathWatch.Keys);
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var creature in deathScratch)
            {
                var since = now - deathWatch[creature];
                if (creature == null || since > DeathWatchSeconds)
                {
                    deathWatch.Remove(creature);
                    deathLastLog.Remove(creature);
                    continue;
                }
                if (now - deathLastLog[creature] < PoseLogInterval)
                {
                    continue;
                }
                deathLastLog[creature] = now;
                var ragdoll = creature.ragdoll;
                var ground = TerrainBelow(creature);
                var text = "DEATH POSE | " + GameAdapters.Label(creature) + " | t=" + since.ToString("0.0", ci) + " s"
                    + " | ragdoll=" + ragdoll.state + " animator=" + creature.animator.enabled
                    + " heightRatio=" + creature.GetAnimatorHeightRatio().ToString("0.00", ci)
                    + " | terrain=" + ground.ToString("0.00", ci) + " creatureY=" + creature.transform.position.y.ToString("0.00", ci) + " | ";
                foreach (var part in ragdoll.parts)
                {
                    var joint = part.bone != null ? part.bone.animationJoint : null;
                    text += part.type + " low=" + (LowestPoint(part.colliderGroup != null ? part.colliderGroup.colliders : null, ground) * 100f).ToString("0", ci)
                        + " vy=" + (part.physicBody != null ? part.physicBody.velocity.y.ToString("0.00", ci) : "-")
                        + " pin=" + (joint != null && joint.gameObject.activeInHierarchy ? joint.slerpDrive.positionSpring.ToString("0", ci) : "off")
                        + (part.physicBody != null && part.physicBody.isKinematic ? " kin" : string.Empty) + "; ";
                }
                ModLog.Verbose(text);
            }
        }

        // Height of the first collider below the hips that does not belong to the creature.
        private static float TerrainBelow(Creature creature)
        {
            var root = creature.ragdoll.rootPart;
            if (root == null)
            {
                return creature.transform.position.y;
            }
            var hits = UnityEngine.Physics.RaycastAll(root.transform.position + UnityEngine.Vector3.up, UnityEngine.Vector3.down, 5f, ~0, UnityEngine.QueryTriggerInteraction.Ignore);
            var best = float.NaN;
            var bestDistance = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (hit.collider.GetComponentInParent<Creature>() == creature || hit.collider.attachedRigidbody != null)
                {
                    continue;
                }
                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    best = hit.point.y;
                }
            }
            return float.IsNaN(best) ? creature.transform.position.y : best;
        }

        // Diagnosis of the slow sink after a crawl stops (Debug Logging): per body part the
        // lowest collider point above the ground point (cm) and its vertical velocity; the
        // held items' lowest point; the locomotion capsule. Shows what touches the ground
        // while the hips hang (2026-11-17: only the lower legs). Joint.currentForce of the
        // animation pins read 0 throughout, so it is not logged.
        private static string BodySupport(Creature creature, System.Globalization.CultureInfo ci)
        {
            var ground = creature.transform.position.y;
            var text = string.Empty;
            foreach (var part in creature.ragdoll.parts)
            {
                text += part.type + " low=" + (LowestPoint(part.colliderGroup != null ? part.colliderGroup.colliders : null, ground) * 100f).ToString("0", ci)
                    + " vy=" + (part.physicBody != null ? part.physicBody.velocity.y.ToString("0.00", ci) : "-") + "; ";
            }
            text += "| held " + HeldLow(creature.handLeft, "L", ground, ci) + HeldLow(creature.handRight, " R", ground, ci);
            var capsule = creature.locomotion.capsuleCollider;
            if (capsule != null)
            {
                text += " | capsule on=" + capsule.enabled + " bottom=" + ((capsule.bounds.min.y - ground) * 100f).ToString("0", ci)
                    + " height=" + capsule.height.ToString("0.00", ci) + " layer=" + UnityEngine.LayerMask.LayerToName(capsule.gameObject.layer);
            }
            return text;
        }

        private static string HeldLow(RagdollHand hand, string side, float ground, System.Globalization.CultureInfo ci)
        {
            var item = hand != null && hand.grabbedHandle != null ? hand.grabbedHandle.item : null;
            if (item == null)
            {
                return side + "=none";
            }
            var colliders = new List<UnityEngine.Collider>(item.GetComponentsInChildren<UnityEngine.Collider>());
            return side + "=" + item.data.id + " low=" + (LowestPoint(colliders, ground) * 100f).ToString("0", ci);
        }

        private static float LowestPoint(List<UnityEngine.Collider> colliders, float ground)
        {
            var lowest = float.PositiveInfinity;
            if (colliders != null)
            {
                foreach (var collider in colliders)
                {
                    if (collider != null && collider.enabled && !collider.isTrigger)
                    {
                        lowest = UnityEngine.Mathf.Min(lowest, collider.bounds.min.y - ground);
                    }
                }
            }
            return lowest;
        }

        private static string RootPin(Creature creature, System.Globalization.CultureInfo ci)
        {
            var root = creature.ragdoll.rootPart;
            if (root == null || root.bone == null || root.bone.animationJoint == null)
            {
                return "root pin none";
            }
            var drive = root.bone.animationJoint.yDrive;
            return "root pin spring=" + drive.positionSpring.ToString("0", ci)
                + " max=" + drive.maximumForce.ToString("0", ci)
                + " hipsAttached=" + creature.ragdoll.hipsAttached
                + " gravity=" + root.physicBody.useGravity
                + " kinematic=" + root.physicBody.isKinematic;
        }

        // Every collider straight below the hips down to the ground point, nearest first.
        private static string UnderHips(Creature creature, System.Globalization.CultureInfo ci)
        {
            var root = creature.ragdoll.rootPart;
            if (root == null)
            {
                return "-";
            }
            var origin = root.transform.position;
            var hits = UnityEngine.Physics.RaycastAll(origin, UnityEngine.Vector3.down, 1.5f, ~0, UnityEngine.QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            var text = string.Empty;
            foreach (var hit in hits)
            {
                text += hit.collider.name + "@" + hit.distance.ToString("0.00", ci)
                    + "[" + UnityEngine.LayerMask.LayerToName(hit.collider.gameObject.layer) + "] ";
            }
            return text.Length > 0 ? text : "nothing";
        }

        private static float AnimatedHeight(Creature creature, RagdollPart part)
        {
            return part != null && part.bone != null && part.bone.animation != null
                ? part.bone.animation.position.y - creature.transform.position.y
                : float.NaN;
        }

        // Physical / animated height of each foot above the creature's ground point.
        private static string FootHeights(Creature creature, System.Globalization.CultureInfo ci)
        {
            var text = string.Empty;
            foreach (var part in creature.ragdoll.parts)
            {
                if (part.type == RagdollPart.Type.LeftFoot || part.type == RagdollPart.Type.RightFoot)
                {
                    text += (part.type == RagdollPart.Type.LeftFoot ? "L" : " R")
                        + (part.transform.position.y - creature.transform.position.y).ToString("0.00", ci)
                        + "/" + AnimatedHeight(creature, part).ToString("0.00", ci);
                }
            }
            return text;
        }

        // The game's defense must not raise a crawler (CrawlHeightGuard): its blocking IK off, its flag down. The flag is
        // set back to true by the AI tree in the brain's update and taken down here, in ScriptUpdate after it, so neither
        // the defense's FixedUpdate nor a brain stop by another mod (Throat Balls' knock-out calls StopDefense) finds it up.
        // On the first crawl frame a running defense is stopped the game's way (hands and turn let go); the Height 1 it
        // writes is overwritten by the crawl pose in the same call, before the animator runs.
        private void GuardDefense(Creature creature)
        {
            var defense = Defense(creature);
            if (defense == null || creature.brain == null)
            {
                return;
            }
            if (!defenseIKBefore.ContainsKey(creature))
            {
                defenseIKBefore[creature] = new KeyValuePair<bool, bool>(defense.oneHandUsesIK, defense.shieldUsesIK);
                if (creature.brain.isDefending)
                {
                    defense.StopDefense();
                    ModLog.Verbose("DEFENSE | " + GameAdapters.Label(creature) + " | stopped for the crawl: blocking would stand it up");
                }
            }
            defense.oneHandUsesIK = CrawlHeightGuard.BlockingIK(crawling: true);
            defense.shieldUsesIK = CrawlHeightGuard.BlockingIK(crawling: true);
            if (CrawlHeightGuard.ClearsDefense(crawling: true, creature.brain.isDefending))
            {
                creature.brain.isDefending = false;
            }
        }

        /// <summary>Every crawler's stagger and cower (GuardReactions), once per frame right before the animators run (PreAnimatorHook).</summary>
        public void GuardAll(string via)
        {
            if (crawling.Count == 0)
            {
                return;
            }
            guardScratch.Clear();
            guardScratch.AddRange(crawling);
            foreach (var creature in guardScratch)
            {
                if (creature != null && !creature.isKilled)
                {
                    GuardReactions(creature, via);
                }
            }
        }

        /// <summary>
        /// The game's standing reactions must not play on a crawler (CrawlReactionGuard), and all are handled before the
        /// animator runs: the stagger loses its standing clip and runs on for Crawler Stagger Time, the cower is ended
        /// the game's own way, the stun loses its clip and runs on. Called every frame right before the animators
        /// (PreAnimatorHook, after every script's Update: DMCS starts its cower in its ScriptUpdate, after Achilles'), from
        /// the end of every hit on a crawler (AchillesTendonScript.OnCreatureHit, OnEnd, which Creature.Damage raises right
        /// after the game's hit reaction started its stagger: its clip goes inside the hit, before any other script runs), and
        /// in ScriptUpdate only for frames the hook does not cover (CrawlReactionGuard.GuardInScriptUpdate).
        /// </summary>
        /// <param name="via">For the log: "pre-animator", "hit" or "frame".</param>
        public void GuardReactions(Creature creature, string via)
        {
            var instance = creature.brain != null ? creature.brain.instance : null;
            var animator = creature.animator;
            if (instance == null || animator == null)
            {
                return;
            }
            var hitTrigger = animator.isActiveAndEnabled && animator.GetBool(Brain.hashHit);
            var held = staggerHeldUntil.TryGetValue(creature, out var heldUntil);
            var now = UnityEngine.Time.time;
            switch (CrawlReactionGuard.StaggerStepFor(hitTrigger, held, now, heldUntil, creature.brain.isUnconscious))
            {
                case StaggerStep.TakeBackClip:
                    // The animator never plays the standing clip; the game's StaggerCoroutine runs on (it waits for IsBusy,
                    // which stays set until the End step), so the crawler pauses and counts as staggered meanwhile.
                    animator.ResetTrigger(Brain.hashHit);
                    staggerHeldUntil[creature] = now + ModOptions.CrawlerStaggerTime;
                    trace.Watch(creature, "STAGGER CLIP STOPPED", 2f);
                    ModLog.Verbose("STAGGER CLIP STOPPED | " + GameAdapters.Label(creature) + " | " + creature.brain.currentStagger
                        + " | via " + via + " | held " + ModOptions.CrawlerStaggerTime.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s");
                    break;
                case StaggerStep.End:
                    ModLog.Verbose("STAGGER ENDS | " + GameAdapters.Label(creature) + " | " + creature.brain.currentStagger
                        + " | via " + via + " | " + EndHeldStagger(creature));
                    break;
            }
            var fear = instance.GetModule<BrainModuleFear>(autoAddModuleIfMissing: false);
            var cowering = fear != null && fear.isCowering;
            var cower = CrawlReactionGuard.ClipStopFor(cowering, cowering && ClipPlays(animator, fear.cowerAnimation));
            if (cower != ClipStop.None)
            {
                if (cower == ClipStop.Interrupt)
                {
                    creature.StopAnimation(interrupt: true);
                }
                fear.StopPanic();
                // As the game's own hit ends a panic (BrainModuleFear.CreatureHit): its behaviour tree runs again at the
                // fear module's next cycle.
                fear.endPanicBrainActiveTime = UnityEngine.Time.time;
                var busy = ClearBusyLeftBehind(creature);
                trace.Watch(creature, "COWER STOPPED", 2f);
                ModLog.Verbose("COWER STOPPED | " + GameAdapters.Label(creature) + " | " + cower + " | via " + via + " | " + busy);
            }
            // The stun (SkillDiscombobulate): only its clip goes. Its brain stays off and its wake-up timer runs, and its
            // stagger is held until the brain is back (StaggerStepFor), as the game's stagger waits for the stun clip. At
            // the wake-up SkillDiscombobulate.EndStun stops the clip plainly, which has nothing left to end, and switches
            // the brain back on.
            var stun = StunClipsSet(creature, animator) ? StunAnimation(instance) : null;
            var stunStarted = stun != null && IsClipOf(creature.GetOverrideClip(Creature.clipIndex.dynamicLoopClip), stun);
            var stunStop = CrawlReactionGuard.ClipStopFor(stunStarted, stunStarted && ClipPlays(animator, stun));
            if (stunStop != ClipStop.None)
            {
                creature.StopAnimation(interrupt: stunStop == ClipStop.Interrupt);
                var busy = ClearBusyLeftBehind(creature);
                trace.Watch(creature, "STUN CLIP STOPPED", 2f);
                ModLog.Verbose("STUN CLIP STOPPED | " + GameAdapters.Label(creature) + " | " + stunStop + " | via " + via + " | " + busy
                    + " | " + StunState(creature));
            }
            GuardLeftoverClip(creature, animator, via);
            TraceBrain(creature, via);
        }

        private readonly List<UnityEngine.AnimatorClipInfo> clipInfos = new List<UnityEngine.AnimatorClipInfo>();

        // A standing full-body clip whose owner's flags are already down (CrawlReactionGuard.CutsLeftoverClip): Throat Balls'
        // stun loop after its reaction ended, the cower's end clip after the cutting hit's own StopPanic. Cut with what
        // Creature.StopAnimation(interrupt: true) does on the FullBody layer, written to the animator directly when the game
        // has already dropped isPlayingDynamicAnimation (StopAnimation then does nothing). Read without allocating: the
        // clip counts first, the lists only while a clip is on the layer.
        private void GuardLeftoverClip(Creature creature, UnityEngine.Animator animator, string via)
        {
            var layer = animator.GetLayerIndex(FullBodyLayer);
            if (layer < 0 || !animator.isActiveAndEnabled)
            {
                return;
            }
            var hasCurrent = animator.GetCurrentAnimatorClipInfoCount(layer) > 0;
            var hasNext = animator.GetNextAnimatorClipInfoCount(layer) > 0;
            if (!hasCurrent && !hasNext)
            {
                return;
            }
            UnityEngine.AnimationClip current = null;
            UnityEngine.AnimationClip next = null;
            var dynamicCurrent = hasCurrent && DynamicClipOn(creature, animator, layer, nextClip: false, out current);
            var dynamicNext = hasNext && DynamicClipOn(creature, animator, layer, nextClip: true, out next);
            var cuts = CrawlReactionGuard.CutsLeftoverClip(falls.ContainsKey(creature), dynamicCurrent, dynamicNext,
                animator.IsInTransition(layer), animator.GetBool(Creature.hashDynamicInterrupt));
            if (!cuts)
            {
                return;
            }
            var wasPlaying = creature.isPlayingDynamicAnimation;
            if (wasPlaying)
            {
                creature.StopAnimation(interrupt: true);
            }
            else
            {
                animator.SetTrigger(Creature.hashDynamicInterrupt);
                animator.SetBool(Creature.hashDynamicLoop, false);
                animator.SetBool(Creature.hashDynamicLoop3, false);
                animator.SetFloat(Creature.hashDynamicSpeedMultiplier, 1f);
            }
            var busy = ClearBusyLeftBehind(creature);
            trace.Watch(creature, "LEFTOVER CLIP STOPPED", 2f);
            ModLog.Verbose("LEFTOVER CLIP STOPPED | " + GameAdapters.Label(creature) + " | "
                + (dynamicCurrent ? current.name : "-") + (dynamicNext ? " -> " + next.name : string.Empty)
                + " | dynamic clip flag " + wasPlaying + " | via " + via + " | " + busy);
        }

        // The layer's current (or next) clip is one of the creature's dynamic clips: the override slots Creature.PlayAnimation
        // fills (start A/B, loop, loop add, end), which hold the clips of whatever played last.
        private bool DynamicClipOn(Creature creature, UnityEngine.Animator animator, int layer, bool nextClip, out UnityEngine.AnimationClip clip)
        {
            clipInfos.Clear();
            if (nextClip)
            {
                animator.GetNextAnimatorClipInfo(layer, clipInfos);
            }
            else
            {
                animator.GetCurrentAnimatorClipInfo(layer, clipInfos);
            }
            foreach (var info in clipInfos)
            {
                if (info.clip != null && IsDynamicClip(creature, info.clip))
                {
                    clip = info.clip;
                    return true;
                }
            }
            clip = null;
            return false;
        }

        private static bool IsDynamicClip(Creature creature, UnityEngine.AnimationClip clip)
        {
            var slots = Creature.clipIndex;
            return clip == creature.GetOverrideClip(slots.dynamicStartClipA)
                || clip == creature.GetOverrideClip(slots.dynamicStartClipB)
                || clip == creature.GetOverrideClip(slots.dynamicLoopClip)
                || clip == creature.GetOverrideClip(slots.dynamicLoopAddClip)
                || clip == creature.GetOverrideClip(slots.dynamicEndClip);
        }

        // A start, loop and end clip play through Creature.PlayAnimation (it sets DynamicLoop3; the stun's AnimationData has
        // the three). Read first, so the stun's clips are only looked up while such clips play.
        private static bool StunClipsSet(Creature creature, UnityEngine.Animator animator)
        {
            return creature.isPlayingDynamicAnimation && animator.isActiveAndEnabled && animator.GetBool(Creature.hashDynamicLoop3);
        }

        // The stun's clips: BrainModuleHitReaction.stunAnimationID, the id its StaggerCoroutine plays (as does
        // SkillDiscombobulate.StunCreature for a stun without a hit).
        private static AnimationData StunAnimation(BrainData instance)
        {
            var reaction = instance.GetModule<BrainModuleHitReaction>(autoAddModuleIfMissing: false);
            var id = reaction != null && !string.IsNullOrWhiteSpace(reaction.stunAnimationID) ? reaction.stunAnimationID : DefaultStunAnimationId;
            return Catalog.TryGetData<AnimationData>(id, out var data, logWarning: false) ? data : null;
        }

        private static string StunState(Creature creature)
        {
            return creature.TryGetVariable<(float, float, int)>(StunWakeTimeVariable, out var stun)
                ? "stunned, wakes in " + (stun.Item1 - UnityEngine.Time.time).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s"
                : "not stunned";
        }

        // Debug Logging: when a crawler's brain goes off and comes back (the stun), with a pose window each, so the log
        // shows that it stays down through the wake-up too.
        private void TraceBrain(Creature creature, string via)
        {
            var off = creature.brain.isUnconscious;
            if (off == brainOff.Contains(creature))
            {
                return;
            }
            if (off)
            {
                brainOff.Add(creature);
            }
            else
            {
                brainOff.Remove(creature);
            }
            var what = off ? "BRAIN OFF" : "BRAIN ON";
            trace.Watch(creature, what, 3f);
            ModLog.Verbose(what + " | " + GameAdapters.Label(creature) + " | via " + via + " | " + StunState(creature));
        }

        // One of the clips of an AnimationData played through Creature.PlayAnimation (the cower's, the stun's) is the current
        // or the next clip of the animator's FullBody layer, the layer the dynamic clips play on (as FallHoldsStanding reads
        // the kneeler's fall forward).
        private static bool ClipPlays(UnityEngine.Animator animator, AnimationData animation)
        {
            var layer = animator.GetLayerIndex(FullBodyLayer);
            if (layer < 0 || animation == null || animation.animationClips == null)
            {
                return false;
            }
            var current = animator.GetCurrentAnimatorClipInfo(layer);
            var next = animator.GetNextAnimatorClipInfo(layer);
            foreach (var clip in animation.animationClips)
            {
                if (clip != null && clip.animationClip != null && (HasClip(current, clip.animationClip) || HasClip(next, clip.animationClip)))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsClipOf(UnityEngine.AnimationClip clip, AnimationData animation)
        {
            if (clip == null || animation == null || animation.animationClips == null)
            {
                return false;
            }
            foreach (var each in animation.animationClips)
            {
                if (each != null && each.animationClip == clip)
                {
                    return true;
                }
            }
            return false;
        }

        // The end of a stagger held without its clip (its time is up, or its NPC's crawl ends): IsBusy, which the clip that
        // never played would have cleared, is cleared, so the game's StaggerCoroutine ends the stagger the next frame.
        private string EndHeldStagger(Creature creature)
        {
            if (!staggerHeldUntil.Remove(creature) || creature == null || creature.animator == null)
            {
                return "nothing held";
            }
            return ClearBusyLeftBehind(creature);
        }

        // IsBusy after a stopped reaction (CrawlReactionGuard.ClearsBusy): cleared the way the game's own cancels clear
        // it (Creature.SetAnimatorBusy, as PickupItem's end callback does) when nothing busy is left in the animator and
        // no stagger is held.
        private string ClearBusyLeftBehind(Creature creature)
        {
            var running = BusyStatesRunning(creature.animator);
            var busy = creature.IsAnimatorBusy();
            var held = staggerHeldUntil.ContainsKey(creature);
            var clears = CrawlReactionGuard.ClearsBusy(busy, running, creature.isPlayingDynamicAnimation, held);
            if (clears)
            {
                creature.SetAnimatorBusy(false);
            }
            return "busy " + busy + (clears ? " -> False" : " kept") + " (busy states " + running
                + ", dynamic clip " + creature.isPlayingDynamicAnimation + (held ? ", stagger held" : string.Empty) + ")";
        }

        // The busy states the animator runs now: the count ThunderRoad.Utilities.BusyState keeps per animator (raised on a
        // busy state's enter, lowered on its exit; it sets IsBusy from it).
        private static int BusyStatesRunning(UnityEngine.Animator animator)
        {
            return ThunderRoad.Utilities.BusyState.animatorBusyStates.TryGetValue(animator, out var count) ? count : 0;
        }

        private void RestoreDefense(Creature creature)
        {
            if (!defenseIKBefore.TryGetValue(creature, out var before))
            {
                return;
            }
            defenseIKBefore.Remove(creature);
            var defense = Defense(creature);
            if (defense != null)
            {
                defense.oneHandUsesIK = before.Key;
                defense.shieldUsesIK = before.Value;
            }
        }

        private static BrainModuleDefense Defense(Creature creature)
        {
            return creature.brain != null && creature.brain.instance != null
                ? creature.brain.instance.GetModule<BrainModuleDefense>(autoAddModuleIfMissing: false)
                : null;
        }

        private static BrainModuleMelee Melee(Creature creature)
        {
            return creature.brain != null && creature.brain.instance != null
                ? creature.brain.instance.GetModule<BrainModuleMelee>(autoAddModuleIfMissing: false)
                : null;
        }

        // Puts back what the crawl changed. Height 1 and Injured 0 are the values the game itself writes back when a
        // creature that burned down (Burning, the same two animator values) despawns, since the game reuses the
        // object for a new spawn. A living crawler is never left like this: LetUp knocks it down in the same frame,
        // which sets the game's own Height and pins (Ragdoll.SetState).
        private void StopCrawl(Creature creature)
        {
            lastPoseLog.Remove(creature);
            EndHeldStagger(creature);
            if (!crawling.Remove(creature))
            {
                return;
            }
            creature.SetAnimatorHeightRatio(1f);
            creature.animator.SetFloat(Brain.hashInjured, 0f);
            creature.locomotion.RemoveSpeedModifier(this);
            RestoreTurnSpeed(creature);
            creature.ragdoll.forcePhysic.Remove(this);
            gaitMoving.Remove(creature);
            gaitWritten.Remove(creature);
            if (meleeBefore.TryGetValue(creature, out var enabled))
            {
                var melee = Melee(creature);
                if (melee != null)
                {
                    melee.meleeEnabled = enabled;
                }
                meleeBefore.Remove(creature);
            }
            RestoreDefense(creature);
            groundPickup.Release(creature);
            sitClip.Release(creature);
        }

        // The controller instance is the modifier key, so only its own hold is removed.
        // Explicit != null: ?. would skip Unity's destroyed-object check.
        private void Hold(Creature creature)
        {
            if (creature.brain != null)
            {
                creature.brain.AddNoStandUpModifier(this);
            }
        }

        private void Release(Creature creature)
        {
            if (creature.brain != null)
            {
                creature.brain.RemoveNoStandUpModifier(this);
            }
        }
    }
}
