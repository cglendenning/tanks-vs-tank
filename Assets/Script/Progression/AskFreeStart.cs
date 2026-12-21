namespace TreadShred.Progression
{
    public static class AskFreeStart
    {
        public const int LastMission = 5;

        public static bool InProgress(PlayerProgression progression) =>
            !progression.IsCleared(DifficultyTier.Recruit, LastMission);
    }
}
