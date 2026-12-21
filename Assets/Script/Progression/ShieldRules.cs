using System;

namespace TreadShred.Progression
{
    public static class ShieldRules
    {
        public const float DimAlpha = 0.15f;

        public static int Lit(int armorLeft, int shields) => Math.Max(0, Math.Min(armorLeft, shields));

        public static bool IsLit(int place, int armorLeft, int shields) => place >= shields - Lit(armorLeft, shields);
    }
}
