namespace TreadShred.Analytics
{
    public readonly struct Acquisition
    {
        public Acquisition(string source, string campaign)
        {
            Source = source;
            Campaign = campaign;
        }

        public string Source { get; }
        public string Campaign { get; }
    }

    public static class Attribution
    {
        public const string AppLovin = "applovin";
        public const string AppleAds = "apple_ads";

        public const string AppleAdsEndpoint = "https://api-adservices.apple.com/api/v1/";

        public static Acquisition? FromAppleAds(string answer)
        {
            if (string.IsNullOrWhiteSpace(answer) ||
                !System.Text.RegularExpressions.Regex.IsMatch(answer, "\"attribution\"\\s*:\\s*true\\b"))
                return null;
            var campaign = System.Text.RegularExpressions.Regex.Match(answer, "\"campaignId\"\\s*:\\s*(\\d+)");
            return new Acquisition(AppleAds, campaign.Success ? Fit(campaign.Groups[1].Value) : NoCampaign);
        }
        public const string Organic = "organic";
        public const string NoCampaign = "none";

        public const int MaxPropertyLength = 36;

        public static Acquisition? FromTenjin(string adNetwork, string campaignName, string campaignId)
        {
            var network = (adNetwork ?? string.Empty).Trim().ToLowerInvariant();
            if (network.Length == 0)
                return null;
            if (network == Organic)
                return new Acquisition(Organic, NoCampaign);

            var source = network.Contains("applovin") || network.Contains("axon") ? AppLovin : network;
            var campaign = !string.IsNullOrWhiteSpace(campaignName) ? campaignName.Trim()
                : !string.IsNullOrWhiteSpace(campaignId) ? campaignId.Trim()
                : NoCampaign;
            return new Acquisition(Fit(source), Fit(campaign));
        }

        private static string Fit(string value)
        {
            return value.Length <= MaxPropertyLength ? value : value.Substring(0, MaxPropertyLength);
        }
    }
}
