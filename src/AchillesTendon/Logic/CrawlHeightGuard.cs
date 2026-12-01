namespace AchillesTendon.Logic
{
    /// <summary>
    /// The crawl pose owns the animator's Height. Two writers stood a crawler up for a frame or longer (headset run
    /// 2026-12-01, FRAME trace: 0.2 -> 1.0 -> 0.2):
    /// - the game's defense: BrainModuleDefense.StopDefense writes Height 1 for a living creature whenever its defense
    ///   switches off (the AI tree's SetDefenseState, and the brain's stop when another mod knocks it out), and its
    ///   blocking IK (UpdateSideIK, while a one-handed weapon or a shield blocks) writes Lerp(1, b, closeness);
    /// - a kneeler's fall-forward clip still pending after a knockdown: back in the crawl, FallHoldsStanding held
    ///   Height 1 for its rest (about 0.65 s).
    /// Read in ThunderRoad 1.3.2 (BrainModuleDefense.StopDefense, UpdateMeleeProtect, UpdateSideIK).
    /// </summary>
    public static class CrawlHeightGuard
    {
        /// <summary>
        /// A crawler's defense flag is taken down (the field, not StopDefense, which would write Height 1): with it down,
        /// StopDefense writes nothing and the defense neither blocks nor dodges (BrainModuleDefense.canDodge needs it).
        /// </summary>
        public static bool ClearsDefense(bool crawling, bool defending) => crawling && defending;

        /// <summary>The defense's blocking IK (oneHandUsesIK, shieldUsesIK), whose dynamic height raises the body: off while crawling.</summary>
        public static bool BlockingIK(bool crawling) => !crawling;

        /// <summary>A knockdown ends a fall-forward clip that has not finished: the ragdoll took the body down already.</summary>
        public static bool KnockdownDropsFall(FallPhase phase) => FallForwardRules.HoldsStandingHeight(phase);
    }
}
