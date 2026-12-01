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
        /// A cut that cripples rings while Cut Sound is on. A cut that kills at once does not: a kill is the game's to
        /// sound (its kill stinger), ours as well would be two.
        /// </summary>
        public static bool Plays(bool on, bool crippled, bool killedAtOnce)
        {
            return on && crippled && !killedAtOnce;
        }
    }
}
