using System.Collections.Generic;

namespace TreadShred.Progression
{
    public static class CommandCopy
    {
        public static readonly IReadOnlyDictionary<string, string> LegacyLabels = new Dictionary<string, string>
        {
            { "ARMORED COMBAT // LIVE FIRE RANGE", "ARMORED COMBAT" },
            { "MISSION SELECT // OPERATIONS", "MISSION SELECT" },
            { "SELECT AN OPERATION // 01—25", "SELECT A MISSION" },
            { "TOTAL SCORE // CONFIRMED KILLS // RANK", "SCORE, KILLS AND RANK" },
            { "PAUSED // HOLD", "PAUSED" }
        };

        public static string Replace(string text)
        {
            if (text == null)
                return null;
            if (LegacyLabels.TryGetValue(text, out var replacement))
                return replacement;
            return text.Replace(" // ", ": ").Replace(" //", ":");
        }
    }
}
