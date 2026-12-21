using System;
using System.Collections.Generic;
using System.Globalization;
using TreadShred.Economy;

namespace TreadShred.Progression
{
    public sealed class SupplyStack
    {
        public SupplyStack(string title, GemPack pack, string offer, string testDriveNote, string afterDriveSubtitle,
            IReadOnlyList<WarChestItem> items)
        {
            Title = title;
            Pack = pack;
            Offer = offer;
            TestDriveNote = testDriveNote;
            AfterDriveSubtitle = afterDriveSubtitle;
            Items = items;
        }

        public string Title { get; }
        public GemPack Pack { get; }

        public string Offer { get; }

        public string TestDriveNote { get; }
        public string AfterDriveSubtitle { get; }
        public IReadOnlyList<WarChestItem> Items { get; }

        public int Units
        {
            get
            {
                var units = 0;
                foreach (var item in Items)
                    units += item.Units;
                return units;
            }
        }

        public int WeaponBits
        {
            get
            {
                var bits = 0;
                foreach (var item in Items)
                {
                    if (IsWeapon(item.Track))
                        bits |= WeaponRental.Bit(WeaponOf(item.Track));
                }
                return bits;
            }
        }

        public int UnitsOf(SupplyTrack track)
        {
            var units = 0;
            foreach (var item in Items)
            {
                if (item.Track == track)
                    units += item.Units;
            }
            return units;
        }

        public string WeaponsNote
        {
            get
            {
                var names = new List<string>();
                foreach (var item in Items)
                {
                    if (IsWeapon(item.Track))
                        names.Add(Name(item.Track));
                }
                return Joined(names) + (names.Count == 1 ? " UNLOCKS NOW" : " UNLOCK NOW");
            }
        }

        public static bool IsWeapon(SupplyTrack track) => track >= SupplyTrack.ArcShot;

        public static Weapon WeaponOf(SupplyTrack track) => Weapon.ArcShot + ((int)track - (int)SupplyTrack.ArcShot);

        public static string Name(SupplyTrack track)
        {
            switch (track)
            {
                case SupplyTrack.Armor:
                    return "ARMOR";
                case SupplyTrack.Firepower:
                    return "FIREPOWER";
                case SupplyTrack.Speed:
                    return "SPEED";
                case SupplyTrack.Overdrive:
                    return "OVERDRIVE";
                default:
                    return WeaponRules.Name(WeaponOf(track));
            }
        }

        public static string Joined(IReadOnlyList<string> names)
        {
            if (names.Count < 2)
                return names.Count == 0 ? string.Empty : names[0];
            var head = new string[names.Count - 1];
            for (var index = 0; index < head.Length; index++)
                head[index] = names[index];
            return string.Join(", ", head) + " AND " + names[names.Count - 1];
        }

        public static string Line(WarChestItem item)
        {
            switch (item.Track)
            {
                case SupplyTrack.Armor:
                    return "+" + item.Units * SupplyRules.ArmorHitsPerUnit + " ARMOR HITS";
                case SupplyTrack.Firepower:
                    return "+" + Percent(item.Units * SupplyRules.DamagePerUnit) + "% FIREPOWER";
                case SupplyTrack.Speed:
                    return "+" + Percent(item.Units * SupplyRules.SpeedPerUnit) + "% SPEED";
                case SupplyTrack.Overdrive:
                    return "OVERDRIVE: " + item.Units * SupplyRules.MissionsPerUse + "+ MISSIONS";
                default:
                    return WeaponRules.Name(WeaponOf(item.Track)) + ": " + item.Units * SupplyRules.MissionsPerUse + "+ MISSIONS";
            }
        }

        public static string Value(WarChestItem item, string unitPrice) =>
            OfferLabels.TryDollars(unitPrice, out var unit) ? Dollars(unit * item.Units) : string.Empty;

        public string TotalValue(string unitPrice)
        {
            if (OfferLabels.TryDollars(unitPrice, out var unit))
                return "TOTAL VALUE " + Dollars(unit * Units);
            return Units * GemCatalog.Packs[0].UsdCents / Pack.UsdCents + "X THE GEAR FOR THE PRICE";
        }

        public static string YoursFor(string price) => string.IsNullOrEmpty(price) ? "YOURS NOW" : "YOURS FOR " + price;

        public string BuyButton(string price) => "GET THE " + Title + (string.IsNullOrEmpty(price) ? string.Empty : ": " + price);

        private static string Percent(float share) => Math.Round(share * 100f).ToString(CultureInfo.InvariantCulture);

        private static string Dollars(decimal amount) => "$" + amount.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
