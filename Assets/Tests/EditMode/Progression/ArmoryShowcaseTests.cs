using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace TreadShred.Progression.Tests
{
    public sealed class ArmoryShowcaseTests
    {
        private static string Script(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "Script", relative));

        [Test(Description = "D-052-AC-04: unified Armory and Supply showcase displays special weapons, boosts, bundles, and gem packs with clips, durations, and localized prices reachable in one tap from Upgrades and Settings")]
        public void UnifiedArmorySurfacesAllSupplyAndBundles()
        {
            var armory = Script("Game/TreadShredArmoryPanel.cs");
            StringAssert.Contains("ARMORY & SUPPLY", armory);
            StringAssert.Contains("Weapon.ArcShot, Weapon.TripleShot, Weapon.Seeker", armory);
            StringAssert.Contains("SaleItem.ArmoredRedeploy", armory);
            StringAssert.Contains("TreadShredSalesClip.Create(", armory);
            StringAssert.Contains("MISSIONS WON", armory);
            StringAssert.Contains("NEXT MISSION", armory);
            StringAssert.Contains("PERMANENT WALLET BALANCE", armory);
            StringAssert.Contains("store.PriceFor(", armory);
            StringAssert.Contains("TreadShredStarterOffer.OpenFromUpgrades(font)", armory);
            StringAssert.Contains("TreadShredWarChestOffer.ShowToBuy(font)", armory);
            StringAssert.Contains("TreadShredBack.Opened(this, Close);", armory);
            StringAssert.Contains("GameEvents.OfferShown(OfferName", armory);

            var upgrades = Script("Game/TreadShredUpgradePanel.cs");
            StringAssert.Contains("TreadShredArmoryPanel.Show(font)", upgrades);

            var settings = Script("TreadShredSettingsPanel.cs");
            StringAssert.Contains("TreadShredArmoryPanel.Show(font)", settings);
        }
    }
}
