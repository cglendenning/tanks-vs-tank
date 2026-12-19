using System.Collections.Generic;
using System.Globalization;

namespace TreadShred.Analytics
{
    public sealed class AnalyticsEvent
    {
        public AnalyticsEvent(string name, IReadOnlyDictionary<string, object> parameters)
        {
            Name = name;
            Parameters = parameters;
        }

        public string Name { get; }

        // Values are string, long or double, the types Firebase accepts.
        public IReadOnlyDictionary<string, object> Parameters { get; }
    }

    // The custom events and user properties in R-ANALYTICS-EVENTS (D-021).
    public static class GameEvents
    {
        public const string AcquisitionSource = "acquisition_source";
        public const string AcquisitionCampaign = "acquisition_campaign";

        public static AnalyticsEvent MissionStart(int mission, string tier)
        {
            // Logged as string so GA4's customEvent:mission dimension populates (GA4 ignores int64 for custom dimensions).
            return Event("mission_start", ("mission", mission.ToString(CultureInfo.InvariantCulture)), ("tier", tier));
        }

        public static AnalyticsEvent MissionEnd(int mission, string tier, bool won, double durationSeconds, int coinsAwarded)
        {
            return Event("mission_end", ("mission", mission.ToString(CultureInfo.InvariantCulture)), ("tier", tier),
                ("result", won ? "win" : "loss"), ("duration_seconds", durationSeconds), ("coins_awarded", (long)coinsAwarded));
        }

        public static AnalyticsEvent UpgradePurchased(string track, int level, int coinsSpent, int gemsSpent)
        {
            return Event("upgrade_purchased", ("track", track), ("level", (long)level), ("coins_spent", (long)coinsSpent),
                ("gems_spent", (long)gemsSpent));
        }

        public static AnalyticsEvent OfferShown(string offer, int balanceGems)
        {
            return Event("offer_shown", ("offer", offer), ("balance_gems", (long)balanceGems));
        }

        public static AnalyticsEvent OfferAccepted(string offer, int gemsSpent, bool packBought)
        {
            // pack_bought is a GA4 custom dimension, which only reads string parameter values.
            return Event("offer_accepted", ("offer", offer), ("gems_spent", (long)gemsSpent), ("pack_bought", packBought ? "1" : "0"));
        }

        public static AnalyticsEvent GemPackPurchased(string productId, double price, string currency, string transactionId)
        {
            return Event("gem_pack_purchased", ("product_id", productId), ("price", price), ("currency", currency ?? string.Empty),
                ("transaction_id", transactionId ?? string.Empty));
        }

        /// <summary>D-021-AC-07: a store test account's purchase, recorded apart from gem_pack_purchased with the same fields.</summary>
        public static AnalyticsEvent TestPurchase(string productId, double price, string currency, string transactionId)
        {
            return Event("test_purchase", ("product_id", productId), ("price", price), ("currency", currency ?? string.Empty),
                ("transaction_id", transactionId ?? string.Empty));
        }

        private static AnalyticsEvent Event(string name, params (string Key, object Value)[] parameters)
        {
            var values = new Dictionary<string, object>();
            foreach (var parameter in parameters)
                values[parameter.Key] = parameter.Value;
            return new AnalyticsEvent(name, values);
        }
    }
}
