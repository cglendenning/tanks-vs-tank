using System;
using TreadShred.Analytics;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.UI;

public sealed class TreadShredNextMissionOffer : MonoBehaviour
{
    private Action proceed;
    private Font font;
    private UpgradeTrack? track;
    private UpgradePurchase shop;
    private Text titleText;
    private Text balanceText;
    private Text statusText;
    private Button buyButton;
    private Text buyButtonLabel;
    private Button skipButton;
    private Button undoButton;
    private Button packButton;
    private Text packButtonLabel;
    private Text packLine;
    private GemPack pack;
    private Action<string> showStatus;

    private const float PackLift = 80f;
    private bool upgraded;
    private bool leaving;
    private bool lastInteractable;
    private bool interactableInitialized;
    private bool lastStarterOnSale;
    private bool starterInitialized;
    private int lastBalance = int.MinValue;
    private int lastCoins = int.MinValue;
    private int lastArmorHits = int.MinValue;
    private int lastCountdownSeconds = int.MinValue;
    private string lastPackPrice;
    private string lastBuyPrice;

    private static int victoriesSinceLastOffer;

    public static void ResetPacing()
    {
        victoriesSinceLastOffer = 0;
        OfferPacingRules.ProactiveShownThisSession = false;
    }

    public static void PrepareNextOfferForTest()
    {
        victoriesSinceLastOffer = OfferPacingRules.NextMissionVictoryStride - 1;
        OfferPacingRules.ProactiveShownThisSession = false;
    }

    public static bool ShowBeforeNext(Font font, Action proceed)
    {
        if (TreadShredAskFreeStart.MissionAskFree)
            return false;
        if (FindFirstObjectByType<TreadShredNextMissionOffer>() != null)
            return true;
        if (!Application.isBatchMode)
        {
            victoriesSinceLastOffer++;
            if (!OfferPacingRules.AllowsNextMissionOffer(
                    TreadShredAskFreeStart.MissionAskFree,
                    OfferPacingRules.ProactiveShownThisSession,
                    victoriesSinceLastOffer,
                    TreadShredStore.Ensure().StarterPackOnSale))
                return false;
        }
        UpgradeTrack? track = null;
        if (TreadShredOverdrive.Active)
        {
            track = TreadShredProgress.Ensure().Progression.CheapestNextUpgrade();
            if (track == null)
                return false;
        }

        if (!Application.isBatchMode)
        {
            victoriesSinceLastOffer = 0;
            OfferPacingRules.ProactiveShownThisSession = true;
        }
        var root = TreadShredUi.CreateOverlay("TreadShredNextMissionOffer", 115);
        var offer = root.gameObject.AddComponent<TreadShredNextMissionOffer>();
        offer.font = font;
        offer.proceed = proceed;
        offer.track = track;
        offer.Build(root);
        return true;
    }

    private static PlayerProgression Progression => TreadShredProgress.Ensure().Progression;

