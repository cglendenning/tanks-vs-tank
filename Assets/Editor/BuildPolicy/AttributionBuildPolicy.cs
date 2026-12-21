using System;
using System.Text.RegularExpressions;

namespace TreadShred.BuildPolicy
{
    public static class AttributionBuildPolicy
    {
        public const string SkanReportEndpointKey = "NSAdvertisingAttributionReportEndpoint";
        public const string SkanReportEndpoint = "https://tenjin-skan.com";

        public const string TenjinKeyMetaData = "com.tgts.treadshred.TENJIN_SDK_KEY";

        public const string TenjinKeyVariable = "TREAD_SHRED_TENJIN_SDK_KEY";

        public const string AndroidReleaseVariable = "TREAD_SHRED_ANDROID_RELEASE";

        private static readonly Regex KeyFormat = new Regex("^[A-Za-z0-9_-]+$");

        public static string MissingKeyStopsBuild(string sdkKey, bool release) =>
            release && string.IsNullOrWhiteSpace(sdkKey)
                ? TenjinKeyVariable + " is not set: a release would credit no Android install to its channel or to organic"
                : null;

        public static string WithTenjinSdkKey(string manifest, string sdkKey)
        {
            var key = (sdkKey ?? string.Empty).Trim();
            if (!KeyFormat.IsMatch(key))
                throw new ArgumentException(TenjinKeyVariable + " must be letters, digits, '-' or '_'");
            if (manifest.Contains(TenjinKeyMetaData))
                throw new ArgumentException("the manifest already carries a Tenjin SDK key");
            var end = manifest.LastIndexOf("</application>", StringComparison.Ordinal);
            if (end < 0)
                throw new ArgumentException("the manifest has no application element");
            return manifest.Insert(end, "<meta-data android:name=\"" + TenjinKeyMetaData + "\" android:value=\"" + key + "\" />\n");
        }
    }
}
