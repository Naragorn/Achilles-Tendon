namespace AchillesTendon.Logic
{
    /// <summary>
    /// The "katsching" of a cut tendon (Nadi, 2026-12-01: the sound the game plays when a standing enemy's throat is cut
    /// and he dies at once). Measured in that day's Player.log over 3 throat cuts: the game's melee kill stinger
    /// (effect ArenaOnKillStingerMele, Bas.Audio.Stinger.OnKillMele, one of 9 clips at random, Stinger mixer, volume
    /// 0.85) twice, and the unseen-kill stinger once. Achilles plays the game's own effect, so it sounds as in the game.
    /// </summary>
    public static class CutSoundRules
    {
        public const string EffectId = "ArenaOnKillStingerMele";

        public const bool DefaultOn = true;

        /// <summary>
        /// Every tendon cut rings while Cut Sound is on, the one that cripples and the one that kills at once (Instant
        /// Death Chance). Nadi 2026-12-01: "sound auch bei achilles heels kills! da kam bisher nix": the game plays no kill
        /// sound for the kill Achilles makes at the cut (Creature.Kill at the hit's start), so ours is the only one.
        /// </summary>
        public static bool Plays(bool on, bool cut, bool killedAtOnce)
        {
            return on && cut;
        }
    }
}
