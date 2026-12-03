using System.Collections.Generic;
using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    /// <summary>
    /// The crawler reaction guard joins Unity's player loop right before the animators evaluate (PreAnimatorHook).
    /// Run 20261203-155031: DMCS starts its cower in its ScriptUpdate, after Achilles', so the animator played the cower
    /// before the guard in Achilles' ScriptUpdate saw it the next frame, and the crawler stood up. Names stand for the
    /// systems of the PreLateUpdate phase (docs.unity.com, PlayerLoop.PreLateUpdate).
    /// </summary>
    public class LoopInsertTests
    {
        private const string Ours = "Guard";
        private const string Anchor = "DirectorUpdateAnimationBegin";

        private static List<string> Before(params string[] systems) =>
            LoopInsert.Before(systems, s => s == Anchor, s => s == Ours, Ours);

        [Fact]
        public void The_guard_goes_right_before_the_animators()
        {
            Assert.Equal(
                new[] { "AIUpdatePostScript", Ours, Anchor, "LegacyAnimationUpdate", "ScriptRunBehaviourLateUpdate" },
                Before("AIUpdatePostScript", Anchor, "LegacyAnimationUpdate", "ScriptRunBehaviourLateUpdate"));
        }

        [Fact]
        public void Installing_again_keeps_one_guard()
        {
            Assert.Equal(
                new[] { "AIUpdatePostScript", Ours, Anchor, "ScriptRunBehaviourLateUpdate" },
                Before("AIUpdatePostScript", Anchor, "ScriptRunBehaviourLateUpdate", Ours));
        }

        [Fact]
        public void Without_the_animators_system_nothing_is_installed()
        {
            Assert.Null(Before("AIUpdatePostScript", "ScriptRunBehaviourLateUpdate"));
            Assert.Null(LoopInsert.Before(null, s => s == Anchor, s => s == Ours, Ours));
        }

        [Fact]
        public void Removing_takes_out_every_copy_and_keeps_the_rest_in_order()
        {
            Assert.Equal(new[] { "A", Anchor, "B" }, LoopInsert.Without(new[] { Ours, "A", Anchor, Ours, "B" }, s => s == Ours));
            Assert.Equal(new[] { "A", Anchor }, LoopInsert.Without(new[] { "A", Anchor }, s => s == Ours));
            Assert.Empty(LoopInsert.Without<string>(null, s => s == Ours));
        }
    }
}
