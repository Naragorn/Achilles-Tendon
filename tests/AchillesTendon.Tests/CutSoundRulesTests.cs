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
        public void A_crippling_cut_rings_while_the_option_is_on(bool on, bool crippled, bool killedAtOnce)
        {
            Assert.Equal(on && crippled, CutSoundRules.Plays(on, crippled, killedAtOnce));
        }

        [Fact]
        public void A_cut_that_kills_at_once_leaves_the_sound_to_the_game()
        {
            // The game plays its own kill sound for a kill; ours as well would be two.
            Assert.False(CutSoundRules.Plays(true, true, killedAtOnce: true));
        }

        [Fact]
        public void On_by_default()
        {
            Assert.True(CutSoundRules.DefaultOn);
        }
    }
}
