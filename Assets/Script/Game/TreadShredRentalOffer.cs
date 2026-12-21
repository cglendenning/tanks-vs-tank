using TreadShred.Analytics;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;

public static class TreadShredRentalOffer
{
    public const string OfferName = "weapon_rental";

    public static void Show(PlayerMoverment player, Weapon weapon, Font font)
    {
        var store = TreadShredStore.Ensure();
        var plan = store.PlanFor(WeaponRental.CostGems);
        var price = plan.CanSpendNow ? null : store.PriceFor(plan.PackToBuy);
        Time.timeScale = 0f;
        TreadShredAnalytics.Log(GameEvents.OfferShown(OfferName, store.Wallet.Balance));
        TreadShredSalesScreen.ShowWithDecline(SalesPitches.ForWeapon(weapon), font, OfferLabels.ActionButton("RENT", plan, price),
            OfferLabels.BalanceLine(store.Wallet.Balance, plan), true, () => Rent(player, weapon, !plan.CanSpendNow, font),
            WeaponRental.Decline, Resume);
    }

    private static void Rent(PlayerMoverment player, Weapon weapon, bool packBought, Font font)
    {
        TreadShredStore.Ensure().SpendOrBuy(WeaponRental.CostGems, () =>
        {
            TreadShredProgress.Ensure().Progression.StartRental(weapon);
            TreadShredAnalytics.Log(GameEvents.OfferAccepted(OfferName, WeaponRental.CostGems, packBought));
            if (player != null)
                player.Rent(weapon);
            TreadShredReadyPanel.Show(font);
        }, status =>
        {
            if (!PurchaseMessages.Ends(status))
                return;
            Debug.Log("[Rental] " + weapon + " not rented: " + status);
            Resume();
        });
    }

    private static void Resume()
    {
        if (Count.Replay())
            return;
        Debug.LogWarning("[Rental] no countdown in this scene; play resumes at once");
        Time.timeScale = 1f;
    }
}
