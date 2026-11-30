using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    // The debug spheres follow their options at once: turned off, they are gone in the same frame. Before 0.8.13 the
    // hit markers stayed until Hit Marker Duration ran out after Show Hit Markers was turned off (probe
    // harness/probe/state-changes.txt, section A).
    public class DebugMarkerRulesTests
    {
        [Theory]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public void Heel_zones_show_only_while_their_option_and_the_mod_are_on(bool showHeelZones, bool tendonEnabled, bool shown)
        {
            Assert.Equal(shown, DebugMarkerRules.ZonesVisible(showHeelZones, tendonEnabled));
        }

        [Theory]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public void Hit_markers_show_only_while_their_option_and_the_mod_are_on(bool showHitMarkers, bool tendonEnabled, bool shown)
        {
            Assert.Equal(shown, DebugMarkerRules.HitMarkersVisible(showHitMarkers, tendonEnabled));
        }
    }
}
