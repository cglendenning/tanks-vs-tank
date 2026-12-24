using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace TreadShred.Progression.Tests
{
    public sealed class EthicalFunnelTests
    {
        private static string Script(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "Script", relative));

        [Test(Description = "D-052-AC-01: bundle reveals allow immediate NOT NOW and Back dismissal with a calm non-accelerating callout")]
        public void EthicalGuardrailsPreventDarkPatterns()
        {
            Assert.IsTrue(OfferPacingRules.CanDismissImmediately);
            Assert.AreEqual(StarterPackPitch.PulseRate(TimeSpan.FromMinutes(15)), StarterPackPitch.PulseRate(TimeSpan.Zero), 1e-5f);
            Assert.AreEqual(StarterPackPitch.PulseStrength(TimeSpan.FromMinutes(15)), StarterPackPitch.PulseStrength(TimeSpan.Zero), 1e-5f);

            var stackOffer = Script("Game/TreadShredWarChestOffer.cs");
            StringAssert.Contains("notNow.SetActive(OfferPacingRules.CanDismissImmediately);", stackOffer);
            StringAssert.Contains("TreadShredBack.Opened(this, Close);", stackOffer);
        }

        [Test(Description = "D-052-AC-03: proactive offers are capped to one per session and NEXT MISSION never interrupts consecutive wins")]
        public void SessionOfferPacingAndNextMissionStride()
        {
            Assert.IsTrue(OfferPacingRules.AllowsProactiveOffer(askFree: false, proactiveShownThisSession: false));
            Assert.IsFalse(OfferPacingRules.AllowsProactiveOffer(askFree: false, proactiveShownThisSession: true));
            Assert.IsFalse(OfferPacingRules.AllowsProactiveOffer(askFree: true, proactiveShownThisSession: false));

            Assert.IsFalse(OfferPacingRules.AllowsNextMissionOffer(false, false, 1, false));
            Assert.IsFalse(OfferPacingRules.AllowsNextMissionOffer(false, false, 2, false));
            Assert.IsTrue(OfferPacingRules.AllowsNextMissionOffer(false, false, 3, false));
            Assert.IsFalse(OfferPacingRules.AllowsNextMissionOffer(false, false, 3, true));
            Assert.IsFalse(OfferPacingRules.AllowsNextMissionOffer(false, true, 3, false));
        }

        [Test(Description = "D-052-AC-04: the unified Upgrades Armory panel surfaces Starter Pack while on sale alongside War Chest, upgrades, and Overdrive")]
        public void UnifiedArmorySurfacesEligibleBundles()
        {
            var upgrades = Script("Game/TreadShredUpgradePanel.cs");
            StringAssert.Contains("TreadShredStarterOffer.OpenFromUpgrades(font)", upgrades);
            StringAssert.Contains("TreadShredStarterOffer.UpdateArmoryButton(starterPackButton);", upgrades);
            StringAssert.Contains("warChestButton.gameObject.SetActive(TreadShredStore.Ensure().WarChestOnSale);", upgrades);
        }

        [Test(Description = "D-052-AC-02: first-purchase ladder preserves ask-free onboarding, Starter Pack test drive, contextual revive/redeploy, and post-starter War Chest")]
        public void FourStageFirstPurchaseLadderIsIntact()
        {
            Assert.IsTrue(StarterPackPitch.OffersTestDrive(overMission: true, drivesTaken: 0));
            StringAssert.Contains("AskFreeStart.InProgress(", Script("Game/TreadShredAskFreeStart.cs"));
            StringAssert.Contains("TreadShredRevivePanel.TryOffer(this)", Script("Player/PlayerMoverment.cs"));
            StringAssert.Contains("WarChest.OpensAfterLoss", Script("Game/TreadShredWarChestOffer.cs"));
        }

        [Test(Description = "D-052-AC-05: funnel offers and purchases log offer_shown, offer_accepted, and gem_pack_purchased for LTV and retention tracking")]
        public void FunnelStagesLogConversionTelemetry()
        {
            StringAssert.Contains("GameEvents.OfferShown(\"starter_pack\"", Script("Game/TreadShredStarterOffer.cs"));
            StringAssert.Contains("GameEvents.OfferShown(\"war_chest\"", Script("Game/TreadShredWarChestOffer.cs"));
            StringAssert.Contains("GameEvents.OfferShown(overdrive ? \"overdrive_next_mission\" : \"upgrade_next_mission\"", Script("Game/TreadShredNextMissionOffer.cs"));
            StringAssert.Contains("GameEvents.GemPackPurchased(", Script("Store/TreadShredStore.cs"));
        }
    }
}
