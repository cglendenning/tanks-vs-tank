using System;
using System.Collections.Generic;
using TreadShred.Economy;

namespace TreadShred.Progression
{
    public static class StarterPackPitch
    {
        public const string Limit = OfferLabels.StarterPackLimit;
        public const string TestDriveNote = "ALL STARTER PACK GEAR ON";
        public const string AfterDriveSubtitle = "THAT WAS THE STARTER PACK. KEEP ALL OF IT";

        public const int TestDrives = 2;

        public static bool CanTestDrive(int drivesTaken) => drivesTaken < TestDrives;

        public static bool Opens(bool onSale, bool alreadyOpen) => onSale && !alreadyOpen;

        public static bool OpensByItself(bool shownBefore, bool onSale, bool alreadyOpen) => !shownBefore && Opens(onSale, alreadyOpen);

        public static bool OffersTestDrive(bool overMission, int drivesTaken) => overMission && CanTestDrive(drivesTaken);

        public static readonly SupplyStack Stack = new SupplyStack(OfferLabels.StarterPackTitle, GemCatalog.StarterPack, "starter_pack",
            TestDriveNote, AfterDriveSubtitle, new[]
            {
                new WarChestItem(SupplyTrack.Armor, 2),
                new WarChestItem(SupplyTrack.Firepower, 1),
                new WarChestItem(SupplyTrack.Speed, 1),
                new WarChestItem(SupplyTrack.Overdrive, 1),
                new WarChestItem(SupplyTrack.Seeker, 1)
            });

        public static int ArmorHits => Stack.UnitsOf(SupplyTrack.Armor) * SupplyRules.ArmorHitsPerUnit;

        public static string Headline(int armorHits)
        {
            var total = armorHits + ArmorHits;
            if (total >= 3 * armorHits)
                return "TRIPLE YOUR ARMOR";
            if (total >= 2 * armorHits)
                return "DOUBLE YOUR ARMOR";
            return "+" + ArmorHits + " ARMOR HITS";
        }

        public static string ReviveHeadline(int armorHits) => "REVIVE FREE + " + Headline(armorHits);

        public static string ReviveAlternative
        {
            get
            {
                var names = new List<string>();
                foreach (var item in Stack.Items)
                {
                    if (item.Track != SupplyTrack.Armor)
                        names.Add(SupplyStack.Name(item.Track));
                }
                return "PLUS " + SupplyStack.Joined(names);
            }
        }

        public static string ReviveButton(string price) => "REVIVE + STARTER PACK" + (string.IsNullOrEmpty(price) ? string.Empty : ": " + price);

        public static string CalloutLabel(TimeSpan left) => OfferLabels.StarterPackTitle + "\n" + OfferLabels.StarterPackCountdown(left);

        public static float Urgency(TimeSpan left) =>
            1f - Math.Min(1f, Math.Max(0f, (float)(left.TotalSeconds / GemCatalog.StarterPackWindow.TotalSeconds)));

        public static float PulseRate(TimeSpan left) => 0.5f + 2.5f * Urgency(left);

        public static float PulseStrength(TimeSpan left) => 0.2f + 0.8f * Urgency(left);

        public static string StoreButton(int armorHits, string price) =>
            "STARTER PACK: " + Headline(armorHits).Replace(" YOUR", string.Empty) + " + MORE" +
            (string.IsNullOrEmpty(price) ? string.Empty : ": " + price);
    }
}
