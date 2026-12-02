namespace AchillesTendon.Logic
{
    /// <summary>
    /// How a crawler picks up a weapon. The game's unarmed behaviour tree (BehaviorTree_HumanUnarmed: find, walk to, pick
    /// up) ends in ThunderRoad.AI.Action.PickupItem with useIK false: it plays the clip HumanPickup, a standing bend-down,
    /// which stood the crawler up; the crawl then took it down again at once (headset run 2026-12-02). With useIK the same
    /// node reaches the hand to the item by IK and grabs it, without a clip; the height it writes meanwhile is overwritten
    /// by the crawl every frame (its coroutine writes at the end of the frame, the crawl in the next Update, before the
    /// animator). Read in ThunderRoad 1.3.2 (PickupItem.GrabCoroutine, GrabIKCoroutine).
    /// </summary>
    public static class GroundPickupRules
    {
        /// <summary>A crawler always reaches; any other creature keeps the game's choice.</summary>
        public static bool UsesIK(bool crawling, bool gameUsesIK) => crawling || gameUsesIK;

        /// <summary>
        /// The pickup nodes are looked up again only when the creature's tree is another one (a brain loaded anew, as by
        /// another mod's disarm): one reference compare a frame otherwise. No tree: nothing to walk.
        /// </summary>
        public static bool NeedsWalk(object walkedTree, object currentTree) => currentTree != null && !ReferenceEquals(walkedTree, currentTree);

        /// <summary>Seconds before a tree without any pickup node is walked again (its sub-trees may still be loading, or it has none).</summary>
        public const float EmptyRetrySeconds = 1f;

        /// <summary>A walk that found no pickup node keeps the tree unwalked until the retry time.</summary>
        public static bool MayRetry(float now, float retryAt) => now >= retryAt;
    }
}
