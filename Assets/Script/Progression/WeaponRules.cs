using System;

namespace TreadShred.Progression
{
    public enum Weapon
    {
        Cannon,
        ArcShot,
        TripleShot,
        Seeker
    }

    public static class WeaponRules
    {
        public const string SwitchHint = "(TAP TO CHANGE)";

        public static string Name(Weapon weapon)
        {
            switch (weapon)
            {
                case Weapon.Cannon:
                    return "CANNON";
                case Weapon.ArcShot:
                    return "ARC SHOT";
                case Weapon.TripleShot:
                    return "TRIPLE SHOT";
                case Weapon.Seeker:
                    return "SEEKER";
                default:
                    throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "Unknown weapon.");
            }
        }

        public static bool CanSwitch(Weapon missionWeapon) => missionWeapon != Weapon.Cannon;

        public static Weapon Switch(Weapon missionWeapon, Weapon inHand) =>
            !CanSwitch(missionWeapon) ? Weapon.Cannon : inHand == Weapon.Cannon ? missionWeapon : Weapon.Cannon;
    }
}
