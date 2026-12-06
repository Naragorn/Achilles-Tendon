using System.Collections.Generic;
using AchillesTendon.Logic;
using ThunderRoad;
using UnityEngine;

namespace AchillesTendon
{
    /// <summary>
    /// A sitting crawler's low Moving blend tree plays the lying pose where the game's tree kneels upright
    /// (SitClipRules). Applied on the creature's own AnimatorOverrideController (the one Creature.ApplyAnimatorController
    /// made for it) and put back when the crawl ends or the creature is untracked (pooled creatures are reused).
    /// Per frame: one dictionary lookup and one reference compare per crawler; the clip itself changes only on apply and
    /// restore (each change rebinds the animator's clips once, Unity docs AnimatorOverrideController).
    /// </summary>
    internal sealed class SitClip
    {
        private sealed class Applied
        {
            public AnimatorOverrideController Controller;
            public AnimationClip Before;
            public AnimationClip BeforeCrawl;
        }

        private readonly Dictionary<Creature, Applied> applied = new Dictionary<Creature, Applied>();

        public void Guard(Creature creature, bool wants)
        {
            var controller = creature.animator != null ? creature.animator.runtimeAnimatorController as AnimatorOverrideController : null;
            var has = applied.TryGetValue(creature, out var record);
            switch (SitClipRules.StepFor(wants, has, has && ReferenceEquals(record.Controller, controller)))
            {
                case SitClipStep.Apply:
                    Apply(creature, controller);
                    break;
                case SitClipStep.Restore:
                    Release(creature);
                    break;
                case SitClipStep.Forget:
                    applied.Remove(creature);
                    break;
                case SitClipStep.Reapply:
                    applied.Remove(creature);
                    Apply(creature, controller);
                    break;
            }
        }

        /// <summary>Puts the game's clip back (crawl over, released, untracked).</summary>
        public void Release(Creature creature)
        {
            if (!applied.TryGetValue(creature, out var record))
            {
                return;
            }
            applied.Remove(creature);
            if (record.Before == null || creature == null || creature.animator == null
                || !ReferenceEquals(creature.animator.runtimeAnimatorController, record.Controller))
            {
                return;
            }
            record.Controller[SitClipRules.KneelSampleClip] = record.Before;
            if (record.BeforeCrawl != null)
            {
                record.Controller[SitClipRules.ForwardCrawlClip] = record.BeforeCrawl;
            }
            ModLog.Verbose("SIT CLIP | " + GameAdapters.Label(creature) + " | " + SitClipRules.KneelSampleClip + " and " + SitClipRules.ForwardCrawlClip + " back");
        }

        /// <summary>Debug Logging: the clip the kneel sample plays now (one indexer read, CRAWL POSE lines only).</summary>
        public static string Current(Creature creature)
        {
            var controller = creature.animator != null ? creature.animator.runtimeAnimatorController as AnimatorOverrideController : null;
            var clip = controller != null ? controller[SitClipRules.KneelSampleClip] : null;
            return clip != null ? clip.name : "-";
        }

        private void Apply(Creature creature, AnimatorOverrideController controller)
        {
            if (controller == null)
            {
                return;
            }
            var before = controller[SitClipRules.KneelSampleClip];
            var lying = controller[SitClipRules.SitSampleClip];
            if (before == null || lying == null)
            {
                // Another animator (not the game's Human controller): nothing to swap. Remembered, so it is not looked up
                // every frame; Release finds the same clip to put back.
                applied[creature] = new Applied { Controller = controller, Before = before };
                ModLog.Verbose("SIT CLIP | " + GameAdapters.Label(creature) + " | no " + SitClipRules.KneelSampleClip + "/" + SitClipRules.SitSampleClip + " in its animator, left as it is");
                return;
            }
            controller[SitClipRules.KneelSampleClip] = lying;
            var crawl = controller[SitClipRules.ForwardCrawlClip];
            var scoot = controller[SitClipRules.BackCrawlClip];
            if (crawl != null && scoot != null)
            {
                controller[SitClipRules.ForwardCrawlClip] = scoot;
            }
            applied[creature] = new Applied { Controller = controller, Before = before, BeforeCrawl = scoot != null ? crawl : null };
            ModLog.Verbose("SIT CLIP | " + GameAdapters.Label(creature) + " | " + SitClipRules.KneelSampleClip + " -> " + lying.name
                + ", " + SitClipRules.ForwardCrawlClip + " -> " + (scoot != null ? scoot.name : "unchanged")
                + " (a sitter never kneels upright, standing still or crawling forward)");
        }
    }
}
