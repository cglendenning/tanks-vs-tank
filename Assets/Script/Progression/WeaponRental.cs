using System.Collections.Generic;

namespace TreadShred.Progression
{
    public enum DrawerState
    {
        Available,
        Rented,
        Locked
    }

    public readonly struct DrawerEntry
    {
        public DrawerEntry(Weapon weapon, DrawerState state, int missionsLeft)
        {
            Weapon = weapon;
            State = state;
            MissionsLeft = missionsLeft;
        }

        public Weapon Weapon { get; }
        public DrawerState State { get; }
        public int MissionsLeft { get; }
    }

    public static class WeaponRental
    {
        public const int CostGems = 100;
        public const int MissionsWon = 5;
        public const int RepurchaseAdds = 5;
        public const string LockedLabel = "LOCKED";
        public const string Decline = "NOT NOW";

        public static string OfferTitle(Weapon weapon) => WeaponRules.Name(weapon) + " FOR " + MissionsWon + " MISSIONS";

        public static string Left(int missions) => missions + " LEFT";

        public static float BarFill(int missions) => missions <= 0 ? 0f : missions >= MissionsWon ? 1f : (float)missions / MissionsWon;

        public static int Bit(Weapon weapon) => 1 << (int)weapon;

        public static IReadOnlyList<DrawerEntry> Drawer(Weapon native, int usedWeapons, IReadOnlyList<int> rentals)
        {
            var entries = new List<DrawerEntry> { new DrawerEntry(Weapon.Cannon, DrawerState.Available, 0) };
            if (native != Weapon.Cannon)
                entries.Add(new DrawerEntry(native, DrawerState.Available, 0));
            for (var weapon = Weapon.ArcShot; weapon <= Weapon.Seeker; weapon++)
            {
                if (weapon == native || (usedWeapons & Bit(weapon)) == 0)
                    continue;
                var left = rentals[(int)weapon];
                entries.Add(new DrawerEntry(weapon, left > 0 ? DrawerState.Rented : DrawerState.Locked, left));
            }
            return entries;
        }

        public static Weapon Starting(Weapon native, IReadOnlyList<int> rentals)
        {
            if (native != Weapon.Cannon)
                return native;
            for (var weapon = Weapon.Seeker; weapon > Weapon.Cannon; weapon--)
            {
                if (rentals[(int)weapon] > 0)
                    return weapon;
            }
            return Weapon.Cannon;
        }
    }
}
