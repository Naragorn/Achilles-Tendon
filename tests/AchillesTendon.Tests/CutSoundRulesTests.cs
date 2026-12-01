using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    /// <summary>
    /// Nadi 2026-12-01: a cut tendon gets the "katsching" the game plays when a standing enemy's throat is cut and he dies
    /// at once. Measured in that day's Player.log (3 throat cuts): the game's melee kill stinger
    /// (Bas.Audio.Stinger.OnKillMele, effect ArenaOnKillStingerMele) twice, the unseen-kill one once.
    /// </summary>
    public class CutSoundRulesTests
    {
        [Fact]
        public void The_sound_is_the_games_melee_kill_effect()
        {
            Assert.Equal("ArenaOnKillStingerMele", CutSoundRules.EffectId);
        }

        [Theory]
        [InlineData(true, true, false)] // crippled: the sound
        [InlineData(false, true, false)] // Cut Sound off
        [InlineData(true, false, false)] // no cut
        public void A_crippling_cut_rings_while_the_option_is_on(bool on, bool cut, bool killedAtOnce)
        {
            Assert.Equal(on && cut, CutSoundRules.Plays(on, cut, killedAtOnce));
        }

        [Fact]
        public void A_cut_that_kills_at_once_rings_too()
        {
            // Nadi 2026-12-01: "sound auch bei achilles heels kills! da kam bisher nix": the game plays no kill sound for
            // the kill Achilles makes at the cut (Creature.Kill at the hit's start), so nothing would come.
            Assert.True(CutSoundRules.Plays(true, true, killedAtOnce: true));
            Assert.False(CutSoundRules.Plays(false, true, killedAtOnce: true));
        }

        [Fact]
        public void On_by_default()
        {
            Assert.True(CutSoundRules.DefaultOn);
        }
    }
}
