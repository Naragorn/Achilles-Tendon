namespace AchillesTendon.Logic
{
    /// <summary>Who holds a crippled NPC's ragdoll: a hand (Ragdoll.isGrabbed), telekinesis (Ragdoll.isTkGrabbed), both or nobody.</summary>
    public enum GrabHold
    {
        None,
        Hand,
        Telekinesis,
        HandAndTelekinesis,
    }

    /// <summary>
    /// Debug Logging only. A crawler cut while getting up rose to hips 0.76 m during its return into the crawl, with its
    /// pins at 0-2 % of their strength (headset log 2026-12-03 21:54:58); the log could not tell whether the player held it
    /// up by the hand. The grab state goes into the FRAME lines, and each change of it is logged with a pose window.
    /// </summary>
    public static class GrabTraceRules
    {
        public static GrabHold HoldOf(bool hand, bool telekinesis)
        {
            if (hand)
            {
                return telekinesis ? GrabHold.HandAndTelekinesis : GrabHold.Hand;
            }
            return telekinesis ? GrabHold.Telekinesis : GrabHold.None;
        }

        public static string Label(GrabHold hold)
        {
            switch (hold)
            {
                case GrabHold.Hand:
                    return "hand";
                case GrabHold.Telekinesis:
                    return "tk";
                case GrabHold.HandAndTelekinesis:
                    return "hand+tk";
                default:
                    return "none";
            }
        }

        /// <summary>The log event for a change of the hold between two frames; null when it did not change.</summary>
        public static string ChangeEvent(GrabHold before, GrabHold now)
        {
            if (before == now)
            {
                return null;
            }
            if (before == GrabHold.None)
            {
                return "GRABBED";
            }
            return now == GrabHold.None ? "LET GO" : "GRAB CHANGED";
        }
    }
}
