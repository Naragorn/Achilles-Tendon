using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    public class CollapseVoiceRulesTests
    {
        [Fact]
        public void Free_mouth_cries_the_death_sound_out_loud()
        {
            var line = CollapseVoiceRules.CryFor(isMuffled: false);

            Assert.Equal("death", line.DialogId);
            Assert.True(line.AbnormalNoise);
            Assert.True(line.CheckMuffled);
        }

        [Fact]
        public void Covered_mouth_gives_the_muffled_death_sound_past_the_muffle()
        {
            var line = CollapseVoiceRules.CryFor(isMuffled: true);

            Assert.Equal("muffleddeath", line.DialogId);
            Assert.False(line.AbnormalNoise);
            Assert.False(line.CheckMuffled);
        }

        // Game 1.4.0: BrainModuleSpeak.Play loads the dialog in a coroutine before it plays, and the next Play on the
        // same voice stops that coroutine. The game's own pain sound for the cutting hit (BrainModuleSpeak.OnDamageEvent,
        // "hit") is asked for at the hit's end, while the cry asked for at its start was still loading: the cry never
        // played (harness/step4-d-collapse-cry.txt, runs 20261203-164024 and the v0.8.21 run beside it). So the cry is
        // asked for at the hit's end, after the game's own sound, and stops that one instead.
        [Theory]
        [InlineData(CryMoment.CutStart, false, false, CryAction.Queue)]
        [InlineData(CryMoment.HitEnd, true, false, CryAction.Play)] // the usual way: Creature.Damage raises the end of a hit that does not kill
        [InlineData(CryMoment.HitEnd, false, false, CryAction.None)] // any other hit
        [InlineData(CryMoment.HitEnd, true, true, CryAction.Drop)]
        [InlineData(CryMoment.Frame, true, false, CryAction.Play)] // the hit's end never came: played in the next frame
        [InlineData(CryMoment.Frame, true, true, CryAction.Drop)] // the cutting hit killed: the game plays its own death sound
        [InlineData(CryMoment.Frame, false, false, CryAction.None)]
        public void The_cry_is_asked_for_after_the_games_own_hit_sound(CryMoment moment, bool queued, bool killed, CryAction action)
        {
            Assert.Equal(action, CollapseVoiceRules.CryActionFor(moment, queued, killed));
        }
        // Game 1.4.0: an alert fighter cut from behind spots the player, and its AI's Speak action plays "enemyspotted"
        // through the same voice 0.04-0.17 s after the cry started (ThunderRoad.AI.Action.Speak.Evaluate calls
        // BrainModuleSpeak.Play, which stops the cry's coroutine; the new line releases the cry's audio source).
        // Probe run 20261206-171708: death Success, then enemyspotted Success 0.04 s and 0.17 s later. So while the cry
        // loads or plays, another line that got as far as stopping it asks for the cry once more.
        [Theory]
        [InlineData(true, VoiceOutcome.Played, 1, false, CryFollowUp.Playing)]
        [InlineData(true, VoiceOutcome.Refused, 1, false, CryFollowUp.GiveUp)] // the NPC cannot speak (unconscious, muffled)
        [InlineData(true, VoiceOutcome.Failed, 1, false, CryFollowUp.GiveUp)] // the cry's own clip is broken: asking again would fail too
        [InlineData(false, VoiceOutcome.Played, 1, false, CryFollowUp.AskAgain)] // the battle cry stopped it (loading or playing)
        [InlineData(false, VoiceOutcome.Failed, 1, false, CryFollowUp.AskAgain)] // stopped it, then failed itself
        [InlineData(false, VoiceOutcome.Refused, 1, false, CryFollowUp.Wait)] // refused before it touched the cry
        [InlineData(false, VoiceOutcome.Played, 0, false, CryFollowUp.GiveUp)] // asked again once already
        [InlineData(false, VoiceOutcome.Played, 1, true, CryFollowUp.GiveUp)] // killed meanwhile: the game plays its own death sound
        [InlineData(true, VoiceOutcome.Played, 0, true, CryFollowUp.Playing)]
        public void A_line_that_stops_the_cry_asks_for_it_once_more(bool isCry, VoiceOutcome outcome, int asksLeft, bool killed, CryFollowUp followUp)
        {
            Assert.Equal(followUp, CollapseVoiceRules.FollowUp(isCry, outcome, asksLeft, killed));
        }
    }
}
