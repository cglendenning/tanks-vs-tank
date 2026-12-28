using TreadShred.Economy;

namespace TreadShred.Progression
{
    public static class ChallengeRules
    {
        public const string Title = "CHALLENGE A FRIEND";
        public const string DownloadPage = "https://tgtsgames.web.app/tread-shred/friend";

        public static string Message(int score) =>
            "I scored " + CountText.Format(score) + " in Tread Shred. Can you beat it?\n" + DownloadPage;
    }
}
