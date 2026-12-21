using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace TreadShred.Economy
{
    public static class OfferLabels
    {

        public static string ActionButton(string action, OfferPlan plan, string localizedPackPrice)
        {
            if (plan.CanSpendNow)
                return action + " FOR " + CountText.Format(plan.Cost) + " GEMS";
            return action + ": " + (string.IsNullOrEmpty(localizedPackPrice)
                ? "BUY " + CountText.Format(plan.PackToBuy.Gems) + " GEMS"
                : localizedPackPrice);
        }

        public static string Owned(int balance)
        {
            return "YOU HAVE " + CountText.Format(balance) + " GEMS";
        }

        public static string BalanceLine(int balance, OfferPlan plan)
        {
            if (plan.CanSpendNow)
                return Owned(balance);
            return Owned(balance) + ". NEED " + CountText.Format(plan.Cost);
        }

        public const string StarterPackTitle = "STARTER PACK";
        public const string StarterPackLimit = "ONE TIME ONLY";
        public const string StarterPackEquipped = StarterPackTitle + " EQUIPPED";

        public static string StarterPackCountdown(TimeSpan left)
        {
            var seconds = Math.Max(0, (int)Math.Ceiling(left.TotalSeconds));
            return "ENDS IN " + seconds / 60 + ":" + (seconds % 60).ToString("00");
        }

        public static bool NeedsConfirmation(OfferPlan plan)
        {
            return plan.CanSpendNow;
        }

        public static GemConfirmation Confirmation(GemOffer offer, int balance)
        {
            var cost = GemCatalog.Cost(offer);
            var title = offer == GemOffer.Overdrive ? "ACTIVATE OVERDRIVE?" : "USE ARMORED REDEPLOY?";
            return new GemConfirmation(title, "SPEND " + CountText.Format(cost) + " OF YOUR " + CountText.Format(balance) + " GEMS",
                "SPEND " + CountText.Format(cost) + " GEMS", "CANCEL");
        }

        public const string ArmOverdrive = "ARM OVERDRIVE";
        public const string ForNextMission = "FOR YOUR NEXT MISSION";
        public const string OverdriveShots = "2 SHOTS PER TAP";
        public const string OverdriveArmed = "OVERDRIVE ON FOR YOUR NEXT MISSION";
        public const string Active = "ACTIVE";
        public const string NoThanksPlay = "NO THANKS, PLAY";

        public const string KeepOverdrive = "KEEP OVERDRIVE";

        public const string Ready = "READY?";
        public const string Go = "GO";
        public const string NotYet = "NOT YET";

        public const string OverdriveActive = "OVERDRIVE ACTIVE";

        public const string ReviveWithFullArmor = "REVIVE NOW WITH FULL ARMOR";
        public const string NoThanks = "NO THANKS";
        public const string EndRun = "END RUN: SCORE BACK TO 0";

        public static string ReviveHeadline(int runScore) =>
            runScore > 0 ? "YOUR " + CountText.Format(runScore) + " SCORE RUN ENDS HERE" : ReviveWithFullArmor;

        public static string ReviveAction(int runScore) => runScore > 0 ? "REVIVE AND KEEP IT" : "REVIVE";

        public static string ReviveDecline(int runScore) => runScore > 0 ? EndRun : NoThanks;

        public static string RedeployKeeps(int scoreKept) =>
            CombatBoosts.RedeployExtraHits + " EXTRA HIT. KEEP YOUR " + CountText.Format(scoreKept) + " SCORE";

        public static string RetryCaptionFor(int scoreKept) => scoreKept > 0 ? EndRun : RetryCaption;

        public const string Retry = "RETRY";
        public const string SceneRetryLabel = "REDEPLOY";
        public const string RetryCaption = "SCORE STARTS OVER";

        public const string SupplyLasts = "FOR AT LEAST 5 MISSIONS";
        public const string OverdriveLasts = SupplyLasts;
        public const string OverdriveEffect = "2 SHOTS PER TAP " + OverdriveLasts;

        public static string OverdriveActiveDetail(int gemsSpent)
        {
            return gemsSpent > 0 ? CountText.Format(gemsSpent) + " GEMS SPENT" : "ON FROM AN EARLIER MISSION";
        }

        public static string OverdriveStatus(int gemsSpent) => OverdriveActive + "  |  " + OverdriveActiveDetail(gemsSpent);

        public const string StockUp = "MORE GEMS FOR OVERDRIVE, REDEPLOYS AND UPGRADES";

        public static string GemsAdded(GemPack pack) =>
            GemCatalog.IsStarterPack(pack) ? StarterPackEquipped : "+" + CountText.Format(pack.Gems) + " GEMS ADDED";

        public static string Pack(GemPack pack, string localizedPrice, string prefix = "")
        {
            var label = prefix + CountText.Format(pack.Gems) + " GEMS";
            return string.IsNullOrEmpty(localizedPrice) ? label : label + " FOR " + localizedPrice;
        }

        private static readonly Regex DollarPrice = new Regex(@"^\$(\d+\.\d{2})$");

        public static bool TryDollars(string price, out decimal amount)
        {
            amount = 0m;
            var match = price == null ? null : DollarPrice.Match(price);
            return match != null && match.Success &&
                decimal.TryParse(match.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out amount);
        }
    }
}
