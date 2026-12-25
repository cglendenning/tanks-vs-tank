using System.Collections.Generic;
using TreadShred.Analytics;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.UI;

public sealed class TreadShredUpgradePanel : MonoBehaviour
{
    private static readonly UpgradeTrack[] Tracks = { UpgradeTrack.Armor, UpgradeTrack.Firepower, UpgradeTrack.Speed };
    private static readonly float[] RowY = { 230f, 95f, -40f, -175f };

    private Font font;
    private Text coinsText;
    private Text gemsText;
    private Text statusText;
    private readonly Dictionary<UpgradeTrack, Text> levelTexts = new Dictionary<UpgradeTrack, Text>();
    private readonly Dictionary<UpgradeTrack, Text> effectTexts = new Dictionary<UpgradeTrack, Text>();
    private readonly Dictionary<UpgradeTrack, Button> buttons = new Dictionary<UpgradeTrack, Button>();
    private readonly Dictionary<UpgradeTrack, Text> buttonLabels = new Dictionary<UpgradeTrack, Text>();
    private UpgradePurchase shop;
    private Button undoButton;
    private Button starterPackButton;
    private Button warChestButton;
    private Text overdriveState;
    private Button overdriveButton;

    public static TreadShredUpgradePanel Show(Font font)
    {
        var root = TreadShredUi.CreateOverlay("TreadShredUpgrades", 100);
        var panel = root.gameObject.AddComponent<TreadShredUpgradePanel>();
        panel.font = font;
        panel.Build(root);
        return panel;
    }

    private static PlayerProgression Progression => TreadShredProgress.Ensure().Progression;

