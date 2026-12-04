using System;

namespace AchillesTendon.Logic
{
    /// <summary>
    /// Debug Logging instrument (POSE JUMP lines): a crawler's animated pose jumping in one frame, the "flicker" of the
    /// rule that a state change shows no wrong pose for a single frame. Measured on the animated hips (the animator's
    /// pose, before the ragdoll's pins smooth it) between two consecutive traced frames.
    /// </summary>
    public static class PoseJumpRules
    {
        /// <summary>
        /// Metres the animated hips may move in one frame. Measured in the Windows run of 2026-12-04 (v0.8.26): the
        /// animator's own crossfades moved them at most 0.08 m a frame at 90 fps (0.1 m at 72 fps), the kneel flash at a
        /// sit-down 0.13-0.33 m.
        /// </summary>
        public const float MaxHipsStep = 0.12f;

        /// <param name="lastUp">/<paramref name="up"/>: the crawler stood in its crawl pose (Alive, a Standing ragdoll),
        /// not knocked over, where the pins are off and the return resets the animator.</param>
        public static bool IsJump(int lastFrame, float lastAnim, bool lastUp, int frame, float anim, bool up)
        {
            return lastUp && up && frame == lastFrame + 1 && Math.Abs(anim - lastAnim) > MaxHipsStep;
        }
    }
}
