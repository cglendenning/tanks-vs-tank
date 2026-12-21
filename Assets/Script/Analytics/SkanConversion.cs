using System;

namespace TreadShred.Analytics
{
    public static class SkanConversion
    {
        public const int MaxFineValue = 63;
        public const string Low = "low";
        public const string Medium = "medium";
        public const string High = "high";

        public const int HighFromUsdCents = 999;

        public static int FineValue(int totalUsdCents)
        {
            if (totalUsdCents <= 0)
                return 0;
            return Math.Min(MaxFineValue, (totalUsdCents + 99) / 100);
        }

        public static string CoarseValue(int totalUsdCents)
        {
            if (totalUsdCents <= 0)
                return Low;
            return totalUsdCents < HighFromUsdCents ? Medium : High;
        }
    }
}
