using System.Collections;
using System.Collections.Generic;
using TreadShred.Analytics;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.UI;

public abstract class TreadShredStackOffer : MonoBehaviour
{
    public bool Revealed { get; private set; }

    private readonly List<GameObject> reveal = new List<GameObject>();
    private GameObject notNow;
    private Text statusText;
    private Button buyButton;
    private System.Action<string> showStatus;
    private Font font;
    private bool lastInteractable;
    private bool interactableInitialized;

    protected Text SubtitleText { get; private set; }

    protected System.Action onClosed;

    protected abstract SupplyStack Stack { get; }

    protected abstract bool OnSale { get; }

    protected abstract void Shown(TreadShredStore store);

    protected abstract void TestDrive(Font driveFont);

    protected virtual void Tick()
    {
    }

    protected void Build(RectTransform root, Font font, string subtitle, bool offerDrive)
    {
        this.font = font;
        var store = TreadShredStore.Ensure();
        var unitPrice = store.PriceFor(GemCatalog.Packs[0]);
        var price = store.PriceFor(Stack.Pack);
        var backdrop = TreadShredUi.CreateBackdrop(root, 0.9f);
        var panel = TreadShredUi.CreateRect("StackOfferPanel", backdrop, Vector2.zero, new Vector2(1520f, 980f),
            typeof(RectTransform), typeof(Image), typeof(Outline));
        TreadShredUi.StylePanel(panel.gameObject);
        TreadShredUi.CreateText(Stack.Title, panel, new Vector2(0f, 420f), new Vector2(1400f, 100f), 84, font).color =
            TreadShredUi.TitleColor;
        SubtitleText = TreadShredUi.CreateText(subtitle, panel, new Vector2(0f, 352f),
            new Vector2(1400f, 40f), 30, font);
        SubtitleText.color = TreadShredUi.AccentColor;

        var perColumn = (Stack.Items.Count + 1) / 2;
        for (var index = 0; index < Stack.Items.Count; index++)
        {
            var item = Stack.Items[index];
            var position = new Vector2(index < perColumn ? -370f : 370f, 260f - 85f * (index % perColumn));
            var row = TreadShredUi.CreateRect("StackItem" + index, panel, position, new Vector2(700f, 74f),
                typeof(RectTransform), typeof(Image));
            row.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.06f);
            var line = TreadShredUi.CreateText(SupplyStack.Line(item), row, new Vector2(-80f, 0f), new Vector2(520f, 70f), 36, font);
            line.alignment = TextAnchor.MiddleLeft;
            line.color = Color.white;
            TreadShredUi.ShrinkToFit(line, 24);
            var value = TreadShredUi.CreateText(SupplyStack.Value(item, unitPrice), row, new Vector2(270f, 0f), new Vector2(140f, 70f), 32,
                font);
            value.alignment = TextAnchor.MiddleRight;
            value.color = TreadShredUi.TitleColor;
            Hide(row.gameObject);
        }

        if (Stack.WeaponBits != 0)
        {
            var weapons = TreadShredUi.CreateText(Stack.WeaponsNote, panel, new Vector2(0f, -70f), new Vector2(1400f, 34f), 26, font);
            weapons.color = TreadShredUi.DetailColor;
            Hide(weapons.gameObject);
        }
        var total = TreadShredUi.CreateText(Stack.TotalValue(unitPrice), panel, new Vector2(0f, -132f), new Vector2(1400f, 56f), 44,
            font);
        total.color = Color.white;
        Hide(total.gameObject);
        var yours = TreadShredUi.CreateText(SupplyStack.YoursFor(price), panel, new Vector2(0f, -198f), new Vector2(1400f, 68f), 56, font);
        yours.color = TreadShredUi.AccentColor;
        Hide(yours.gameObject);
        if (!offerDrive)
        {
            buyButton = TreadShredUi.CreateButton(Stack.BuyButton(price), panel, new Vector2(0f, -300f), new Vector2(780f, 110f), 40,
                font, Buy);
            TreadShredUi.StylePrimary(buyButton);
            TreadShredUi.ShrinkToFit(buyButton.GetComponentInChildren<Text>(), 28);
        }
        else
        {
            var drive = TreadShredUi.CreateButton(WarChest.TestDriveButton, panel, new Vector2(-345f, -300f), new Vector2(660f, 110f),
                40, font, StartDrive);
            TreadShredUi.StylePrimary(drive);
            buyButton = TreadShredUi.CreateButton(Stack.BuyButton(price), panel, new Vector2(345f, -300f), new Vector2(660f, 110f), 34,
                font, Buy);
            TreadShredUi.ShrinkToFit(buyButton.GetComponentInChildren<Text>(), 24);
        }
        statusText = TreadShredUi.CreateText(string.Empty, panel, new Vector2(0f, -375f), new Vector2(1400f, 30f), 24, font);
        statusText.color = TreadShredUi.DetailColor;
        notNow = TreadShredUi.CreateButton("NOT NOW", panel, new Vector2(0f, -435f), new Vector2(360f, 70f), 28, font, Close)
            .gameObject;
        notNow.SetActive(OfferPacingRules.CanDismissImmediately);
        showStatus = status => statusText.text = status;
        Tick();
        Shown(store);
        StartCoroutine(Reveal());
    }

    private void Hide(GameObject element)
    {
        element.SetActive(false);
        reveal.Add(element);
    }

    private IEnumerator Reveal()
    {
        var vibration = PlayerPrefs.GetFloat("Vibrate") == 0;
        var revealWait = new WaitForSecondsRealtime(WarChest.RevealSeconds);
        for (var index = 0; index < reveal.Count; index++)
        {
            revealWait.Reset();
            yield return revealWait;
            reveal[index].SetActive(true);
            StartCoroutine(Land(reveal[index].transform));
            TreadShredHaptics.Pulse(index < Stack.Items.Count ? HapticPulse.Hit : HapticPulse.Kill, vibration);
        }
        revealWait.Reset();
        yield return revealWait;
        notNow.SetActive(true);
        Revealed = true;
    }

    private static IEnumerator Land(Transform element)
    {
        const float duration = 0.18f;
        for (var elapsed = 0f; elapsed < duration && element != null; elapsed += Time.unscaledDeltaTime)
        {
            element.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, elapsed / duration);
            yield return null;
        }
        if (element != null)
            element.localScale = Vector3.one;
    }

    protected void Update()
    {
        if (!OnSale)
        {
            Close();
            return;
        }
        var interactable = !TreadShredStore.Ensure().PurchaseInProgress;
        if (!interactableInitialized || interactable != lastInteractable)
        {
            interactableInitialized = true;
            lastInteractable = interactable;
            buyButton.interactable = interactable;
        }
        Tick();
    }

    private void StartDrive()
    {
        var driveFont = font;
        Destroy(gameObject);
        TestDrive(driveFont);
    }

    private void Buy()
    {
        statusText.text = string.Empty;
        TreadShredStore.Ensure().BuyPack(Stack.Pack, Close, showStatus);
    }

    protected void Start() => TreadShredBack.Opened(this, Close);

    protected void OnDestroy()
    {
        TreadShredBack.Closed(this);
        if (TreadShredStore.Instance != null)
            TreadShredStore.Instance.Release(showStatus);
    }

    private void Close()
    {
        if (this == null)
            return;
        Destroy(gameObject);
        var closed = onClosed;
        onClosed = null;
        closed?.Invoke();
    }
}

