using System;
using System.Collections.Generic;
using TreadShred.Analytics;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.UI;

public sealed class TreadShredArmoryPanel : MonoBehaviour
{
    public const string PanelName = "TreadShredArmory";
    public const string OfferName = "armory_supply";
    private const int SortingOrder = 115;

    private static readonly Weapon[] SpecialWeapons = { Weapon.ArcShot, Weapon.TripleShot, Weapon.Seeker };
    private static readonly float[] RowY = { 170f, 40f, -90f, -220f };

    private Font font;
    private Text coinsText;
    private Text gemsText;
    private Text statusText;
    private Button weaponsTabButton;
    private Button bundlesTabButton;
    private GameObject weaponsGroup;
    private GameObject bundlesGroup;
    private readonly Dictionary<Weapon, Text> weaponStatusTexts = new Dictionary<Weapon, Text>();
    private readonly Dictionary<Weapon, Button> weaponButtons = new Dictionary<Weapon, Button>();
    private Text redeployStatusText;
    private Button redeployButton;
    private GameObject featuredBundleRow;
    private Text featuredTitleText;
    private Text featuredBenefitText;
    private Text featuredDurationText;
    private Button featuredBundleButton;
    private readonly List<Button> gemPackButtons = new List<Button>();
    private Action<string> showStatus;
    private bool showingBundles;

    public static TreadShredArmoryPanel Show(Font font, bool openBundlesTab = false)
    {
        var existing = GameObject.Find(PanelName);
        if (existing != null)
            Destroy(existing);
        var root = TreadShredUi.CreateOverlay(PanelName, SortingOrder);
        var panel = root.gameObject.AddComponent<TreadShredArmoryPanel>();
        panel.font = font;
        panel.showingBundles = openBundlesTab;
        panel.Build(root);
        return panel;
    }

    private static PlayerProgression Progression => TreadShredProgress.Ensure().Progression;

