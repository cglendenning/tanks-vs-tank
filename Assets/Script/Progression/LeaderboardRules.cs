using TreadShred.Economy;

namespace TreadShred.Progression
{
    public static class LeaderboardRules
    {
        public static int? Baseline(long? gameCenterScore, int acceptedThisSession)
        {
            if (!gameCenterScore.HasValue)
                return null;
            return (int)System.Math.Max(gameCenterScore.Value, acceptedThisSession);
        }

        public static bool ShouldSubmit(int highScore, int onGameCenter)
        {
            return highScore > onGameCenter && highScore > 0 && highScore <= ScoreRules.MaxRunScore;
        }

        public const string SignInFromSettings = "SIGN IN TO GAME CENTER IN SETTINGS";

        public const string Title = "LEADERBOARD";
        public const string Subtitle = "HIGH SCORE: TOP 25";
        public const string Loading = "LOADING SCORES";
        public const string Empty = "NO SCORES YET. FINISH A MISSION TO RANK";

        public const string PrivateProfile = "YOUR PLAY GAMES PROFILE IS PRIVATE, SO OTHER PLAYERS CAN'T SEE YOUR SCORE";
        public const string MakeProfilePublic = "TO SHOW IT: PLAY STORE > PROFILE > SETTINGS > GENERAL > PLAY GAMES PROFILE > PUBLIC";

        public const string MakePublicButton = "GO PUBLIC AND COMPETE";
        public const string MakePublicHint = "THEN TAP PRIVACY & SETTINGS AND TURN OFF MAKE PROFILE PRIVATE";

        public const string ProfileHelpIntro = "PLAY GAMES MAKES NEW PROFILES PRIVATE, SO OTHER PLAYERS CAN'T SEE YOUR SCORE. TWO TAPS FIX IT:";
        public const string ProfileHelpStepOne = "1. TAP PRIVACY & SETTINGS";
        public const string ProfileHelpStepTwo = "2. TURN OFF MAKE PROFILE PRIVATE";
        public const string ProfileHelpStepThree = "3. COME BACK HERE TO SEE YOUR RANK";
        public const string OpenPlayGames = "OPEN PLAY GAMES";
        public const string NotNow = "NOT NOW";
        public const string Unavailable = "LEADERBOARD UNAVAILABLE. TRY AGAIN SOON";
        public const string Back = "BACK";

        public const int CatchUpReads = 4;
        public const float CatchUpSeconds = 2f;

        public static bool BoardBehind(long playerScoreOnBoard, int acceptedThisSession, int readsSoFar)
        {
            return acceptedThisSession > 0 && playerScoreOnBoard < acceptedThisSession && readsSoFar < CatchUpReads;
        }

        public static string ButtonLabel(int rank) => rank > 0 ? Title + " #" + CountText.Format(rank) : Title;

    }
}
