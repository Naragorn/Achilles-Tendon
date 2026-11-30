namespace AchillesTendon.Logic
{
    /// <summary>Where a kneeler's fall-forward clip is (CrippleController.FallForward).</summary>
    public enum FallPhase
    {
        /// <summary>No fall clip (a sitting crawler, or no clip found).</summary>
        None,

        /// <summary>Started; the animator has not picked it up yet.</summary>
        Starting,

        /// <summary>Fading in or running on the animator's FullBody layer.</summary>
        Playing,

        /// <summary>Fading out or gone: the kneel pose shows.</summary>
        Done,
    }

    /// <summary>
    /// The kneeler's fall forward (Nadi 2026-11-30: it went down twice). The game keeps a body standing under a full-body
    /// clip (BrainModuleDeath sets the animator's Height to 1 before its death clip); so does the kneeler until its clip
    /// starts to fade out. Then the kneel pose is underneath before the clip lets go.
    /// </summary>
    public static class FallForwardRules
    {
        public static FallPhase Next(FallPhase phase, bool clipIsCurrent, bool clipIsNext, bool layerInTransition, float sinceStart, float clipLength)
        {
            if (phase != FallPhase.Starting && phase != FallPhase.Playing)
            {
                return phase;
            }
            if (clipIsNext)
            {
                return FallPhase.Playing;
            }
            if (clipIsCurrent)
            {
                return layerInTransition ? FallPhase.Done : FallPhase.Playing;
            }
            if (phase == FallPhase.Starting)
            {
                // The animator picks a clip up in its next update; one it never picks up is given up after its own length.
                return sinceStart > clipLength ? FallPhase.Done : FallPhase.Starting;
            }
            return FallPhase.Done;
        }

        /// <summary>Whether the base layer keeps the standing height under the clip.</summary>
        public static bool HoldsStandingHeight(FallPhase phase)
        {
            return phase == FallPhase.Starting || phase == FallPhase.Playing;
        }
    }
}
