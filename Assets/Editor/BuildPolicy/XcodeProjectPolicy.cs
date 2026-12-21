using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TreadShred.BuildPolicy
{
    public static class XcodeProjectPolicy
    {
        public const string AnalyticsProduct = "FirebaseAnalyticsCore";

        private static readonly Regex FullAnalyticsProduct = new Regex(@"productName = FirebaseAnalytics;");

        private static readonly string[] Forbidden =
        {
            "productName = FirebaseAnalytics;",
            "FirebaseAnalyticsIdentitySupport",
            "GoogleAppMeasurementIdentitySupport",
            "AdSupport.framework",
            "AppTrackingTransparency.framework",
        };

        public static string UseAnalyticsWithoutAdvertisingId(string pbxproj)
        {
            return FullAnalyticsProduct.Replace(pbxproj, "productName = " + AnalyticsProduct + ";");
        }

        public static IReadOnlyList<string> AdvertisingIdViolations(string pbxproj, string infoPlist)
        {
            var found = new List<string>();
            foreach (var marker in Forbidden)
            {
                if (pbxproj.Contains(marker))
                    found.Add(marker);
            }
            if (infoPlist.Contains("NSUserTrackingUsageDescription"))
                found.Add("NSUserTrackingUsageDescription");
            return found;
        }
    }
}
