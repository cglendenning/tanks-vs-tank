using TreadShred.Economy;
using System;

namespace TreadShred.Progression
{
    public static class ScoreRules
    {
        public const int KillPoints = 100;
        public const int ClearPoints = 500;

        public const int EnemiesPerPass = 222;
        public const int TierCount = (int)DifficultyTier.Elite + 1;

        public static int TierMultiplier(DifficultyTier tier)
        {
            switch (tier)
            {
                case DifficultyTier.Veteran:
                    return 2;
                case DifficultyTier.Elite:
                    return 3;
                default:
                    return 1;
            }
        }

        public static int KillValue(DifficultyTier tier) => KillPoints * TierMultiplier(tier);

        public static int ClearValue(DifficultyTier tier) => ClearPoints * TierMultiplier(tier);

        public static int MaxRunScore
        {
            get
            {
                var perPass = EnemiesPerPass * KillPoints + ProgressionRules.MissionCount * ClearPoints;
                var total = 0;
                for (var tier = 0; tier < TierCount; tier++)
                    total += perPass * TierMultiplier((DifficultyTier)tier);
                return total;
            }
        }

        public static string ScoreLine(int score) => "SCORE: " + CountText.Format(score);

        public static string HighScoreLine(int highScore, bool isNew) =>
            (isNew ? "NEW HIGH SCORE: " : "HIGH SCORE: ") + CountText.Format(highScore);

        public static string KillCallout(int points) => "TARGET DESTROYED +" + CountText.Format(points);

        public static string ClearCallout(int points) => "MISSION CLEAR +" + CountText.Format(points);

    }

    public readonly struct MissionScore
    {
        public MissionScore(bool won, int kills, int killPoints, int clearPoints, int runScore)
        {
            Won = won;
            Kills = kills;
            KillPoints = killPoints;
            ClearPoints = clearPoints;
            RunScore = runScore;
        }

        public bool Won { get; }
        public int Kills { get; }
        public int KillPoints { get; }
        public int ClearPoints { get; }

        public int RunScore { get; }
    }

    public sealed class ScoreRun
    {
        private int resumeFrom;

        public int Banked { get; private set; }

        public int Live(int kills, DifficultyTier tier) => Banked + Math.Max(kills, 0) * ScoreRules.KillValue(tier);

        public void Start()
        {
            Banked = 0;
            resumeFrom = 0;
        }

        public MissionScore Complete(bool won, int kills, DifficultyTier tier)
        {
            kills = Math.Max(kills, 0);
            var killPoints = kills * ScoreRules.KillValue(tier);
            if (!won)
            {
                var final = Banked + killPoints;
                resumeFrom = Banked;
                Banked = 0;
                return new MissionScore(false, kills, killPoints, 0, final);
            }
            var clear = ScoreRules.ClearValue(tier);
            Banked += killPoints + clear;
            resumeFrom = Banked;
            return new MissionScore(true, kills, killPoints, clear, Banked);
        }

        public int Resumable => resumeFrom;

        public void ResumeAfterRedeploy()
        {
            Banked = resumeFrom;
        }
    }
}