public sealed class TreadShredWarChestOffer : TreadShredStackOffer
{
    private static bool shownThisSession;

    public static bool ShownThisSession
    {
        get => shownThisSession;
        set
        {
            shownThisSession = value;
            if (!value)
                OfferPacingRules.ProactiveShownThisSession = false;
        }
    }

    public static bool ShowAfterLoss(Font font)
    {
        if (!WarChest.OpensAfterLoss(TreadShredAskFreeStart.MissionAskFree, ShownThisSession || OfferPacingRules.ProactiveShownThisSession, TreadShredStore.Ensure().WarChestOnSale,
                FindFirstObjectByType<TreadShredWarChestOffer>() != null))
            return false;
        ShownThisSession = true;
        OfferPacingRules.ProactiveShownThisSession = true;
        var root = TreadShredUi.CreateOverlay("TreadShredWarChestOffer", 110);
        root.gameObject.AddComponent<TreadShredWarChestOffer>().Build(root, font, WarChest.Subtitle, true);
        return true;
    }

    public static void ShowAfterTestDrive(Font font, System.Action closed)
    {
        if (!TreadShredStore.Ensure().WarChestOnSale)
        {
            closed();
            return;
        }
        var root = TreadShredUi.CreateOverlay("TreadShredWarChestOffer", 110);
        var offer = root.gameObject.AddComponent<TreadShredWarChestOffer>();
        offer.onClosed = closed;
        offer.Build(root, font, WarChest.AfterDriveSubtitle, false);
    }

    public static void ShowToBuy(Font font)
    {
        if (!TreadShredStore.Ensure().WarChestOnSale || FindFirstObjectByType<TreadShredWarChestOffer>() != null)
            return;
        var root = TreadShredUi.CreateOverlay("TreadShredWarChestOffer", 110);
        root.gameObject.AddComponent<TreadShredWarChestOffer>().Build(root, font, WarChest.Subtitle, false);
    }

    public static void ResultScreen(RectTransform screen, Font font, bool freeWarChestShown = false)
    {
        var store = TreadShredStore.Ensure();
        if (!WarChest.ShowsOnResultScreen(TreadShredAskFreeStart.MissionAskFree, store.WarChestOnSale, store.Wallet.WarChestSeen, freeWarChestShown))
            return;
        var button = TreadShredUi.CreateButton(WarChest.StoreButton(store.PriceFor(GemCatalog.WarChest)), screen,
            new Vector2(530f, -92f), new Vector2(280f, 64f), 22, font, () => ShowToBuy(font));
        button.name = ResultButtonName;
        TreadShredUi.StylePrimary(button);
        TreadShredUi.ShrinkToFit(button.GetComponentInChildren<Text>(), 16);
        button.gameObject.AddComponent<TreadShredWarChestButtonWatcher>();
    }

    public const string ResultButtonName = "TreadShredWarChestResultButton";

    protected override SupplyStack Stack => WarChest.Stack;

    protected override bool OnSale => TreadShredStore.Ensure().WarChestOnSale;

    protected override void Shown(TreadShredStore store)
    {
        store.Wallet.MarkWarChestSeen();
        TreadShredAnalytics.Log(GameEvents.OfferShown("war_chest", store.Wallet.Balance));
    }

    protected override void TestDrive(Font driveFont) => TreadShredTestDrive.Begin(driveFont);
}

internal sealed class TreadShredWarChestButtonWatcher : MonoBehaviour
{
    private void Update()
    {
        if (TreadShredStore.Instance != null && !TreadShredStore.Instance.WarChestOnSale)
            Destroy(gameObject);
    }
}