    private void Build(RectTransform root)
    {
        var store = TreadShredStore.Ensure();
        pack = GemCatalog.PackAlongside(CoveredByHeldCurrency(), store.StarterPackOnSale);
        var lift = pack != null ? PackLift : 0f;
        var backdrop = TreadShredUi.CreateBackdrop(root, 0.85f);
        var panel = TreadShredUi.CreateRect("NextMissionOfferPanel", backdrop, Vector2.zero, new Vector2(1000f, 640f + 2f * lift),
            typeof(RectTransform), typeof(Image), typeof(Outline));
        TreadShredUi.StylePanel(panel.gameObject);

        var overdrive = track == null;
        var level = overdrive ? 0 : Progression.Level(track.Value);
        titleText = TreadShredUi.CreateText(overdrive ? OfferLabels.ArmOverdrive : "UPGRADE " + ProgressionLabels.Track(track.Value),
            panel, new Vector2(0f, 245f + lift), new Vector2(940f, 80f), 64, font);
        titleText.color = TreadShredUi.TitleColor;
        TreadShredUi.CreateText(overdrive ? OfferLabels.ForNextMission : TreadShredUpgradePanel.PreviewLine(track.Value), panel,
            new Vector2(0f, 180f + lift), new Vector2(940f, 40f), 30, font).color = Color.white;
        var item = overdrive ? SalesPitches.ForOffer(GemOffer.Overdrive) : SalesPitches.ForTrack(track.Value);
        TreadShredSalesClip.Create(panel, new Vector2(-240f, 45f + lift), new Vector2(380f, 214f), item, font,
            () => TreadShredSalesScreen.Show(item, font, buyButtonLabel.text, balanceText.text,
                !TreadShredStore.Ensure().PurchaseInProgress, Buy));
        var supply = !overdrive && Progression.BuysSupply(track.Value);
        TreadShredUi.CreateText(overdrive ? OfferLabels.OverdriveShots
            : supply ? ProgressionLabels.SupplyUnit(track.Value) + " SUPPLY" : "LEVEL " + (level + 1) + " OF " + ProgressionRules.LevelsPerTrack,
            panel, new Vector2(230f, 95f + lift), new Vector2(440f, 36f), 26, font).color = Color.white;
        TreadShredUi.CreateText(overdrive || supply ? OfferLabels.SupplyLasts : "YOURS FOR GOOD", panel, new Vector2(230f, 55f + lift),
            new Vector2(440f, 36f), 24, font).color = TreadShredUi.DetailColor;
        balanceText = TreadShredUi.CreateText(string.Empty, panel, new Vector2(230f, 5f + lift), new Vector2(440f, 34f), 22, font);
        balanceText.color = TreadShredUi.DetailColor;

        buyButton = TreadShredUi.CreateButton(string.Empty, panel, new Vector2(0f, -120f + lift), new Vector2(680f, 110f), 38, font, Buy);
        buyButtonLabel = buyButton.GetComponentInChildren<Text>();
        TreadShredUi.StylePrimary(buyButton);
        if (pack != null)
        {
            packLine = TreadShredUi.CreateText(string.Empty, panel, new Vector2(0f, -115f), new Vector2(940f, 34f), 24, font);
            packLine.color = TreadShredUi.DetailColor;
            packButton = TreadShredUi.CreateButton(string.Empty, panel, new Vector2(0f, -180f), new Vector2(680f, 96f), 34, font,
                BuyPack);
            packButtonLabel = packButton.GetComponentInChildren<Text>();
            TreadShredUi.StyleStandard(buyButton);
            TreadShredUi.StylePrimary(packButton);
        }
        statusText = TreadShredUi.CreateText(string.Empty, panel, new Vector2(0f, -195f - lift), new Vector2(940f, 34f), 24, font);
        statusText.color = TreadShredUi.DetailColor;
        skipButton = TreadShredUi.CreateButton(OfferLabels.NoThanksPlay, panel, new Vector2(0f, -262f - lift), new Vector2(380f, 70f), 26,
            font, Continue);
        undoButton = TreadShredUi.CreateButton(ProgressionLabels.UndoShort, panel, new Vector2(330f, -262f - lift), new Vector2(200f, 70f),
            26, font, Undo);
        undoButton.gameObject.SetActive(false);

        showStatus = status => statusText.text = status;
        if (!overdrive)
            shop = new UpgradePurchase(Progression, store.Wallet, store.Purchases, OnUpgraded, showStatus);
        Refresh(force: true);
        TreadShredAnalytics.Log(GameEvents.OfferShown(overdrive ? "overdrive_next_mission" : "upgrade_next_mission",
            store.Wallet.Balance));
    }

    private bool CoveredByHeldCurrency()
    {
        var store = TreadShredStore.Ensure();
        return track == null
            ? store.PlanFor(GemOffer.Overdrive).CanSpendNow
            : store.PlanFor(Progression.Quote(track.Value).GemsNeeded).CanSpendNow;
    }

    private string CurrentBuyPrice(TreadShredStore store)
    {
        var plan = track == null
            ? store.PlanFor(GemOffer.Overdrive)
            : store.PlanFor(Progression.Quote(track.Value).GemsNeeded);
        return plan.CanSpendNow ? null : store.PriceFor(plan.PackToBuy);
    }

