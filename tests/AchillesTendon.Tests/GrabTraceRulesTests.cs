using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // Headset log 2026-12-03 21:54:57-21:55:00 (v0.8.24): a crawler cut while getting up rose to hips 0.76 m (feet 0.92 m)
    // during its return into the crawl, with its pins at 0-2 % of their strength; its right hand rose fastest (1.97 m/s).
    // Whether the player held it up by the hand could not be read from the log: the crippled NPC's grab state is traced now.
    public class GrabTraceRulesTests
    {
        [Theory]
        [InlineData(false, false, GrabHold.None)]
        [InlineData(true, false, GrabHold.Hand)]
        [InlineData(false, true, GrabHold.Telekinesis)]
        [InlineData(true, true, GrabHold.HandAndTelekinesis)]
        public void The_hold_is_read_from_the_ragdolls_grab_flags(bool hand, bool telekinesis, GrabHold expected)
        {
            Assert.Equal(expected, GrabTraceRules.HoldOf(hand, telekinesis));
        }

        [Theory]
        [InlineData(GrabHold.None, "none")]
        [InlineData(GrabHold.Hand, "hand")]
        [InlineData(GrabHold.Telekinesis, "tk")]
        [InlineData(GrabHold.HandAndTelekinesis, "hand+tk")]
        public void Each_hold_has_a_short_label_for_the_log(GrabHold hold, string label)
        {
            Assert.Equal(label, GrabTraceRules.Label(hold));
        }

        [Theory]
        [InlineData(GrabHold.None, GrabHold.Hand, "GRABBED")]
        [InlineData(GrabHold.None, GrabHold.Telekinesis, "GRABBED")]
        [InlineData(GrabHold.None, GrabHold.HandAndTelekinesis, "GRABBED")]
        [InlineData(GrabHold.Hand, GrabHold.None, "LET GO")]
        [InlineData(GrabHold.Telekinesis, GrabHold.None, "LET GO")]
        [InlineData(GrabHold.HandAndTelekinesis, GrabHold.None, "LET GO")]
        [InlineData(GrabHold.Hand, GrabHold.Telekinesis, "GRAB CHANGED")]
        [InlineData(GrabHold.Hand, GrabHold.HandAndTelekinesis, "GRAB CHANGED")]
        [InlineData(GrabHold.HandAndTelekinesis, GrabHold.Telekinesis, "GRAB CHANGED")]
        public void A_change_of_the_hold_is_an_event(GrabHold before, GrabHold now, string expected)
        {
            Assert.Equal(expected, GrabTraceRules.ChangeEvent(before, now));
        }

        [Theory]
        [InlineData(GrabHold.None)]
        [InlineData(GrabHold.Hand)]
        [InlineData(GrabHold.Telekinesis)]
        [InlineData(GrabHold.HandAndTelekinesis)]
        public void The_same_hold_twice_is_no_event(GrabHold hold)
        {
            Assert.Null(GrabTraceRules.ChangeEvent(hold, hold));
        }
    }
}
