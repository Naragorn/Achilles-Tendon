using AchillesTendon.Logic;
using System.Collections.Generic;
using System.Globalization;
using ThunderRoad;
using UnityEngine;

namespace AchillesTendon
{
    /// <summary>
    /// Debug Logging only: one FRAME line per frame for a few seconds after a visible switch of a crippled NPC
    /// (cut, gait switch, knock-down, release). Written in ScriptLateUpdate, after the animator ran, so a line shows
    /// the pose of the frame that is drawn: ragdoll state, physical and animated hips, the animator values the mod
    /// drives and the left calf's rotation pin. Evidence for the rule that a state change shows no wrong pose for a
    /// single frame (2026-11-30).
    /// </summary>
    internal sealed class PoseTrace
    {
        private sealed class Window
        {
            public string Event;
            public float Start;
            public float Until;
        }

        // POSE JUMP: each crawler's animated hips in the last frame (PoseJumpRules), sampled every frame with Debug Logging,
        // so the first frame of a FRAME window (a switch) is compared with the frame before it.
        private sealed class Sample
        {
            public int Frame = -1;
            public float Anim;
            public bool Up;
        }

        private readonly Dictionary<Creature, Sample> samples = new Dictionary<Creature, Sample>();
        private readonly List<Creature> sampleScratch = new List<Creature>();

        private readonly Dictionary<Creature, Window> windows = new Dictionary<Creature, Window>();
        private readonly List<Creature> scratch = new List<Creature>();

        /// <summary>
        /// The animated hips as they stand at the cut, so the collapse's first frames are checked for a POSE JUMP too (the
        /// creature becomes a crawler in the cut's frame; before v1.0.1 its first sample was already on the ground).
        /// </summary>
        public void SeedJump(Creature creature)
        {
            var root = creature != null ? creature.ragdoll.rootPart : null;
            if (!ModOptions.DebugLogging || root == null || root.bone == null || root.bone.animation == null)
            {
                return;
            }
            samples[creature] = new Sample
            {
                Frame = Time.frameCount - 1,
                Anim = root.bone.animation.position.y - creature.transform.position.y,
                Up = true,
            };
        }

        public void Watch(Creature creature, string what, float seconds)
        {
            if (!ModOptions.DebugLogging || creature == null)
            {
                return;
            }
            var now = Time.time;
            if (windows.TryGetValue(creature, out var running) && now <= running.Until)
            {
                // A switch inside a running window extends it; t stays counted from the first switch.
                running.Event += "+" + what;
                running.Until = Mathf.Max(running.Until, now + seconds);
                return;
            }
            windows[creature] = new Window { Event = what, Start = now, Until = now + seconds };
        }

        /// <param name="crawlers">The crawlers checked for a POSE JUMP this frame.</param>
        public void LateUpdate(IEnumerable<Creature> crawlers)
        {
            CheckJumps(crawlers);
            if (windows.Count == 0)
            {
                return;
            }
            var now = Time.time;
            scratch.Clear();
            scratch.AddRange(windows.Keys);
            foreach (var creature in scratch)
            {
                var window = windows[creature];
                if (creature == null || now > window.Until || !ModOptions.DebugLogging)
                {
                    windows.Remove(creature);
                    continue;
                }
                ModLog.Info(Line(creature, window, now));
            }
        }

