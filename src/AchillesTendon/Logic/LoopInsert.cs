using System;
using System.Collections.Generic;

namespace AchillesTendon.Logic
{
    /// <summary>
    /// Where the crawler reaction guard goes in Unity's player loop (PreAnimatorHook): once, right before the system
    /// that evaluates the animators. Pure over plain lists, so every flow is testable without Unity.
    /// </summary>
    public static class LoopInsert
    {
        /// <summary>
        /// The systems with ours right before the first anchor and any earlier copy of ours taken out; null when there
        /// is no anchor (then nothing is installed and the guard runs in ScriptUpdate).
        /// </summary>
        public static List<T> Before<T>(IReadOnlyList<T> systems, Func<T, bool> isAnchor, Func<T, bool> isOurs, T ours)
        {
            var result = Without(systems, isOurs);
            var at = result.FindIndex(s => isAnchor(s));
            if (at < 0)
            {
                return null;
            }
            result.Insert(at, ours);
            return result;
        }

        /// <summary>The systems without ours, the rest in their order.</summary>
        public static List<T> Without<T>(IReadOnlyList<T> systems, Func<T, bool> isOurs)
        {
            var result = new List<T>();
            if (systems == null)
            {
                return result;
            }
            foreach (var system in systems)
            {
                if (!isOurs(system))
                {
                    result.Add(system);
                }
            }
            return result;
        }
    }
}
