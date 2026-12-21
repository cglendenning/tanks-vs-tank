using System;

namespace TreadShred.Progression
{
    public static class GroundRules
    {
        public const int MissionsPerGround = 5;
        public const int Grounds = 8;

        public const float TilingX = 6f;
        public const float TilingY = 5f;

        public static int GroundFor(int mission) => Math.Min(Grounds, Math.Max(1, (mission - 1) / MissionsPerGround + 1));

        public static string ResourcePath(int ground) => "Ground/ground-" + ground;
    }
}