        // POSE JUMP: the animated hips of a crawler up in its pose moved more than PoseJumpRules.MaxHipsStep in one frame.
        // Debug Logging only: one transform read per crawler and frame.
        private void CheckJumps(IEnumerable<Creature> crawlers)
        {
            if (!ModOptions.DebugLogging)
            {
                samples.Clear();
                return;
            }
            var frame = Time.frameCount;
            foreach (var creature in crawlers)
            {
                var root = creature != null ? creature.ragdoll.rootPart : null;
                if (root == null || root.bone == null || root.bone.animation == null)
                {
                    continue;
                }
                if (!samples.TryGetValue(creature, out var last))
                {
                    last = new Sample();
                    samples[creature] = last;
                }
                var anim = root.bone.animation.position.y - creature.transform.position.y;
                var up = creature.state == Creature.State.Alive && creature.ragdoll.state == Ragdoll.State.Standing;
                if (PoseJumpRules.IsJump(last.Frame, last.Anim, last.Up, frame, anim, up))
                {
                    var ci = CultureInfo.InvariantCulture;
                    ModLog.Info("POSE JUMP | " + GameAdapters.Label(creature)
                        + " | " + (windows.TryGetValue(creature, out var window) ? window.Event : "-") + " f=" + frame
                        + " | animated hips " + last.Anim.ToString("0.000", ci) + " -> " + anim.ToString("0.000", ci)
                        + " m in one frame (more than " + PoseJumpRules.MaxHipsStep.ToString("0.00", ci) + ")");
                }
                last.Frame = frame;
                last.Anim = anim;
                last.Up = up;
            }
            // Creatures no longer passed in (released, dead, pooled) are dropped.
            sampleScratch.Clear();
            foreach (var pair in samples)
            {
                if (pair.Key == null || pair.Value.Frame != frame)
                {
                    sampleScratch.Add(pair.Key);
                }
            }
            foreach (var creature in sampleScratch)
            {
                samples.Remove(creature);
            }
        }

        public void Clear()
        {
            windows.Clear();
            samples.Clear();
        }

        private static string Line(Creature creature, Window window, float now)
        {
            var ci = CultureInfo.InvariantCulture;
            var ragdoll = creature.ragdoll;
            var animator = creature.animator;
            var root = ragdoll.rootPart;
            var ground = creature.transform.position.y;
            var hips = root != null ? (root.transform.position.y - ground).ToString("0.000", ci) : "-";
            var animatedHips = root != null && root.bone != null && root.bone.animation != null
                ? (root.bone.animation.position.y - ground).ToString("0.000", ci)
                : "-";
            var text = "FRAME | " + GameAdapters.Label(creature) + " | " + window.Event + " t=" + (now - window.Start).ToString("0.000", ci)
                + " f=" + Time.frameCount
                + " | state=" + creature.state + " ragdoll=" + ragdoll.state + " up=" + ragdoll.standingUp
                + " grab=" + GrabTraceRules.Label(GrabTraceRules.HoldOf(ragdoll.isGrabbed, ragdoll.isTkGrabbed))
                + " | hips=" + hips + " anim=" + animatedHips;
            if (animator != null && animator.isActiveAndEnabled)
            {
                text += " | height=" + animator.GetFloat(Creature.hashHeight).ToString("0.00", ci)
                    + " injured=" + animator.GetFloat(Brain.hashInjured).ToString("0.00", ci)
                    + " speed=" + animator.GetFloat(Creature.hashSpeed).ToString("0.000", ci)
                    + " strafe=" + animator.GetFloat(Creature.hashStrafe).ToString("0.000", ci)
                    + " | layer0=" + animator.GetCurrentAnimatorStateInfo(0).shortNameHash
                    + (animator.IsInTransition(0)
                        ? " -> " + animator.GetNextAnimatorStateInfo(0).shortNameHash + " at " + animator.GetAnimatorTransitionInfo(0).normalizedTime.ToString("0.00", ci)
                        : string.Empty);
            }
            else
            {
                text += " | animator off";
            }
            text += " | dyn=" + creature.isPlayingDynamicAnimation + " atk=" + (creature.brain != null && creature.brain.isAttacking)
                + " | " + Reactions(creature)
                + " | calf pin=" + CalfPin(ragdoll, ci)
                + " | " + RightHand(creature, ci);
            return text;
        }

