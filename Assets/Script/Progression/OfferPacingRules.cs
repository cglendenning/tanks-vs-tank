namespace TreadShred.Progression
{
    public static class OfferPacingRules
    {
        public const int NextMissionVictoryStride = 3;

        public static bool CanDismissImmediately => true;

        public static bool ProactiveShownThisSession { get; set; }

        public static bool AllowsProactiveOffer(bool askFree, bool proactiveShownThisSession)
        {
            return !askFree && !proactiveShownThisSession;
        }

        public static bool AllowsNextMissionOffer(bool askFree, bool proactiveShownThisSession,
            int victoriesSinceLastOffer, bool starterPackOnSale)
        {
            return AllowsProactiveOffer(askFree, proactiveShownThisSession)
                && !starterPackOnSale
                && victoriesSinceLastOffer >= NextMissionVictoryStride;
        }
    }
}
