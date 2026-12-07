namespace AchillesTendon.Logic
{
    /// <summary>
    /// A cut NPC that sits down sinks to the crawl height like a falling body instead of in the cut's frame (Nadi
    /// 2026-12-07: "dass ich ihm die heels cutte und er direkt im nä frame am boden liegt. das sollte whl nicht so
    /// sein"). Before v1.0.1 the crawl pose wrote its Height at once; the animated hips stood at 0.10 m from the first
    /// frame and the pins pulled the body after them (headset log 2026-12-07: hips 0.96 -> 0.50 m in 0.09 s). Now the
    /// animator's Height goes from its value at the cut to the crawl height over <see cref="Seconds"/>, slowly first and
    /// faster towards the end (quadratic, as a fall). Kneelers keep their fall-forward clip (FallForwardRules).
    /// </summary>
    public static class CollapseSinkRules
    {
        /// <summary>
        /// From standing to sitting. A free fall of the hips (about 0.85 m) takes 0.42 s; legs that give way are a little
        /// slower. A guess, for the headset to judge.
        /// </summary>
        public const float Seconds = 0.5f;

        /// <summary>Whether there is anything to sink: the body stands higher than the crawl height.</summary>
        public static bool Sinks(float from, float to) => from > to + 0.01f;

        /// <summary>The animator Height <paramref name="elapsed"/> seconds after the cut.</summary>
        public static float HeightAt(float from, float to, float elapsed)
        {
            if (!Sinks(from, to) || elapsed >= Seconds)
            {
                return to;
            }
            if (elapsed <= 0f)
            {
                return from;
            }
            var t = elapsed / Seconds;
            return from - ((from - to) * t * t);
        }

        public static bool Done(float elapsed) => elapsed >= Seconds;
    }
}
