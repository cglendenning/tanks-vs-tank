using System;
using TreadShred.Analytics;
using TreadShred.Economy;
using UnityEngine;

public static class TreadShredOverdrive
{
    public static bool Active => TreadShredBoosts.Current.OverdriveActive;

    public static string ButtonLabel()
    {
        var store = TreadShredStore.Ensure();
        var plan = store.PlanFor(GemOffer.Overdrive);
        return OfferLabels.ActionButton(Active ? "ADD" : "ACTIVATE", plan, plan.CanSpendNow ? null : store.PriceFor(plan.PackToBuy));
    }

    public static void Activate(Font font, string offerName, Action onArmed, Action<string> onStatus)
    {
        var store = TreadShredStore.Ensure();
        void Redeem()
        {
            var packBought = !store.PlanFor(GemOffer.Overdrive).CanSpendNow;
            store.RedeemOffer(GemOffer.Overdrive, () =>
            {
                TreadShredAnalytics.Log(GameEvents.OfferAccepted(offerName, GemCatalog.Cost(GemOffer.Overdrive), packBought));
                TreadShredProgress.Ensure().Progression.AddSupply(TreadShred.Progression.SupplyTrack.Overdrive);
                onArmed();
            }, onStatus);
        }

        if (OfferLabels.NeedsConfirmation(store.PlanFor(GemOffer.Overdrive)))
            TreadShredConfirmDialog.Show(OfferLabels.Confirmation(GemOffer.Overdrive, store.Wallet.Balance), font, Redeem);
        else
            Redeem();
    }
}