    private void Refresh(bool force = false)
    {
        var store = TreadShredStore.Ensure();
        if (packButton != null)
        {
            var starterOnSale = store.StarterPackOnSale;
            pack = GemCatalog.PackAlongside(true, starterOnSale);
            var starter = GemCatalog.IsStarterPack(pack);
            var packPrice = store.PriceFor(pack);
            var armorHits = starter ? TreadShredProgress.Ensure().ArmorHits : 0;
            var left = starter ? store.StarterPackTimeLeft : TimeSpan.Zero;
            var seconds = starter ? Math.Max(0, (int)Math.Ceiling(left.TotalSeconds)) : -1;
            var packChanged = force || !starterInitialized || starterOnSale != lastStarterOnSale
                || packPrice != lastPackPrice || armorHits != lastArmorHits;
            if (packChanged)
            {
                starterInitialized = true;
                lastStarterOnSale = starterOnSale;
                lastPackPrice = packPrice;
                lastArmorHits = armorHits;
                packButtonLabel.text = starter
                    ? StarterPackPitch.StoreButton(armorHits, packPrice)
                    : OfferLabels.Pack(pack, packPrice);
            }
            if (packChanged || seconds != lastCountdownSeconds)
            {
                lastCountdownSeconds = seconds;
                packLine.text = starter
                    ? StarterPackPitch.Headline(armorHits) + " AND MORE. " + OfferLabels.StarterPackCountdown(left)
                    : OfferLabels.StockUp;
            }
        }
        if (upgraded)
            return;
        var balance = store.Wallet.Balance;
        var coins = Progression.Coins;
        var buyPrice = CurrentBuyPrice(store);
        if (!force && balance == lastBalance && coins == lastCoins && buyPrice == lastBuyPrice)
            return;
        lastBalance = balance;
        lastCoins = coins;
        lastBuyPrice = buyPrice;
        if (track == null)
        {
            buyButtonLabel.text = TreadShredOverdrive.ButtonLabel();
            balanceText.text = OfferLabels.Owned(balance);
        }
        else
        {
            buyButtonLabel.text = TreadShredUpgradePanel.PricedLabel(track.Value, false);
            balanceText.text = ProgressionLabels.Coins(coins) + ", " + CountText.Format(balance) + " GEMS";
        }
    }

    private void Update()
    {
        var interactable = !TreadShredStore.Ensure().PurchaseInProgress;
        if (!interactableInitialized || interactable != lastInteractable)
        {
            interactableInitialized = true;
            lastInteractable = interactable;
            buyButton.interactable = interactable;
            if (packButton != null)
                packButton.interactable = interactable;
        }
        Refresh();
    }

    private void Buy()
    {
        statusText.text = string.Empty;
        if (upgraded)
        {
            Continue();
            return;
        }
        if (track == null)
            TreadShredOverdrive.Activate(font, "overdrive_next_mission", Continue, showStatus);
        else
            TreadShredUpgradePanel.Checkout(shop, track.Value, font, () => statusText.text = string.Empty);
    }

    private void BuyPack()
    {
        statusText.text = string.Empty;
        var bought = pack;
        TreadShredStore.Ensure().BuyPack(bought, () =>
        {
            TreadShredAnalytics.Log(GameEvents.OfferAccepted("pack_next_mission", 0, true));
            if (this != null)
                statusText.text = OfferLabels.GemsAdded(bought);
        }, showStatus);
    }

    private void OnUpgraded(UpgradeTrack bought, UpgradeQuote quote)
    {
        upgraded = true;
        titleText.text = ProgressionLabels.Track(bought) + " UPGRADED";
        statusText.text = ProgressionLabels.Track(bought) + " UPGRADED TO LEVEL " + Progression.Level(bought);
        TreadShredUi.SetLabel(buyButton, "PLAY");
        skipButton.gameObject.SetActive(false);
        undoButton.gameObject.SetActive(true);
    }

    private void Undo()
    {
        var receipt = shop?.LastUpgrade;
        if (!receipt.HasValue || !shop.Undo())
            return;
        upgraded = false;
        titleText.text = "UPGRADE " + ProgressionLabels.Track(track.Value);
        statusText.text = ProgressionLabels.Undone(receipt.Value);
        skipButton.gameObject.SetActive(true);
        undoButton.gameObject.SetActive(false);
        Refresh(force: true);
    }

    private void Continue()
    {
        if (leaving)
            return;
        leaving = true;
        Destroy(gameObject);
        proceed?.Invoke();
    }

    private void Start() => TreadShredBack.Opened(this, () => Destroy(gameObject));

    private void OnDestroy()
    {
        TreadShredBack.Closed(this);
        if (TreadShredStore.Instance != null)
            TreadShredStore.Instance.Release(showStatus);
        if (shop == null)
            return;
        foreach (var receipt in shop.Kept)
            TreadShredUpgradePanel.LogPurchase(receipt);
    }
}
