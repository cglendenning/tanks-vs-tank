using System;

namespace TreadShred.Progression
{
    public static class Campaign
    {
        public const int MissionsPerTier = ProgressionRules.MissionCount;
        public const int TierCount = (int)DifficultyTier.Elite + 1;
        public const int MissionTotal = MissionsPerTier * TierCount;
        public const string Cleared = "ALL 120 MISSIONS CLEARED";
        public const string PromotionLine = "ENEMIES ARE TOUGHER, FASTER AND FIRE MORE OFTEN";

        public static DifficultyTier TierOf(int number) => (DifficultyTier)((Checked(number) - 1) / MissionsPerTier);

        public static int MapOf(int number) => (Checked(number) - 1) % MissionsPerTier + 1;

        public static int Number(DifficultyTier tier, int map)
        {
            if (map < 1 || map > MissionsPerTier)
                throw new ArgumentOutOfRangeException(nameof(map), map, "Unknown map.");
            return (int)tier * MissionsPerTier + map;
        }

        public static int? Next(int number) => Checked(number) < MissionTotal ? number + 1 : (int?)null;

        public static bool Promotes(int number) => Checked(number) < MissionTotal && number % MissionsPerTier == 0;

        public static string TierName(DifficultyTier tier) => tier.ToString().ToUpperInvariant();

        public static string Header(DifficultyTier tier) =>
            TierName(tier) + " · " + Number(tier, 1) + "–" + Number(tier, MissionsPerTier);

        public static string HudLabel(int number) => "MISSION " + Checked(number) + " · " + TierName(TierOf(number));

        public static string PromotionTitle(DifficultyTier tier) => "PROMOTED TO " + TierName(tier);

        public static bool IsUnlocked(int number, Func<int, bool> cleared, Func<DifficultyTier, bool> tierOpen) =>
            Checked(number) == 1 || (tierOpen(TierOf(number)) && cleared(number - 1));

        private static int Checked(int number)
        {
            if (number < 1 || number > MissionTotal)
                throw new ArgumentOutOfRangeException(nameof(number), number, "Missions are numbered 1 to " + MissionTotal + ".");
            return number;
        }
    }
}
