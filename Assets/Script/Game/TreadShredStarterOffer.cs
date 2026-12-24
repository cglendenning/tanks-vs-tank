using TreadShred.Analytics;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;

public sealed class TreadShredStarterOffer : TreadShredStackOffer
{
    private string limit;
    private bool won;
    private int lastCountdownSeconds = int.MinValue;

    public static bool ShowIfOnSale(Font font) => Show(font, false, false, byItself: true);

    public static bool ShowOverResult(Font font, bool won) => Show(font, true, won, byItself: true);

    public static bool OpenFromCallout(Font font, bool won) => Show(font, true, won, byItself: false);

    public static bool OpenFromUpgrades(Font font) => Show(font, false, false, byItself: false);

    public static void UpdateArmoryButton(UnityEngine.UI.Button button)
    {
        var store = TreadShredStore.Ensure();
        var visible = store.StarterPackOnSale;
        button.gameObject.SetActive(visible);
        if (!visible)
            return;
        var price = store.PriceFor(GemCatalog.StarterPack);
        TreadShredUi.SetLabel(button, string.IsNullOrEmpty(price)
            ? OfferLabels.StarterPackTitle
            : OfferLabels.StarterPackTitle + ": " + price);
    }

    private static bool Show(Font font, bool overMission, bool won, bool byItself)
    {
        var store = TreadShredStore.Ensure();
        var alreadyOpen = FindFirstObjectByType<TreadShredStarterOffer>() != null;
        if (byItself && !Application.isBatchMode && !OfferPacingRules.AllowsProactiveOffer(TreadShredAskFreeStart.MissionAskFree, OfferPacingRules.ProactiveShownThisSession))
            return false;
        if (byItself ? !StarterPackPitch.OpensByItself(store.Wallet.StarterPackShown, store.StarterPackOnSale, alreadyOpen)
                     : !StarterPackPitch.Opens(store.StarterPackOnSale, alreadyOpen))
            return false;
        if (byItself && !Application.isBatchMode)
            OfferPacingRules.ProactiveShownThisSession = true;
        store.Wallet.MarkStarterPackShown();
        var root = TreadShredUi.CreateOverlay("TreadShredStarterOffer", 110);
        var offer = root.gameObject.AddComponent<TreadShredStarterOffer>();
        offer.limit = StarterPackPitch.Limit;
        offer.won = won;
        offer.Build(root, font, offer.limit, StarterPackPitch.OffersTestDrive(overMission, store.Wallet.StarterPackTestDrives));
        return true;
    }

    public static void ShowAfterTestDrive(Font font, System.Action closed)
    {
        if (!TreadShredStore.Ensure().StarterPackOnSale)
        {
            closed();
            return;
        }
        var root = TreadShredUi.CreateOverlay("TreadShredStarterOffer", 110);
        var offer = root.gameObject.AddComponent<TreadShredStarterOffer>();
        offer.onClosed = closed;
        offer.limit = StarterPackPitch.AfterDriveSubtitle;
        offer.Build(root, font, offer.limit, false);
    }

    protected override SupplyStack Stack => StarterPackPitch.Stack;

    protected override bool OnSale => TreadShredStore.Ensure().StarterPackOnSale;

    protected override void Shown(TreadShredStore store) =>
        TreadShredAnalytics.Log(GameEvents.OfferShown("starter_pack", store.Wallet.Balance));

    protected override void TestDrive(Font driveFont)
    {
        TreadShredStore.Ensure().Wallet.CountStarterPackTestDrive();
        TreadShredTestDrive.Begin(driveFont, StarterPackPitch.Stack, ShowAfterTestDrive, won ? TreadShredCampaign.Next : (System.Action)null);
    }

    protected override void Tick()
    {
        var seconds = System.Math.Max(0, (int)System.Math.Ceiling(TreadShredStore.Ensure().StarterPackTimeLeft.TotalSeconds));
        if (seconds == lastCountdownSeconds)
            return;
        lastCountdownSeconds = seconds;
        SubtitleText.text = limit + "  |  " + OfferLabels.StarterPackCountdown(TreadShredStore.Ensure().StarterPackTimeLeft);
    }
}
