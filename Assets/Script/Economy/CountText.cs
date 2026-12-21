using System.Globalization;

namespace TreadShred.Economy
{
    public static class CountText
    {
        public static string Format(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
    }
}
