namespace AchillesTendon.Logic
{
    /// <summary>
    /// Which way a knocked-over crawler faces when it goes back into its crawl pose (v1.0.2). The game faces the creature
    /// for its own get-up clips (Ragdoll.SetBodyPositionToHips): lying face up, feet first (a sit-up); lying face down,
    /// head first (a push-up). Achilles plays no get-up clip. A sitting crawler's pose lies on its back with the head
    /// behind the hips, so for a body lying face down that pose was head-to-feet reversed, and the pins swung the body
    /// over its hips into it (Nadi 2026-12-09). Facing from the head to the hips, the head stays where it lies and the
    /// body rolls about its length.
    /// </summary>
    public static class ReturnFacingRules
    {
        /// <summary>Metres the head must lie from the hips on the ground for the body to have a lying direction.</summary>
        public const float MinLyingLength = 0.25f;

        /// <summary>The creature's forward for the return: from the head to the hips for a pose on the back, else the game's.</summary>
        public static Vec3 Forward(Vec3 gameForward, Vec3 hips, Vec3 head, bool poseOnBack)
        {
            var line = (hips - head).Flattened;
            if (!poseOnBack || line.Magnitude < MinLyingLength)
            {
                return gameForward;
            }
            return line.Normalized;
        }

        /// <summary>
        /// Degrees between where the body's head lies and where a pose on the back puts it (behind the hips): 0 in place,
        /// 180 at the pose's feet. NaN when the body has no lying direction.
        /// </summary>
        public static float HeadOffPose(Vec3 creatureForward, Vec3 hips, Vec3 head)
        {
            var line = (hips - head).Flattened;
            if (line.Magnitude < MinLyingLength)
            {
                return float.NaN;
            }
            return Vec3.AngleDegrees(creatureForward.Flattened, line);
        }

        public static bool IsReversed(float headOffPose) => headOffPose > 90f;

        /// <summary>Degrees the body's hips-to-head line turned on the ground since <paramref name="startLine"/>; NaN without a direction.</summary>
        public static float LineTurn(Vec3 startLine, Vec3 hips, Vec3 head)
        {
            var now = (head - hips).Flattened;
            if (now.Magnitude < MinLyingLength || startLine.Flattened.Magnitude < MinLyingLength)
            {
                return float.NaN;
            }
            return Vec3.AngleDegrees(startLine.Flattened, now);
        }
    }
}
