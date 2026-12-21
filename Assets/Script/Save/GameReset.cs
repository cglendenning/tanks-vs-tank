using System;

namespace TreadShred.Save
{
    public static class GameReset
    {
        public const string ConfirmWord = "RESET";
        public const string Title = "RESET GAME";
        public const string Erases =
            "THIS ERASES ALL MISSIONS, MEDALS, COINS, GEMS (BOUGHT GEMS TOO), UPGRADES, WEAPONS AND SETTINGS.";
        public const string Prompt = "TYPE " + ConfirmWord + " TO CONFIRM";
        public const string Erase = "ERASE EVERYTHING";
        public const string Keep = "KEEP MY GAME";

        public const string ScoreStays = "YOUR BEST SCORE STAYS ON THE LEADERBOARD.";

        public static string Reach(bool android) =>
            "IT ALSO ERASES YOUR GAME'S BACKUP IN " + (android ? "GOOGLE PLAY GAMES" : "ICLOUD") + ". IT CANNOT BE UNDONE.";

        public static bool Confirms(string typed) =>
            typed != null && string.Equals(typed.Trim(), ConfirmWord, StringComparison.OrdinalIgnoreCase);
    }
}
