namespace AchillesTendon.Logic
{
    /// <summary>When the debug spheres are shown. Turned off, they go in the frame the option changes.</summary>
    public static class DebugMarkerRules
    {
        /// <summary>Show Heel Zones: a sphere at each heel of every living NPC, while the option and the mod are on.</summary>
        public static bool ZonesVisible(bool showHeelZones, bool tendonEnabled)
        {
            return showHeelZones && tendonEnabled;
        }

        /// <summary>
        /// Show Hit Markers: markers are made and kept while the option and the mod are on. Turning either off removes
        /// every marker at once, not when its Hit Marker Duration runs out.
        /// </summary>
        public static bool HitMarkersVisible(bool showHitMarkers, bool tendonEnabled)
        {
            return showHitMarkers && tendonEnabled;
        }
    }
}
