using TreadShred.Analytics;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class TreadShredRevivePanel : MonoBehaviour
{
    private static int revivesThisMission;
    private static int missionScene;

    private PlayerMoverment player;
    private Text countdownText;
    private Text balanceText;
    private Button reviveButton;
    private Text reviveButtonLabel;
    private bool starterLayout;
    private Text starterCountdown;
    private Button starterButton;
    private Text starterButtonLabel;
    private GameObject[] starterParts;
    private ReviveOffer offer;
    private int runScore;
    private System.Action<string> showStatus;
    private int lastSecondsShown = int.MinValue;
    private int lastStarterSeconds = int.MinValue;

    public static bool TryOffer(PlayerMoverment player)
    {
        if (TreadShredTestDrive.Active)
            return false;
        if (TreadShredAskFreeStart.MissionAskFree)
            return false;
        var scene = SceneManager.GetActiveScene().handle;
        if (scene != missionScene)
        {
            missionScene = scene;
            revivesThisMission = 0;
        }
        if (!ReviveRules.CanOffer(revivesThisMission))
            return false;

        var root = TreadShredUi.CreateOverlay("TreadShredRevive", 120);
        var panel = root.gameObject.AddComponent<TreadShredRevivePanel>();
        panel.player = player;
        panel.offer = new ReviveOffer(revivesThisMission);
        panel.runScore = ManagerScore.instance != null ? ManagerScore.instance.LiveRunScore : 0;
        panel.Build(root, TreadShredUi.FindFont(GameObject.Find("Canvas")));
        Time.timeScale = 0f;
        return true;
    }

    private void Build(RectTransform root, Font font)
    {
        var store = TreadShredStore.Ensure();
        starterLayout = store.StarterPackOnSale;
        var backdrop = TreadShredUi.CreateBackdrop(root, 0.85f);

        var panel = TreadShredUi.CreateRect("RevivePanel", backdrop, Vector2.zero,
            starterLayout ? new Vector2(1000f, 760f) : new Vector2(900f, 460f), typeof(RectTransform), typeof(Image), typeof(Outline));
        TreadShredUi.StylePanel(panel.gameObject);
        if (starterLayout)
            BuildStarterLayout(panel, font);
        else
            BuildPlainLayout(panel, font);

        showStatus = Refresh;
        Refresh(null);
        store.Wallet.BalanceChanged += OnBalanceChanged;
        TreadShredAnalytics.Log(GameEvents.OfferShown("revive", store.Wallet.Balance));
        if (starterLayout)
            TreadShredAnalytics.Log(GameEvents.OfferShown("starter_pack", store.Wallet.Balance));
    }

    private void BuildPlainLayout(RectTransform panel, Font font)
    {
        TreadShredUi.CreateText("TANK DESTROYED", panel, new Vector2(0f, 170f), new Vector2(860f, 70f), 56, font)
            .color = TreadShredUi.TitleColor;
        TreadShredUi.CreateText(OfferLabels.ReviveHeadline(runScore), panel, new Vector2(0f, 105f), new Vector2(860f, 40f), 30, font)
            .color = Color.white;
        balanceText = TreadShredUi.CreateText(string.Empty, panel, new Vector2(0f, 60f), new Vector2(860f, 34f), 24, font);
        balanceText.color = TreadShredUi.DetailColor;
        reviveButton = TreadShredUi.CreateButton(string.Empty, panel, new Vector2(0f, -30f), new Vector2(620f, 100f), 34,
            font, Accept);
        reviveButtonLabel = reviveButton.GetComponentInChildren<Text>();
        TreadShredUi.CreateButton(OfferLabels.ReviveDecline(runScore), panel, new Vector2(0f, -150f), new Vector2(500f, 80f), 28, font,
            Decline);
        countdownText = TreadShredUi.CreateText(string.Empty, panel, new Vector2(330f, 170f), new Vector2(160f, 70f), 56, font);
        countdownText.color = TreadShredUi.AccentColor;
    }

    private void BuildStarterLayout(RectTransform panel, Font font)
    {
        TreadShredUi.CreateText("TANK DESTROYED", panel, new Vector2(0f, 320f), new Vector2(700f, 70f), 52, font)
            .color = TreadShredUi.TitleColor;
        countdownText = TreadShredUi.CreateText(string.Empty, panel, new Vector2(430f, 320f), new Vector2(120f, 70f), 52, font);
        countdownText.color = TreadShredUi.AccentColor;
        var title = TreadShredUi.CreateText(OfferLabels.StarterPackTitle, panel, new Vector2(0f, 245f), new Vector2(940f, 76f), 64,
            font);
        title.color = TreadShredUi.AccentColor;
        var headline = TreadShredUi.CreateText(StarterPackPitch.ReviveHeadline(TreadShredProgress.Ensure().ArmorHits), panel, new Vector2(0f, 185f),
            new Vector2(940f, 46f), 36, font);
        headline.color = Color.white;
        var value = TreadShredUi.CreateText(StarterPackPitch.ReviveAlternative, panel, new Vector2(0f, 140f), new Vector2(940f, 34f), 26,
            font);
        value.color = TreadShredUi.DetailColor;
        starterCountdown = TreadShredUi.CreateText(string.Empty, panel, new Vector2(0f, 100f), new Vector2(940f, 40f), 30, font);
        starterCountdown.color = TreadShredUi.AccentColor;
        starterButton = TreadShredUi.CreateButton(string.Empty, panel, new Vector2(0f, 15f), new Vector2(720f, 120f), 38, font,
            BuyStarter);
        starterButtonLabel = starterButton.GetComponentInChildren<Text>();
        TreadShredUi.StylePrimary(starterButton);
        starterParts = new[] { title.gameObject, headline.gameObject, value.gameObject, starterCountdown.gameObject, starterButton.gameObject };
        TreadShredUi.CreateText(OfferLabels.ReviveHeadline(runScore), panel, new Vector2(0f, -80f), new Vector2(940f, 40f), 30, font)
            .color = Color.white;
        balanceText = TreadShredUi.CreateText(string.Empty, panel, new Vector2(0f, -122f), new Vector2(940f, 34f), 24, font);
        balanceText.color = TreadShredUi.DetailColor;
        reviveButton = TreadShredUi.CreateButton(string.Empty, panel, new Vector2(0f, -190f), new Vector2(640f, 84f), 30, font,
            Accept);
        reviveButtonLabel = reviveButton.GetComponentInChildren<Text>();
        TreadShredUi.CreateButton(OfferLabels.ReviveDecline(runScore), panel, new Vector2(0f, -290f), new Vector2(500f, 70f), 26, font,
            Decline);
    }

    private void Refresh(string status)
    {
        var store = TreadShredStore.Ensure();
        var plan = store.PlanFor(offer.Cost);
        var price = plan.CanSpendNow ? null : store.PriceFor(plan.PackToBuy);
        var starterShown = starterLayout && store.StarterPackOnSale;
        reviveButtonLabel.text = OfferLabels.ActionButton(OfferLabels.ReviveAction(runScore), plan, price);
        balanceText.text = status ?? (starterShown ? OfferLabels.Owned(store.Wallet.Balance)
            : OfferLabels.BalanceLine(store.Wallet.Balance, plan));
        reviveButton.interactable = !store.PurchaseInProgress;
        if (!starterLayout)
            return;
        foreach (var part in starterParts)
            part.SetActive(starterShown);
        reviveButton.gameObject.SetActive(!starterShown || plan.CanSpendNow);
        starterButtonLabel.text = StarterPackPitch.ReviveButton(store.PriceFor(GemCatalog.StarterPack));
        starterButton.interactable = !store.PurchaseInProgress;
    }

    private void OnBalanceChanged(int balance) => Refresh(null);

    private void BuyStarter()
    {
        if (offer.Outcome != ReviveOutcome.Pending)
            return;
        TreadShredStore.Ensure().BuyPack(GemCatalog.StarterPack, () =>
        {
            if (!offer.Accept())
                return;
            TreadShredAnalytics.Log(GameEvents.OfferAccepted("starter_pack", 0, true));
            Revived();
            if (player != null)
                player.Revive();
        }, showStatus);
    }

    private void Update()
    {
        if (offer.Outcome != ReviveOutcome.Pending)
            return;

        var store = TreadShredStore.Ensure();
        var expired = offer.Tick(Time.unscaledDeltaTime, store.PurchaseInProgress);
        var shown = offer.SecondsShown;
        if (shown != lastSecondsShown)
        {
            lastSecondsShown = shown;
            countdownText.text = shown.ToString();
        }
        if (starterLayout)
        {
            var left = store.StarterPackTimeLeft;
            if (left > System.TimeSpan.Zero)
            {
                var seconds = System.Math.Max(0, (int)System.Math.Ceiling(left.TotalSeconds));
                if (seconds != lastStarterSeconds)
                {
                    lastStarterSeconds = seconds;
                    starterCountdown.text = OfferLabels.StarterPackCountdown(left);
                }
            }
            else if (starterParts[0].activeSelf)
                Refresh(null); // D-037-AC-07
        }
        if (expired)
            Lose();
    }

    private void Accept()
    {
        if (offer.Outcome != ReviveOutcome.Pending)
            return;

        var cost = offer.Cost;
        var packBought = !TreadShredStore.Ensure().PlanFor(cost).CanSpendNow;
        TreadShredStore.Ensure().SpendOrBuy(cost, () =>
        {
            if (!offer.Accept())
                return;
            TreadShredAnalytics.Log(GameEvents.OfferAccepted("revive", cost, packBought));
            Revived();
            if (player != null)
                player.Revive();
        }, showStatus);
    }

    private void Start() => TreadShredBack.Opened(this, Decline);

    private void OnDestroy()
    {
        TreadShredBack.Closed(this);
        if (TreadShredStore.Instance != null)
        {
            TreadShredStore.Instance.Wallet.BalanceChanged -= OnBalanceChanged;
            TreadShredStore.Instance.Release(showStatus);
        }
    }

    private void Decline()
    {
        if (offer.Decline())
            Lose();
    }

    private void Lose()
    {
        Finish();
        if (player != null)
            player.Die();
    }

    private void Revived()
    {
        revivesThisMission++;
        Destroy(gameObject);
        TreadShredReadyPanel.Show(TreadShredUi.FindFont(GameObject.Find("Canvas")));
    }

    private void Finish()
    {
        Time.timeScale = 1f;
        Destroy(gameObject);
    }
}