        // The weapon hand: physical and animated position (local to the creature root, so a turn of the whole body does
        // not count as hand movement), the gap between them, and who may steer it (hand IK weight and target, the
        // defense module, the animator's Block value).
        private static string RightHand(Creature creature, CultureInfo ci)
        {
            var hand = creature.ragdoll.GetPart(RagdollPart.Type.RightHand);
            if (hand == null)
            {
                return "rhand none";
            }
            var root = creature.transform;
            var physical = root.InverseTransformPoint(hand.transform.position);
            var animated = hand.bone != null && hand.bone.animation != null ? root.InverseTransformPoint(hand.bone.animation.position) : physical;
            var ik = creature.ragdoll.ik;
            var ikWeight = ik != null ? ik.GetHandPositionWeight(Side.Right) : 0f;
            var ikTarget = ik != null && ik.handRightTarget != null ? ik.handRightTarget.name : "-";
            var brain = creature.brain;
            return "rhand=" + Vec(physical, ci) + " anim=" + Vec(animated, ci)
                + " gap=" + Vector3.Distance(physical, animated).ToString("0.000", ci)
                + " ik=" + ikWeight.ToString("0.00", ci) + ":" + ikTarget
                + " def=" + (brain != null && brain.isDefending)
                + " block=" + (creature.animator != null && creature.animator.isActiveAndEnabled ? creature.animator.GetFloat(Brain.hashBlock).ToString("0.00", ci) : "-");
        }

        // The game's standing reactions a crawler must not show (CrawlReactionGuard): the stagger, its Hit trigger still
        // waiting for the animator, the animator's busy flag and the cower.
        private static string Reactions(Creature creature)
        {
            var brain = creature.brain;
            var animator = creature.animator;
            var on = animator != null && animator.isActiveAndEnabled;
            var fear = brain != null && brain.instance != null ? brain.instance.GetModule<BrainModuleFear>(autoAddModuleIfMissing: false) : null;
            return "stagger=" + (brain != null ? brain.currentStagger.ToString() : "-")
                + " hit=" + (on ? animator.GetBool(Brain.hashHit).ToString() : "-")
                + " busy=" + (on ? creature.IsAnimatorBusy().ToString() : "-")
                + " cower=" + (fear != null && fear.isCowering)
                + " dint=" + (on ? animator.GetBool(Creature.hashDynamicInterrupt).ToString() : "-")
                + " fb=" + (on ? FullBodyClips(animator) : "-");
        }

        // The clips on the animator's FullBody layer, where the dynamic clips play (a cower, a kneeler's fall forward):
        // current, then "->" and the next one while it blends over.
        private static string FullBodyClips(Animator animator)
        {
            var layer = animator.GetLayerIndex("FullBody");
            if (layer < 0)
            {
                return "none";
            }
            var text = Names(animator.GetCurrentAnimatorClipInfo(layer));
            if (animator.IsInTransition(layer))
            {
                text += "->" + Names(animator.GetNextAnimatorClipInfo(layer));
            }
            return text;
        }

        private static string Names(AnimatorClipInfo[] infos)
        {
            if (infos.Length == 0)
            {
                return "-";
            }
            var text = string.Empty;
            foreach (var info in infos)
            {
                text += (text.Length > 0 ? "+" : string.Empty) + (info.clip != null ? info.clip.name : "null");
            }
            return text;
        }

        private static string Vec(Vector3 v, CultureInfo ci)
        {
            return v.x.ToString("0.000", ci) + "," + v.y.ToString("0.000", ci) + "," + v.z.ToString("0.000", ci);
        }

        private static string CalfPin(Ragdoll ragdoll, CultureInfo ci)
        {
            var calf = ragdoll.GetPart(RagdollPart.Type.LeftLeg, RagdollPart.Section.Lower);
            var joint = calf != null && calf.bone != null ? calf.bone.animationJoint : null;
            if (joint == null || !joint.gameObject.activeInHierarchy)
            {
                return "off";
            }
            return joint.slerpDrive.positionSpring.ToString("0", ci);
        }
    }
}