    private void Build(RectTransform root)
    {
        var backdrop = TreadShredUi.CreateBackdrop(root, 0.95f);

        TreadShredUi.CreateText("UPGRADES", backdrop, new Vector2(0f, 420f), new Vector2(900f, 90f), 72, font)
            .color = TreadShredUi.TitleColor;
        var armory = TreadShredUi.CreateButton("ARMORY", backdrop, new Vector2(-575f, 420f),
            new Vector2(230f, 70f), 26, font, () => TreadShredArmoryPanel.Show(font));
        TreadShredUi.StylePrimary(armory);
        TreadShredUi.ShrinkToFit(armory.GetComponentInChildren<Text>(), 18);
        var note = TreadShredUi.CreateButton(ProgressionLabels.CurrencyNoteTitle, backdrop, new Vector2(575f, 420f),
            new Vector2(230f, 70f), 24, font,
            () => TreadShredNotePanel.Show(ProgressionLabels.CurrencyNoteTitle, ProgressionLabels.CurrencyNote(), font));
        TreadShredUi.ShrinkToFit(note.GetComponentInChildren<Text>(), 16);
        coinsText = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(-260f, 330f), new Vector2(560f, 40f), 30, font);
        gemsText = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(260f, 330f), new Vector2(560f, 40f), 30, font);
        gemsText.color = coinsText.color = TreadShredUi.DetailColor;

        for (var i = 0; i < Tracks.Length; i++)
        {
            var track = Tracks[i];
            TreadShredSalesClip.Create(backdrop, new Vector2(-595f, RowY[i]), new Vector2(190f, 107f),
                SalesPitches.ForTrack(track), font, () => OpenSalesScreen(track));
            var name = TreadShredUi.CreateText(ProgressionLabels.Track(track), backdrop, new Vector2(-335f, RowY[i] + 20f),
                new Vector2(300f, 60f), 42, font);
            name.alignment = TextAnchor.MiddleLeft;
            levelTexts[track] = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(-335f, RowY[i] - 34f),
                new Vector2(300f, 36f), 24, font);
            levelTexts[track].alignment = TextAnchor.MiddleLeft;
            levelTexts[track].color = TreadShredUi.DetailColor;
            effectTexts[track] = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(25f, RowY[i]),
                new Vector2(400f, 60f), 26, font);
            TreadShredUi.ShrinkToFit(effectTexts[track], 18);
            buttons[track] = TreadShredUi.CreateButton(string.Empty, backdrop, new Vector2(465f, RowY[i]),
                new Vector2(450f, 100f), 26, font, () => Upgrade(track));
            var buttonLabel = buttons[track].GetComponentInChildren<Text>();
            buttonLabels[track] = buttonLabel;
            TreadShredUi.ShrinkToFit(buttonLabel, 18);
        }

        var overdriveY = RowY[Tracks.Length];
        TreadShredSalesClip.Create(backdrop, new Vector2(-595f, overdriveY), new Vector2(190f, 107f),
            SalesPitches.ForOffer(GemOffer.Overdrive), font, OpenOverdriveSalesScreen);
        var overdriveName = TreadShredUi.CreateText("OVERDRIVE", backdrop, new Vector2(-335f, overdriveY + 20f),
            new Vector2(300f, 60f), 42, font);
        overdriveName.alignment = TextAnchor.MiddleLeft;
        overdriveState = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(-335f, overdriveY - 34f),
            new Vector2(300f, 36f), 24, font);
        overdriveState.alignment = TextAnchor.MiddleLeft;
        overdriveState.color = TreadShredUi.DetailColor;
        TreadShredUi.CreateText(OfferLabels.OverdriveShots, backdrop, new Vector2(25f, overdriveY), new Vector2(400f, 60f), 26,
            font);
        overdriveButton = TreadShredUi.CreateButton(string.Empty, backdrop, new Vector2(465f, overdriveY),
            new Vector2(450f, 100f), 26, font, ActivateOverdrive);
        TreadShredUi.ShrinkToFit(overdriveButton.GetComponentInChildren<Text>(), 18);

        statusText = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(0f, -262f), new Vector2(1200f, 36f), 26, font);
        statusText.color = TreadShredUi.DetailColor;
        TreadShredUi.CreateButton("DONE", backdrop, new Vector2(0f, -390f), new Vector2(440f, 120f), 52, font,
            () => Destroy(gameObject));
        undoButton = TreadShredUi.CreateButton(ProgressionLabels.Undo, backdrop, new Vector2(-470f, -390f),
            new Vector2(300f, 100f), 30, font, Undo);
        TreadShredUi.ShrinkToFit(undoButton.GetComponentInChildren<Text>(), 18);
        starterPackButton = TreadShredUi.CreateButton(string.Empty, backdrop,
            new Vector2(470f, -390f), new Vector2(330f, 100f), 26, font, () => TreadShredStarterOffer.OpenFromUpgrades(font));
        TreadShredUi.StylePrimary(starterPackButton);
        TreadShredUi.ShrinkToFit(starterPackButton.GetComponentInChildren<Text>(), 16);
        warChestButton = TreadShredUi.CreateButton(WarChest.StoreButton(TreadShredStore.Ensure().PriceFor(GemCatalog.WarChest)), backdrop,
            new Vector2(470f, -390f), new Vector2(330f, 100f), 30, font, () => TreadShredWarChestOffer.ShowToBuy(font));
        TreadShredUi.StylePrimary(warChestButton);
        TreadShredUi.ShrinkToFit(warChestButton.GetComponentInChildren<Text>(), 18);

        var store = TreadShredStore.Ensure();
        shop = new UpgradePurchase(Progression, store.Wallet, store.Purchases, OnUpgraded, ShowStatus);
        Progression.Changed += Refresh;
        store.Wallet.BalanceChanged += OnBalanceChanged;
        Refresh();
    }

    internal void Upgrade(UpgradeTrack track) => Checkout(shop, track, font, () => statusText.text = string.Empty);

    internal static void Checkout(UpgradePurchase shop, UpgradeTrack track, Font font, System.Action beforeBuy)
    {
        var quote = Progression.Quote(track);
        var balance = TreadShredStore.Ensure().Wallet.Balance;
        if (UpgradePurchase.Checkout(quote, balance) != UpgradeCheckout.ConfirmGems)
        {
            beforeBuy();
            shop.Buy(track);
            return;
        }
        var confirmation = ProgressionLabels.UpgradeConfirmation(track, Progression.NextLevel(track), quote, balance);
        TreadShredConfirmDialog.Show(confirmation, font, () =>
        {
            beforeBuy();
            shop.Buy(track);
        });
    }

    private void ActivateOverdrive() => TreadShredOverdrive.Activate(font, "overdrive_upgrades", () =>
    {
        statusText.text = OfferLabels.OverdriveArmed;
        Refresh();
    }, ShowStatus);

    private void OpenOverdriveSalesScreen()
    {
        TreadShredSalesScreen.Show(SalesPitches.ForOffer(GemOffer.Overdrive), font, TreadShredOverdrive.ButtonLabel(),
            OfferLabels.Owned(TreadShredStore.Ensure().Wallet.Balance),
            !TreadShredStore.Ensure().PurchaseInProgress, ActivateOverdrive);
    }

    private string ButtonLabel(UpgradeTrack track, bool maxed) => PricedLabel(track, maxed);

    internal static string PreviewLine(UpgradeTrack track) => Progression.BuysSupply(track)
        ? ProgressionLabels.SupplyPreview(track, Progression.Level(track), Progression.Supply((SupplyTrack)(int)track))
        : ProgressionLabels.Preview(track, Progression.Level(track));

    internal static string PricedLabel(UpgradeTrack track, bool maxed)
    {
        var store = TreadShredStore.Ensure();
        return ProgressionLabels.UpgradeButton(Progression.Quote(track), maxed, store.Wallet.Balance, store.PriceFor);
    }

    private void Undo()
    {
        var receipt = shop.LastUpgrade;
        if (receipt.HasValue && shop.Undo())
            statusText.text = ProgressionLabels.Undone(receipt.Value);
        Refresh();
    }

    private void OpenSalesScreen(UpgradeTrack track)
    {
        TreadShredSalesScreen.Show(SalesPitches.ForTrack(track), font,
            ButtonLabel(track, false), PreviewLine(track),
            !TreadShredStore.Ensure().PurchaseInProgress, () => Upgrade(track));
    }

    private void OnUpgraded(UpgradeTrack track, UpgradeQuote quote)
    {
        statusText.text = Progression.BuysSupply(track)
            ? ProgressionLabels.Track(track) + " " + ProgressionLabels.SupplyUnit(track) + " ADDED"
            : ProgressionLabels.Track(track) + " UPGRADED TO LEVEL " + Progression.Level(track);
        Refresh();
    }

    internal static void LogPurchase(UpgradeReceipt receipt)
    {
        var quote = receipt.Quote;
        TreadShredAnalytics.Log(GameEvents.UpgradePurchased(receipt.Track.ToString().ToLowerInvariant(), receipt.Level,
            quote.CostCoins - quote.CoinShortfall, receipt.GemsSpent));
    }

    private void ShowStatus(string status)
    {
        statusText.text = status;
        Refresh();
    }

    private void Refresh()
    {
        var store = TreadShredStore.Ensure();
        var interactable = !store.PurchaseInProgress;
        coinsText.text = ProgressionLabels.Coins(Progression.Coins);
        gemsText.text = OfferLabels.Owned(store.Wallet.Balance);
        foreach (var track in Tracks)
        {
            var supply = Progression.Supply((SupplyTrack)(int)track);
            levelTexts[track].text = supply > 0 || ProgressionRules.GemOnly(track)
                ? ProgressionLabels.SupplyLine(supply, Progression.SupplyMissionsLeft((SupplyTrack)(int)track))
                : "LEVEL " + Progression.Level(track) + " / " + ProgressionRules.LevelsPerTrack;
            effectTexts[track].text = PreviewLine(track);
            buttonLabels[track].text = ButtonLabel(track, false);
            buttons[track].interactable = interactable;
        }
        undoButton.gameObject.SetActive(shop != null && shop.CanUndo);
        TreadShredStarterOffer.UpdateArmoryButton(starterPackButton);
        warChestButton.gameObject.SetActive(TreadShredStore.Ensure().WarChestOnSale);
        var overdrive = Progression.Supply(SupplyTrack.Overdrive);
        overdriveState.text = overdrive > 0
            ? ProgressionLabels.SupplyLine(overdrive, Progression.SupplyMissionsLeft(SupplyTrack.Overdrive))
            : OfferLabels.ForNextMission;
        TreadShredUi.SetLabel(overdriveButton, TreadShredOverdrive.ButtonLabel());
        overdriveButton.interactable = interactable;
    }

    private void OnBalanceChanged(int balance)
    {
        Refresh();
    }

    private void Start() => TreadShredBack.Opened(this, () => Destroy(gameObject));

    private void OnDestroy()
    {
        TreadShredBack.Closed(this);
        if (shop != null)
            foreach (var receipt in shop.Kept)
                LogPurchase(receipt);
        shop?.Release();
        if (TreadShredProgress.Instance != null)
            TreadShredProgress.Instance.Progression.Changed -= Refresh;
        if (TreadShredStore.Instance != null)
            TreadShredStore.Instance.Wallet.BalanceChanged -= OnBalanceChanged;
    }
}