    private void Build(RectTransform root)
    {
        var backdrop = TreadShredUi.CreateBackdrop(root, 1f);
        TreadShredSalesClip.PushModalRoot(transform);

        TreadShredUi.CreateText("ARMORY & SUPPLY", backdrop, new Vector2(0f, 425f), new Vector2(960f, 84f), 64, font)
            .color = TreadShredUi.TitleColor;

        coinsText = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(-340f, 345f), new Vector2(520f, 36f), 26, font);
        gemsText = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(340f, 345f), new Vector2(520f, 36f), 26, font);
        coinsText.color = gemsText.color = TreadShredUi.DetailColor;

        weaponsTabButton = TreadShredUi.CreateButton("WEAPONS & BOOSTS", backdrop, new Vector2(-240f, 275f),
            new Vector2(440f, 64f), 26, font, () => SelectTab(false));
        bundlesTabButton = TreadShredUi.CreateButton("BUNDLES & GEMS", backdrop, new Vector2(240f, 275f),
            new Vector2(440f, 64f), 26, font, () => SelectTab(true));
        TreadShredUi.ShrinkToFit(weaponsTabButton.GetComponentInChildren<Text>(), 18);
        TreadShredUi.ShrinkToFit(bundlesTabButton.GetComponentInChildren<Text>(), 18);

        BuildWeaponsTab(backdrop);
        BuildBundlesTab(backdrop);

        statusText = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(0f, -305f), new Vector2(1200f, 36f), 24, font);
        statusText.color = TreadShredUi.DetailColor;

        TreadShredUi.CreateButton("DONE", backdrop, new Vector2(0f, -395f), new Vector2(420f, 110f), 48, font, Close);

        var store = TreadShredStore.Ensure();
        Progression.Changed += Refresh;
        store.Wallet.BalanceChanged += OnBalanceChanged;
        TreadShredAnalytics.Log(GameEvents.OfferShown(OfferName, store.Wallet.Balance));
        SelectTab(showingBundles);
    }

    private static RectTransform CreateContainer(string name, RectTransform parent)
    {
        var rect = TreadShredUi.CreateRect(name, parent, Vector2.zero, Vector2.zero, typeof(RectTransform));
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        return rect;
    }

    private void BuildWeaponsTab(RectTransform parent)
    {
        var container = CreateContainer("WeaponsTab", parent);
        weaponsGroup = container.gameObject;

        for (var i = 0; i < SpecialWeapons.Length; i++)
        {
            var weapon = SpecialWeapons[i];
            var item = SalesPitches.ForWeapon(weapon);
            var pitch = SalesPitches.For(item);
            var y = RowY[i];

            TreadShredSalesClip.Create(container, new Vector2(-595f, y), new Vector2(180f, 101f),
                item, font, () => OpenWeaponPreview(weapon));

            var title = TreadShredUi.CreateText(WeaponRules.Name(weapon), container, new Vector2(-345f, y + 22f),
                new Vector2(290f, 48f), 36, font);
            title.alignment = TextAnchor.MiddleLeft;
            TreadShredUi.ShrinkToFit(title, 22);

            var stateText = TreadShredUi.CreateText(string.Empty, container, new Vector2(-345f, y - 28f),
                new Vector2(290f, 32f), 21, font);
            stateText.alignment = TextAnchor.MiddleLeft;
            stateText.color = TreadShredUi.DetailColor;
            TreadShredUi.ShrinkToFit(stateText, 15);
            weaponStatusTexts[weapon] = stateText;

            var benefit = TreadShredUi.CreateText(pitch.Outcome, container, new Vector2(15f, y + 16f),
                new Vector2(400f, 44f), 24, font);
            TreadShredUi.ShrinkToFit(benefit, 16);

            var duration = TreadShredUi.CreateText(WeaponRental.MissionsWon + " MISSIONS WON", container,
                new Vector2(15f, y - 26f), new Vector2(400f, 30f), 20, font);
            duration.color = TreadShredUi.TitleColor;

            var btn = TreadShredUi.CreateButton(string.Empty, container, new Vector2(465f, y),
                new Vector2(440f, 94f), 25, font, () => BuyWeapon(weapon));
            TreadShredUi.ShrinkToFit(btn.GetComponentInChildren<Text>(), 16);
            weaponButtons[weapon] = btn;
        }

        var redeployY = RowY[SpecialWeapons.Length];
        var redeployPitch = SalesPitches.For(SaleItem.ArmoredRedeploy);
        TreadShredSalesClip.Create(container, new Vector2(-595f, redeployY), new Vector2(180f, 101f),
            SaleItem.ArmoredRedeploy, font, OpenRedeployPreview);

        var redeployTitle = TreadShredUi.CreateText("ARMORED REDEPLOY", container, new Vector2(-345f, redeployY + 22f),
            new Vector2(290f, 48f), 32, font);
        redeployTitle.alignment = TextAnchor.MiddleLeft;
        TreadShredUi.ShrinkToFit(redeployTitle, 20);

        redeployStatusText = TreadShredUi.CreateText(string.Empty, container, new Vector2(-345f, redeployY - 28f),
            new Vector2(290f, 32f), 21, font);
        redeployStatusText.alignment = TextAnchor.MiddleLeft;
        redeployStatusText.color = TreadShredUi.DetailColor;

        var redeployBenefit = TreadShredUi.CreateText(redeployPitch.Outcome, container, new Vector2(15f, redeployY + 16f),
            new Vector2(400f, 44f), 23, font);
        TreadShredUi.ShrinkToFit(redeployBenefit, 16);

        var redeployDuration = TreadShredUi.CreateText("NEXT MISSION", container, new Vector2(15f, redeployY - 26f),
            new Vector2(400f, 30f), 20, font);
        redeployDuration.color = TreadShredUi.TitleColor;

        redeployButton = TreadShredUi.CreateButton(string.Empty, container, new Vector2(465f, redeployY),
            new Vector2(440f, 94f), 25, font, BuyRedeploy);
        TreadShredUi.ShrinkToFit(redeployButton.GetComponentInChildren<Text>(), 16);
    }

    private void BuildBundlesTab(RectTransform parent)
    {
        var container = CreateContainer("BundlesTab", parent);
        bundlesGroup = container.gameObject;

        var bundleRect = CreateContainer("FeaturedBundleRow", container);
        featuredBundleRow = bundleRect.gameObject;
        var bundleY = RowY[0];

        TreadShredSalesClip.Create(bundleRect, new Vector2(-595f, bundleY), new Vector2(180f, 101f),
            SaleItem.Overdrive, font, OpenFeaturedBundle);

        featuredTitleText = TreadShredUi.CreateText(string.Empty, bundleRect, new Vector2(-345f, bundleY + 22f),
            new Vector2(290f, 48f), 34, font);
        featuredTitleText.alignment = TextAnchor.MiddleLeft;
        featuredTitleText.color = TreadShredUi.TitleColor;
        TreadShredUi.ShrinkToFit(featuredTitleText, 20);

        featuredDurationText = TreadShredUi.CreateText(string.Empty, bundleRect, new Vector2(-345f, bundleY - 28f),
            new Vector2(290f, 32f), 20, font);
        featuredDurationText.alignment = TextAnchor.MiddleLeft;
        featuredDurationText.color = TreadShredUi.DetailColor;

        featuredBenefitText = TreadShredUi.CreateText(string.Empty, bundleRect, new Vector2(15f, bundleY),
            new Vector2(400f, 76f), 23, font);
        TreadShredUi.ShrinkToFit(featuredBenefitText, 16);

        featuredBundleButton = TreadShredUi.CreateButton(string.Empty, bundleRect, new Vector2(465f, bundleY),
            new Vector2(440f, 94f), 26, font, OpenFeaturedBundle);
        TreadShredUi.StylePrimary(featuredBundleButton);
        TreadShredUi.ShrinkToFit(featuredBundleButton.GetComponentInChildren<Text>(), 16);

        for (var i = 0; i < GemCatalog.Packs.Count; i++)
        {
            var pack = GemCatalog.Packs[i];
            var y = RowY[i + 1];

            var packName = TreadShredUi.CreateText(CountText.Format(pack.Gems) + " GEMS", container,
                new Vector2(-430f, y + 16f), new Vector2(460f, 48f), 38, font);
            packName.alignment = TextAnchor.MiddleLeft;

            var term = TreadShredUi.CreateText("PERMANENT WALLET BALANCE", container,
                new Vector2(-430f, y - 28f), new Vector2(460f, 30f), 20, font);
            term.alignment = TextAnchor.MiddleLeft;
            term.color = TreadShredUi.DetailColor;

            var detail = TreadShredUi.CreateText(PackDetail(pack), container,
                new Vector2(35f, y), new Vector2(380f, 64f), 22, font);
            detail.color = TreadShredUi.DetailColor;
            TreadShredUi.ShrinkToFit(detail, 16);

            var captured = pack;
            var btn = TreadShredUi.CreateButton(string.Empty, container, new Vector2(465f, y),
                new Vector2(440f, 94f), 28, font, () => BuyGemPack(captured));
            TreadShredUi.ShrinkToFit(btn.GetComponentInChildren<Text>(), 18);
            gemPackButtons.Add(btn);
        }
    }

    public void SelectTab(bool bundles)
    {
        showingBundles = bundles;
        weaponsGroup.SetActive(!bundles);
        bundlesGroup.SetActive(bundles);
        StyleTab(weaponsTabButton, !bundles);
        StyleTab(bundlesTabButton, bundles);
        Refresh();
    }

    private static void StyleTab(Button button, bool active)
    {
        if (active)
            TreadShredUi.StylePrimary(button);
        else
            TreadShredUi.StyleStandard(button);
    }

    private static string PackDetail(GemPack pack)
    {
        if (pack.Gems >= 1200)
            return "12 BOOSTS OR WEAPON RENTALS";
        if (pack.Gems >= 550)
            return "5 BOOSTS PLUS EXTRA GEMS";
        return "1 BOOST OR WEAPON RENTAL";
    }

    private void OpenWeaponPreview(Weapon weapon)
    {
        var store = TreadShredStore.Ensure();
        var unlocked = Progression.HasUsed(weapon);
        var plan = store.PlanFor(WeaponRental.CostGems);
        var price = plan.CanSpendNow ? null : store.PriceFor(plan.PackToBuy);
        var label = unlocked
            ? OfferLabels.ActionButton("RENT", plan, price)
            : LockedWeaponButtonLabel(store);
        var detail = unlocked
            ? OfferLabels.BalanceLine(store.Wallet.Balance, plan)
            : "PLAY CAMPAIGN OR EQUIP A BUNDLE TO UNLOCK";
        TreadShredSalesScreen.Show(SalesPitches.ForWeapon(weapon), font, label, detail,
            !store.PurchaseInProgress, () => BuyWeapon(weapon));
    }

    private void OpenRedeployPreview()
    {
        var store = TreadShredStore.Ensure();
        var plan = store.PlanFor(GemOffer.ArmoredRedeploy);
        var price = plan.CanSpendNow ? null : store.PriceFor(plan.PackToBuy);
        TreadShredSalesScreen.Show(SaleItem.ArmoredRedeploy, font,
            OfferLabels.ActionButton("ARM", plan, price),
            OfferLabels.BalanceLine(store.Wallet.Balance, plan),
            !store.PurchaseInProgress, BuyRedeploy);
    }

    private void OpenFeaturedBundle()
    {
        var store = TreadShredStore.Ensure();
        if (store.StarterPackOnSale)
            TreadShredStarterOffer.OpenFromUpgrades(font);
        else if (store.WarChestOnSale)
            TreadShredWarChestOffer.ShowToBuy(font);
    }

    private void BuyWeapon(Weapon weapon)
    {
        var store = TreadShredStore.Ensure();
        if (!Progression.HasUsed(weapon))
        {
            if (store.StarterPackOnSale && weapon == Weapon.Seeker)
            {
                TreadShredStarterOffer.OpenFromUpgrades(font);
                return;
            }
            if (store.WarChestOnSale)
            {
                TreadShredWarChestOffer.ShowToBuy(font);
                return;
            }
            statusText.text = WeaponRules.Name(weapon) + " UNLOCKS IN CAMPAIGN MISSIONS";
            return;
        }
        statusText.text = string.Empty;
        var packBought = !store.PlanFor(WeaponRental.CostGems).CanSpendNow;
        store.SpendOrBuy(WeaponRental.CostGems, () =>
        {
            Progression.StartRental(weapon);
            TreadShredAnalytics.Log(GameEvents.OfferAccepted(TreadShredRentalOffer.OfferName, WeaponRental.CostGems, packBought));
            statusText.text = WeaponRules.Name(weapon) + " READY FOR " + WeaponRental.MissionsWon + " MISSIONS WON";
            Refresh();
        }, OnPurchaseStatus);
    }

    private void BuyRedeploy()
    {
        var store = TreadShredStore.Ensure();
        statusText.text = string.Empty;
        var packBought = !store.PlanFor(GemOffer.ArmoredRedeploy).CanSpendNow;
        store.RedeemOffer(GemOffer.ArmoredRedeploy, () =>
        {
            TreadShredBoosts.Current.ArmRedeploy();
            TreadShredAnalytics.Log(GameEvents.OfferAccepted("armored_redeploy_armory", GemCatalog.Cost(GemOffer.ArmoredRedeploy), packBought));
            statusText.text = "ARMORED REDEPLOY ARMED FOR NEXT MISSION";
            Refresh();
        }, OnPurchaseStatus);
    }

    private void BuyGemPack(GemPack pack)
    {
        statusText.text = string.Empty;
        showStatus ??= OnPurchaseStatus;
        TreadShredStore.Ensure().BuyPack(pack, () =>
        {
            statusText.text = OfferLabels.GemsAdded(pack);
            Refresh();
        }, showStatus);
    }

    private void OnPurchaseStatus(string status)
    {
        statusText.text = status;
        Refresh();
    }

    private static string LockedWeaponButtonLabel(TreadShredStore store)
    {
        if (store.WarChestOnSale)
            return WarChest.StoreButton(store.PriceFor(GemCatalog.WarChest));
        if (store.StarterPackOnSale)
            return StarterPackPitch.StoreButton(TreadShredProgress.Ensure().ArmorHits, store.PriceFor(GemCatalog.StarterPack));
        return "PLAY CAMPAIGN TO UNLOCK";
    }

    private void Refresh()
    {
        var store = TreadShredStore.Ensure();
        var interactable = !store.PurchaseInProgress;
        coinsText.text = ProgressionLabels.Coins(Progression.Coins);
        gemsText.text = OfferLabels.Owned(store.Wallet.Balance);

        var rentalPlan = store.PlanFor(WeaponRental.CostGems);
        var rentalPrice = rentalPlan.CanSpendNow ? null : store.PriceFor(rentalPlan.PackToBuy);
        foreach (var weapon in SpecialWeapons)
        {
            var unlocked = Progression.HasUsed(weapon);
            var left = Progression.RentalLeft(weapon);
            weaponStatusTexts[weapon].text = left > 0
                ? WeaponRental.Left(left)
                : unlocked ? "READY TO EQUIP" : "CAMPAIGN OR BUNDLE";
            var label = unlocked
                ? OfferLabels.ActionButton(left > 0 ? "EXTEND" : "RENT", rentalPlan, rentalPrice)
                : LockedWeaponButtonLabel(store);
            TreadShredUi.SetLabel(weaponButtons[weapon], label);
            weaponButtons[weapon].interactable = interactable;
        }

        var redeployPlan = store.PlanFor(GemOffer.ArmoredRedeploy);
        var redeployPrice = redeployPlan.CanSpendNow ? null : store.PriceFor(redeployPlan.PackToBuy);
        redeployStatusText.text = "+" + CombatBoosts.RedeployExtraHits + " EXTRA ARMOR HIT";
        TreadShredUi.SetLabel(redeployButton, OfferLabels.ActionButton("ARM", redeployPlan, redeployPrice));
        redeployButton.interactable = interactable;

        var showStarter = store.StarterPackOnSale;
        var showWarChest = !showStarter && store.WarChestOnSale;
        featuredBundleRow.SetActive(showStarter || showWarChest);
        if (showStarter)
        {
            featuredTitleText.text = "STARTER PACK";
            featuredDurationText.text = "ONE-TIME RECRUIT OFFER";
            featuredBenefitText.text = "ARMOR, FIREPOWER, SPEED, OVERDRIVE + SEEKER";
            TreadShredUi.SetLabel(featuredBundleButton,
                StarterPackPitch.StoreButton(TreadShredProgress.Ensure().ArmorHits, store.PriceFor(GemCatalog.StarterPack)));
            featuredBundleButton.interactable = interactable;
        }
        else if (showWarChest)
        {
            featuredTitleText.text = "WAR CHEST";
            featuredDurationText.text = "5 MISSIONS WON";
            featuredBenefitText.text = "ALL UPGRADES + EVERY SPECIAL WEAPON";
            TreadShredUi.SetLabel(featuredBundleButton, WarChest.StoreButton(store.PriceFor(GemCatalog.WarChest)));
            featuredBundleButton.interactable = interactable;
        }

        for (var i = 0; i < gemPackButtons.Count; i++)
        {
            var pack = GemCatalog.Packs[i];
            TreadShredUi.SetLabel(gemPackButtons[i], OfferLabels.Pack(pack, store.PriceFor(pack), "BUY "));
            gemPackButtons[i].interactable = interactable;
        }
    }

    private void OnBalanceChanged(int balance) => Refresh();

    private void Close() => Destroy(gameObject);

    private void Start() => TreadShredBack.Opened(this, Close);

    private void OnDestroy()
    {
        TreadShredBack.Closed(this);
        TreadShredSalesClip.PopModalRoot(transform);
        if (TreadShredProgress.Instance != null)
            TreadShredProgress.Instance.Progression.Changed -= Refresh;
        if (TreadShredStore.Instance != null)
        {
            TreadShredStore.Instance.Wallet.BalanceChanged -= OnBalanceChanged;
            TreadShredStore.Instance.Release(showStatus);
        }
    }
}
