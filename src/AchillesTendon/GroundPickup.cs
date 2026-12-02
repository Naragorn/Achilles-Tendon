using System.Collections.Generic;
using System.Reflection;
using AchillesTendon.Logic;
using ThunderRoad;
using ThunderRoad.AI;
using ThunderRoad.AI.Action;

namespace AchillesTendon
{
    /// <summary>
    /// A crawler picks a weapon up by reaching for it, not with the game's standing pickup clip (GroundPickupRules).
    /// Sets useIK on the PickupItem nodes of the crawler's own behaviour tree (each creature's brain holds its own copy)
    /// and puts the game's values back when the crawl ends. The tree is walked once per tree, then one reference compare
    /// a frame.
    /// </summary>
    internal sealed class GroundPickup
    {
        // ChildTreeNode keeps its sub-tree (the unarmed tree among them) in a private field.
        private static readonly FieldInfo ChildTreeField = typeof(ChildTreeNode).GetField("childTree", BindingFlags.Instance | BindingFlags.NonPublic);

        private sealed class Held
        {
            public object Tree;
            public float RetryAt;
            public readonly Dictionary<PickupItem, bool> GameValues = new Dictionary<PickupItem, bool>();
        }

        private readonly Dictionary<Creature, Held> held = new Dictionary<Creature, Held>();
        private static bool missingFieldLogged;

        /// <summary>Every frame of the crawl.</summary>
        public void Guard(Creature creature)
        {
            var tree = creature.brain != null && creature.brain.instance != null ? creature.brain.instance.tree : null;
            if (!held.TryGetValue(creature, out var h))
            {
                h = new Held();
                held[creature] = h;
            }
            if (!GroundPickupRules.NeedsWalk(h.Tree, tree) || !GroundPickupRules.MayRetry(UnityEngine.Time.time, h.RetryAt))
            {
                return;
            }
            Restore(h);
            var nodes = new List<PickupItem>();
            Collect(tree.rootNode, nodes, new HashSet<Node>());
            if (nodes.Count == 0)
            {
                h.RetryAt = UnityEngine.Time.time + GroundPickupRules.EmptyRetrySeconds;
                return;
            }
            h.Tree = tree;
            foreach (var node in nodes)
            {
                h.GameValues[node] = node.useIK;
                node.useIK = GroundPickupRules.UsesIK(crawling: true, node.useIK);
            }
            ModLog.Verbose("PICKUP | " + GameAdapters.Label(creature) + " | " + nodes.Count + " pickup node(s) reach by IK while crawling");
        }

        /// <summary>The crawl ended (stood up, died, despawned, untracked): the game's values back, the creature forgotten.</summary>
        public void Release(Creature creature)
        {
            if (creature != null && held.TryGetValue(creature, out var h))
            {
                Restore(h);
                held.Remove(creature);
            }
        }

        private static void Restore(Held h)
        {
            foreach (var pair in h.GameValues)
            {
                if (pair.Key != null)
                {
                    pair.Key.useIK = pair.Value;
                }
            }
            h.GameValues.Clear();
            h.Tree = null;
        }

        private static void Collect(Node node, List<PickupItem> found, HashSet<Node> seen)
        {
            if (node == null || !seen.Add(node))
            {
                return;
            }
            switch (node)
            {
                case PickupItem pickup:
                    found.Add(pickup);
                    break;
                case ControlNode control:
                    foreach (var child in control.childs)
                    {
                        Collect(child, found, seen);
                    }
                    break;
                case DecoratorNode decorator:
                    Collect(decorator.child, found, seen);
                    break;
                case ChildTreeNode childTree:
                    if (ChildTreeField == null)
                    {
                        if (!missingFieldLogged)
                        {
                            missingFieldLogged = true;
                            ModLog.Info("Ground pickup: this game version hides sub-trees differently; crawlers may still pick up standing");
                        }
                        break;
                    }
                    var sub = ChildTreeField.GetValue(childTree) as BehaviorTreeData;
                    if (sub != null)
                    {
                        Collect(sub.rootNode, found, seen);
                    }
                    break;
            }
        }
    }
}
