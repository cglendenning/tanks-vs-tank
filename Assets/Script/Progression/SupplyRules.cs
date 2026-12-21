using System;

namespace TreadShred.Progression
{
    public enum SupplyTrack
    {
        Armor,
        Firepower,
        Speed,
        Overdrive,
        ArcShot,
        TripleShot,
        Seeker
    }

    public static class SupplyRules
    {
        public const int TrackCount = 7;
        public const int UnitGems = 100;
        public const int MissionsPerUse = 5;
        public const int ArmorHitsPerUnit = 2;
        public const float DamagePerUnit = 0.2f;
        public const float SpeedPerUnit = 0.1f;

        public static SupplyTrack ForWeapon(Weapon weapon)
        {
            if (weapon == Weapon.Cannon)
                throw new ArgumentException("The cannon is never supply.", nameof(weapon));
            return SupplyTrack.ArcShot + ((int)weapon - (int)Weapon.ArcShot);
        }

        public static int Total(int[] units)
        {
            var total = 0;
            foreach (var count in units)
                total += Math.Max(0, count);
            return total;
        }

        public static void MissionWon(int[] units, int[] wins)
        {
            for (var track = 0; track < units.Length; track++)
            {
                if (units[track] <= 0)
                {
                    wins[track] = 0;
                    continue;
                }
                if (++wins[track] < MissionsPerUse)
                    continue;
                wins[track] = 0;
                units[track]--;
            }
        }

        public static int MissionsLeft(int[] units, int[] wins, SupplyTrack track) =>
            units[(int)track] <= 0 ? 0 : units[(int)track] * MissionsPerUse - wins[(int)track];
    }
}
