using System;
using System.Collections.Generic;
using System.Globalization;
using TreadShred.Economy;

namespace TreadShred.Progression
{
    public readonly struct WarChestItem
    {
        public WarChestItem(SupplyTrack track, int units)
        {
            Track = track;
            Units = units;
        }

        public SupplyTrack Track { get; }
        public int Units { get; }
    }

    public static class WarChest
    {
        public const string Title = "WAR CHEST";
        public const string Subtitle = "ALL OF THIS, ALL AT ONCE";

        public const float RevealSeconds = 0.45f;

        public const float TestDriveSeconds = 30f;
        public const string TestDriveButton = "TEST DRIVE IT FREE";
        public const string TestDriveNote = "ALL WAR CHEST GEAR ON";
        public const string AfterDriveSubtitle = "THAT WAS THE WAR CHEST. KEEP ALL OF IT";

        public static string StoreButton(string price) => Title + (string.IsNullOrEmpty(price) ? string.Empty : ": " + price);

        public const string FreeButton = "FREE WAR CHEST";
        public const string ArmedLabel = "ARMED: NEXT MISSION";
        public const string FreeNote = "FREE WAR CHEST: ALL GEAR ON";

        public const int ArrivalMinScreens = 2;
        public const int ArrivalMaxScreens = 4;

        public static string TestDriveClock(float secondsLeft)
        {
            var seconds = Math.Max(0, (int)Math.Ceiling(secondsLeft));
            return "TEST DRIVE " + seconds / 60 + ":" + (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        public static readonly SupplyStack Stack = new SupplyStack(Title, GemCatalog.WarChest, "war_chest", TestDriveNote,
            AfterDriveSubtitle, new[]
            {
                new WarChestItem(SupplyTrack.Armor, 3),
                new WarChestItem(SupplyTrack.Firepower, 2),
                new WarChestItem(SupplyTrack.Speed, 2),
                new WarChestItem(SupplyTrack.Overdrive, 2),
                new WarChestItem(SupplyTrack.ArcShot, 2),
                new WarChestItem(SupplyTrack.TripleShot, 2),
                new WarChestItem(SupplyTrack.Seeker, 2)
            });

        public static IReadOnlyList<WarChestItem> Items => Stack.Items;

        public static int Units => Stack.Units;

        public static int WeaponBits => Stack.WeaponBits;

        public static string WeaponsNote => Stack.WeaponsNote;

        public static bool IsWeapon(SupplyTrack track) => SupplyStack.IsWeapon(track);

        public static Weapon WeaponOf(SupplyTrack track) => SupplyStack.WeaponOf(track);

        public static string Line(WarChestItem item) => SupplyStack.Line(item);

        public static string Value(WarChestItem item, string unitPrice) => SupplyStack.Value(item, unitPrice);

        public static string TotalValue(string unitPrice) => Stack.TotalValue(unitPrice);

        public static string YoursFor(string price) => SupplyStack.YoursFor(price);

        public static string BuyButton(string price) => Stack.BuyButton(price);

        public static bool OpensAfterLoss(bool askFree, bool offeredThisSession, bool onSale, bool alreadyOpen) =>
            !askFree && !offeredThisSession && onSale && !alreadyOpen;

        public static bool ShowsOnResultScreen(bool askFree, bool onSale, bool seen, bool freeArrived = false) =>
            !askFree && onSale && seen && !freeArrived;

        public static bool HasRunOut(IReadOnlyList<int> supply)
        {
            foreach (var item in Items)
            {
                if (supply[(int)item.Track] > 0)
                    return false;
            }
            return true;
        }
    }
}
