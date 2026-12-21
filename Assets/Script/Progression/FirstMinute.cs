namespace TreadShred.Progression
{
    public static class FirstMinute
    {
        public const int Mission = 1;
        public const string FireHint = "TAP HERE TO FIRE";
        public const string GetReady = "GET READY";
        public const string MoveHint = "MOVE WITH YOUR THUMB";

        public static bool InstantStart(bool missionOneCleared, bool instantStartUsed) => !missionOneCleared && !instantStartUsed;

        public static bool IsFirstPlay(int mission, DifficultyTier tier, bool missionOneCleared) =>
            mission == Mission && tier == DifficultyTier.Recruit && !missionOneCleared;
    }
}
