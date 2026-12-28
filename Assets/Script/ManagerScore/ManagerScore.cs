using UnityEngine;
using System.Collections;
using TreadShred.Economy;
using TreadShred.Progression;
using TreadShred.Analytics;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ManagerScore : MonoBehaviour
{

    public static ManagerScore instance;

    public GameObject VictoryofFail;
    public GameObject VictoryObj;
    public GameObject FailureObj;
    public GameObject CanvasGame;

    public Text LevelScore;
    public Text AccurasyRating;
    public Text HealthRating;
    public Text KillRating;
    public Text Total;

    public Text KillScore;

    int SumEmnemy = 1;

    public int CurDieEmnemy;
    public int CurCountbullet;
    public int CurHeath;

    public int CountEmnemy;

    private readonly TreadShred.Progression.MissionKills kills = new TreadShred.Progression.MissionKills();

    public void EnemyKilled()
    {
        TreadShredWaves.EnemyDestroyed();
        Victory();
    }

    public void ReinforcementsArrived(int count)
    {
        CountEmnemy += count;
        SumEmnemy += count;
    }

    public bool ClaimKill(GameObject enemy)
    {
        return kills.Claim(enemy.GetInstanceID());
    }

    public GameObject Medel;

    void Start()
    {
        Medel = VictoryofFail.transform.GetChild(14).gameObject;
        Medel.SetActive(false);

        instance = this;
        if (CanvasGame == null)
        {
            CanvasGame = GameObject.Find("Canvas");
        }
        TreadShredUi.EnsureReadableOverSky(CanvasGame, VictoryofFail);
        RelabelFreeRetry();
        TreadShredReviewPrompt.MissionStarted();
        SumEmnemy = CountEmnemy;
        TreadShredWaves.Begin(this);
        LogMissionStart();
        KillScore = CanvasGame.transform.GetChild(5).gameObject.transform.GetChild(0).gameObject.GetComponent<Text>();

        if (PlayerPrefs.HasKey("CountKill") == false)
        {
            PlayerPrefs.SetFloat("CountKill", 0);
            PlayerPrefs.Save();
        }

        if (PlayerPrefs.GetFloat("Vibrate") == 0)
        {
            isrung = false;
        }
        else
        {
            isrung = true;
        }
    }


    private int lastDisplayedScore = int.MinValue;

    void Update()
    {
        if (KillScore == null)
            return;

        var score = LiveRunScore;
        if (score == lastDisplayedScore)
            return;
        lastDisplayedScore = score;
        KillScore.text = ScoreRules.ScoreLine(score);
    }

    public int LiveRunScore => scoreCommitted
        ? lastMission.RunScore
        : TreadShredScores.Run.Live(CurDieEmnemy, TreadShredProgress.Ensure().SelectedTier);

    private static readonly WaitForSeconds StepWait = new WaitForSeconds(0.1f);
    int indexmedel;
    private GameObject rewardedActionPanel;
    private bool rewardUsedThisScreen;
    private GemOffer activeOffer;
    private string activeOfferAction;
    private Text rewardBalanceText;
    internal Button rewardButton;
    private Font rewardFont;
    private UpgradeTrack? upgradeCardTrack;
    private UpgradePurchase cardShop;
    private Text cardPreviewText;
    private Button cardUndoButton;
    private bool scoreCommitted;
    private MissionScore lastMission;
    private bool newHighScore;

    public static void BeginNewRun()
    {
        TreadShredScores.Run.Start();
    }

    public static void EndRun()
    {
        TreadShredScores.Run.Start();
    }


    public void CaculaterScore(bool won)
    {

        int currentLevel = TreadShredProgress.Ensure().CurrentNumber();

        int T1 = ((int)(CurDieEmnemy * 100)) + ((int)((float)CurDieEmnemy / (float)CurCountbullet) * 300) + (((int)((3 - (float)Mathf.Min(CurHeath, 3)) / 3)) * 1000) + (CurDieEmnemy * 100);
        int T2 = (SumEmnemy * 100) + 1300 + (SumEmnemy * 100);

        int LevelS = (int)(CurDieEmnemy * 100);

        if (!scoreCommitted)
        {
            scoreCommitted = true;
            lastMission = TreadShredScores.Run.Complete(won, CurDieEmnemy, TreadShredProgress.Ensure().SelectedTier);
            newHighScore = TreadShredScores.RecordScore(lastMission.RunScore);
            TreadShredLeaderboard.SubmitIfRaised();
        }

        int AccurasyR = (CurCountbullet > 0) ? (int)(((float)CurDieEmnemy / (float)CurCountbullet) * 300) : 0;

        int HealthR = (int)(((3 - (float)Mathf.Min(CurHeath, 3)) / 3) * 1000);
        int KillR = CurDieEmnemy * 100;
        int SumForMedel = AccurasyR + HealthR;
        if (CountEmnemy < 1)
        {
            if (SumForMedel >= 1200)
            {
                Medel.transform.GetChild(3).gameObject.SetActive(true);
                indexmedel = 3;
            }
            else if (SumForMedel >= 866)
            {
                Medel.transform.GetChild(2).gameObject.SetActive(true);
                indexmedel = 2;
            }
            else
            {
                Medel.transform.GetChild(1).gameObject.SetActive(true);
                indexmedel = 1;
            }


            if (indexmedel > PlayerPrefs.GetFloat("Lv" + currentLevel.ToString()))
                PlayerPrefs.SetFloat("Lv" + currentLevel.ToString(), indexmedel);
        }

        PlayerPrefs.Save();




        string enemyMax = (SumEmnemy * 100).ToString();
        StartCoroutine(AnimateRating(LevelScore, LevelS, enemyMax));
        StartCoroutine(AnimateRating(AccurasyRating, AccurasyR, "300"));
        StartCoroutine(AnimateRating(KillRating, KillR, "1000", enemyMax, Total, T1.ToString() + " / " + T2.ToString()));
        StartCoroutine(AnimateRating(HealthRating, HealthR, "1000"));
    }

    private static IEnumerator AnimateRating(Text label, int target, string stepMax, string finalMax = null, Text totalLabel = null, string totalText = null)
    {
        int step = target / 10;
        for (int i = 0; i < 10; i++)
        {
            yield return StepWait;
            label.text = (step * i).ToString() + " / " + stepMax;
        }
        label.text = target.ToString() + " / " + (finalMax ?? stepMax);
        if (totalLabel != null)
            totalLabel.text = totalText;
    }

    bool wf;
    public void Victory()
    {


        CountEmnemy--;
        if (CountEmnemy < 1)
        {
            if (TreadShredTestDrive.Active)
            {
                TreadShredTestDrive.Finish();
                return;
            }
            if (wf == false)
            {
                TreadShredOverdriveBadge.Hide();
                TreadShredReviewPrompt.MissionEnded(true);

                wf = true;
                TreadShredImpact.MissionClear(ScoreRules.ClearValue(TreadShredProgress.Ensure().SelectedTier));
                TreadShredFirstMinute.MissionWon(TreadShredProgress.CurrentMission());
                LogMissionEnd(TreadShredProgress.Ensure().CompleteCurrentMission(true), true);
                VictoryObj.SetActive(true);
                StartCoroutine(DelayVictotory());

                Debug.Log("thắng");


            }
        }

    }

    public IEnumerator DelayVictotory()
    {
        yield return new WaitForSeconds(2f);
        PlayerMoverment.instance.isstop = true;
        CanvasGame.transform.GetChild(2).gameObject.SetActive(false);
        CanvasGame.transform.GetChild(10).gameObject.SetActive(false);
        var won = FailureObj == null || !FailureObj.activeSelf;
        var promotion = !won ? null : TreadShredCampaign.TakePromotion();
        if (promotion == null)
            MusicManager.instance.Victory();
        else
            MusicManager.instance.StopBattleMusic();
        if (!scoreCommitted)
            CaculaterScore(won);
        TreadShredImpact.MissionOver();
        VictoryofFail.SetActive(true);
        TreadShredWeaponToggle.Hide();
        TreadShredMissionLabel.Hide();
        if (!won)
            BuildFailureRewardActions();
        else
        {
            BuildVictoryRewardActions();
            HighlightNextMission();
        }
        // D-037-AC-04/08: while the Starter Pack is on sale its interstitial opens by itself over the first result screen,
        if (promotion is DifficultyTier tier)
            TreadShredPromotion.Show(tier, TreadShredUi.FindFont(VictoryofFail), () => TreadShredStarterOffer.ShowOverResult(TreadShredUi.FindFont(VictoryofFail), won));
        else
            TreadShredStarterOffer.ShowOverResult(TreadShredUi.FindFont(VictoryofFail), won);
        TreadShredStarterCallout.ResultScreen((RectTransform)VictoryofFail.transform, TreadShredUi.FindFont(VictoryofFail), won);
        TreadShredFreeWarChest.MissionOver(TreadShredUi.FindFont(VictoryofFail));
        if (!won)
            TreadShredWarChestOffer.ShowAfterLoss(TreadShredUi.FindFont(VictoryofFail));
        var freeWarChestShown = TreadShredFreeWarChest.ResultScreen((RectTransform)VictoryofFail.transform, TreadShredUi.FindFont(VictoryofFail));
        TreadShredWarChestOffer.ResultScreen((RectTransform)VictoryofFail.transform, TreadShredUi.FindFont(VictoryofFail), freeWarChestShown);
    }
    public void Failure()
    {
        if (TreadShredTestDrive.Active)
        {
            TreadShredTestDrive.Finish();
            return;
        }



        if (wf == false)
        {
            TankLost();
            wf = true;
            LogMissionEnd(TreadShredProgress.Ensure().CompleteCurrentMission(false), false);
            if (!scoreCommitted)
                CaculaterScore(false);
            FailureObj.SetActive(true);
            StartCoroutine(DelayVictotory());
            Debug.Log("thua");
        }
    }


    private void BuildFailureRewardActions()
    {
        if (TreadShredAskFreeStart.MissionAskFree)
            BuildResultExtras();
        else
            BuildOfferPanel(
                GemOffer.ArmoredRedeploy,
                "ARMORED REDEPLOY",
                TreadShredScores.Run.Resumable > 0
                    ? OfferLabels.RedeployKeeps(TreadShredScores.Run.Resumable)
                    : CombatBoosts.RedeployExtraHits + " EXTRA HIT. " + SalesPitches.RunContinues,
                "REDEPLOY",
                () => ConfirmThen(GemOffer.ArmoredRedeploy, RedeemArmoredRedeploy));
        ArrangeRetry(false);
    }

    private void BuildVictoryRewardActions()
    {
        if (TreadShredAskFreeStart.MissionAskFree)
            BuildResultExtras();
        else
            BuildVictoryOffer();
        ArrangeRetry(true);
        TreadShredChallenge.ResultScreen((RectTransform)VictoryofFail.transform, TreadShredUi.FindFont(VictoryofFail), lastMission.RunScore);
        TreadShredReviewPrompt.VictoryScreenOpened();
    }

    private void BuildVictoryOffer()
    {
        var track = TreadShredBoosts.Current.OverdriveActive
            ? TreadShredProgress.Ensure().Progression.CheapestNextUpgrade()
            : null;
        if (track.HasValue)
            BuildUpgradeOfferPanel(track.Value);
        else
            BuildOfferPanel(
                GemOffer.Overdrive,
                TreadShredFirstMinute.FirstPlay ? OfferLabels.KeepOverdrive : "OVERDRIVE",
                OfferLabels.OverdriveEffect,
                "ACTIVATE",
                () => ConfirmThen(GemOffer.Overdrive, RedeemOverdrive));
    }

    private void HighlightNextMission()
    {
        var plate = VictoryObj != null ? VictoryObj.transform.Find("ButtonNext/LabelPlate") : null;
        var image = plate != null ? plate.GetComponent<Image>() : null;
        if (image == null)
        {
            Debug.LogError("[Results] NEXT MISSION's label plate not found; it keeps its plain style.");
            return;
        }
        image.color = TreadShredUi.PrimaryFill;
        var outline = plate.GetComponent<Outline>();
        if (outline != null)
            outline.effectColor = TreadShredUi.TitleColor;
    }

    private void BuildOfferPanel(GemOffer offer, string title, string detail, string action,
        UnityEngine.Events.UnityAction onTap)
    {
        var rootRect = CreateOfferCard();
        if (rootRect == null)
            return;
        activeOffer = offer;
        activeOfferAction = action;

        TreadShredSalesClip.Create(rootRect, new Vector2(-222f, 0f), new Vector2(284f, 160f),
            SalesPitches.ForOffer(offer), rewardFont, () => OpenSalesScreen(onTap));

        const float column = 150f;
        TreadShredUi.CreateText(title, rootRect, new Vector2(column, 70f), new Vector2(430f, 34f), 26, rewardFont)
            .color = TreadShredUi.TitleColor;
        var detailText = TreadShredUi.CreateText(detail, rootRect, new Vector2(column, 36f), new Vector2(430f, 24f), 17, rewardFont);
        detailText.color = Color.white;
        TreadShredUi.ShrinkToFit(detailText, 12);
        rewardBalanceText = TreadShredUi.CreateText(string.Empty, rootRect, new Vector2(column, 8f),
            new Vector2(430f, 22f), 15, rewardFont);
        rewardBalanceText.color = TreadShredUi.DetailColor;
        TreadShredUi.ShrinkToFit(rewardBalanceText, 11);

        rewardButton = TreadShredUi.CreateButton(action, rootRect, new Vector2(column, -50f), new Vector2(420f, 72f), 22,
            rewardFont, onTap);
        TreadShredUi.ShrinkToFit(rewardButton.GetComponentInChildren<Text>(), 14);
        if (offer == GemOffer.Overdrive && TreadShredBoosts.Current.OverdriveActive)
        {
            rewardUsedThisScreen = true;
            ShowOverdriveActive(0);
        }
        else
        {
            RefreshOfferControls(null);
            TreadShredAnalytics.Log(GameEvents.OfferShown(OfferName(offer), TreadShredStore.Ensure().Wallet.Balance));
        }

        BuildResultExtras();
    }

    private RectTransform CreateOfferCard()
    {
        if (rewardedActionPanel != null || VictoryofFail == null)
            return null;

        rewardUsedThisScreen = false;
        rewardFont = TreadShredUi.FindFont(VictoryofFail);
        var rootRect = TreadShredUi.CreateRect("TreadShredOffer", (RectTransform)VictoryofFail.transform,
            new Vector2(0f, -18f), new Vector2(760f, 196f),
            typeof(RectTransform), typeof(Image), typeof(Outline));
        rewardedActionPanel = rootRect.gameObject;
        TreadShredUi.StylePanel(rewardedActionPanel);
        return rootRect;
    }

    private void BuildUpgradeOfferPanel(UpgradeTrack track)
    {
        var rootRect = CreateOfferCard();
        if (rootRect == null)
            return;
        upgradeCardTrack = track;
        var store = TreadShredStore.Ensure();
        var progression = TreadShredProgress.Ensure().Progression;
        cardShop = new UpgradePurchase(progression, store.Wallet, store.Purchases,
            (upgraded, quote) => RefreshUpgradeCard(ProgressionLabels.Track(upgraded) + " UPGRADED TO LEVEL " + progression.Level(upgraded)),
            RefreshOfferControls);

        TreadShredSalesClip.Create(rootRect, new Vector2(-222f, 0f), new Vector2(284f, 160f),
            SalesPitches.ForTrack(track), rewardFont, OpenUpgradeSalesScreen);

        const float column = 150f;
        TreadShredUi.CreateText("UPGRADE " + ProgressionLabels.Track(track), rootRect, new Vector2(column, 70f),
            new Vector2(430f, 34f), 26, rewardFont).color = TreadShredUi.TitleColor;
        cardPreviewText = TreadShredUi.CreateText(string.Empty, rootRect, new Vector2(column, 36f), new Vector2(430f, 24f), 17, rewardFont);
        cardPreviewText.color = Color.white;
        TreadShredUi.ShrinkToFit(cardPreviewText, 12);
        rewardBalanceText = TreadShredUi.CreateText(string.Empty, rootRect, new Vector2(column, 8f), new Vector2(430f, 22f), 15, rewardFont);
        TreadShredUi.ShrinkToFit(rewardBalanceText, 11);

        rewardButton = TreadShredUi.CreateButton(string.Empty, rootRect, new Vector2(90f, -50f), new Vector2(300f, 72f), 22,
            rewardFont, UpgradeFromCard);
        TreadShredUi.ShrinkToFit(rewardButton.GetComponentInChildren<Text>(), 14);
        cardUndoButton = TreadShredUi.CreateButton(ProgressionLabels.UndoShort, rootRect, new Vector2(312f, -50f),
            new Vector2(120f, 72f), 22, rewardFont, UndoCardUpgrade);
        progression.Changed += RefreshCardOnProgress;
        RefreshUpgradeCard(null);
        TreadShredAnalytics.Log(GameEvents.OfferShown("upgrade_" + track.ToString().ToLowerInvariant(), store.Wallet.Balance));
        BuildResultExtras();
    }

    private void UpgradeFromCard()
    {
        var track = upgradeCardTrack.Value;
        var progression = TreadShredProgress.Ensure().Progression;
        var quote = progression.Quote(track);
        var balance = TreadShredStore.Ensure().Wallet.Balance;
        if (UpgradePurchase.Checkout(quote, balance) != UpgradeCheckout.ConfirmGems)
        {
            cardShop.Buy(track);
            return;
        }
        TreadShredConfirmDialog.Show(ProgressionLabels.UpgradeConfirmation(track, progression.NextLevel(track), quote, balance),
            rewardFont, () => cardShop.Buy(track));
    }

    private void UndoCardUpgrade()
    {
        var receipt = cardShop.LastUpgrade;
        RefreshUpgradeCard(receipt.HasValue && cardShop.Undo() ? ProgressionLabels.Undone(receipt.Value) : null);
    }

    private void RefreshCardOnProgress() => RefreshUpgradeCard(null);

    private void RefreshUpgradeCard(string status)
    {
        if (rewardButton == null || !upgradeCardTrack.HasValue)
            return;
        var track = upgradeCardTrack.Value;
        var progression = TreadShredProgress.Ensure().Progression;
        var store = TreadShredStore.Ensure();
        TreadShredUi.SetLabel(rewardButton, TreadShredUpgradePanel.PricedLabel(track, false));
        rewardButton.interactable = !store.PurchaseInProgress;
        cardPreviewText.text = ProgressionLabels.Preview(track, progression.Level(track));
        rewardBalanceText.text = status ?? OfferLabels.OverdriveStatus(0);
        rewardBalanceText.color = status == null ? TreadShredUi.TitleColor : TreadShredUi.DetailColor;
        cardUndoButton.gameObject.SetActive(cardShop.CanUndo);
    }

    private void OpenUpgradeSalesScreen()
    {
        var track = upgradeCardTrack.Value;
        TreadShredSalesScreen.Show(SalesPitches.ForTrack(track), rewardFont, rewardButton.GetComponentInChildren<Text>().text,
            cardPreviewText.text, rewardButton.interactable, UpgradeFromCard);
    }

    private void BuildResultExtras()
    {
        if (rewardFont == null)
            rewardFont = TreadShredUi.FindFont(VictoryofFail);
        var reward = TreadShredProgress.Ensure().LastReward;
        if (reward.HasValue)
            TreadShredUi.CreateText("EARNED: " + ProgressionLabels.Reward(reward.Value), (RectTransform)VictoryofFail.transform,
                new Vector2(0f, 104f), new Vector2(900f, 32f), 22, rewardFont).color = TreadShredUi.TitleColor;

        TreadShredUi.CreateButton(ProgressionLabels.UpgradesButton, (RectTransform)VictoryofFail.transform,
            new Vector2(-530f, -18f), new Vector2(280f, 80f), 24, rewardFont, () => TreadShredUpgradePanel.Show(rewardFont));
        TreadShredStore.Ensure().Wallet.BalanceChanged += OnBalanceChanged;

        if (TreadShredLeaderboard.Available)
        {
            var board = TreadShredUi.CreateButton(LeaderboardRules.Title, (RectTransform)VictoryofFail.transform,
                new Vector2(530f, -18f), new Vector2(280f, 80f), 24, rewardFont,
                () => TreadShredLeaderboardPanel.OpenFrom(rewardFont));
            TreadShredUi.ShrinkToFit(board.GetComponentInChildren<Text>(), 16);
            TreadShredLeaderboard.RequestRank(rank =>
            {
                if (board != null)
                    TreadShredUi.SetLabel(board, LeaderboardRules.ButtonLabel(rank));
            });
        }

        var results = (RectTransform)VictoryofFail.transform;
        TreadShredUi.CreateText(ScoreRules.ScoreLine(lastMission.RunScore), results, new Vector2(-240f, 150f),
            new Vector2(460f, 32f), 22, rewardFont).color = Color.white;
        TreadShredUi.CreateText(ScoreRules.HighScoreLine(TreadShredScores.HighScore, newHighScore), results,
            new Vector2(240f, 150f), new Vector2(460f, 32f), 22, rewardFont).color =
            newHighScore ? TreadShredUi.TitleColor : Color.white;
    }

    private void ConfirmThen(GemOffer offer, System.Action redeem)
    {
        if (rewardUsedThisScreen)
            return;

        var store = TreadShredStore.Ensure();
        if (!OfferLabels.NeedsConfirmation(store.PlanFor(offer)))
        {
            redeem();
            return;
        }
        TreadShredConfirmDialog.Show(OfferLabels.Confirmation(offer, store.Wallet.Balance), rewardFont, redeem);
    }

    private void RelabelFreeRetry()
    {
        var labels = CanvasGame != null
            ? CanvasGame.GetComponentsInChildren<Text>(true)
            : FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var label in labels)
        {
            if (label.text == OfferLabels.SceneRetryLabel)
                label.text = OfferLabels.Retry;
        }
    }

    private static void TankLost()
    {
        TreadShredReviewPrompt.MissionEnded(false);
        TreadShredOverdriveBadge.Hide();
    }

    private void ArrangeRetry(bool won)
    {
        var retry = VictoryofFail.transform.Find("ButtonRetry") as RectTransform;
        if (retry == null)
        {
            Debug.LogWarning("[Results] ButtonRetry not found; retry left as the scene has it.");
            return;
        }
        if (won)
        {
            retry.gameObject.SetActive(false);
            PlaceAcross(VictoryofFail.transform.Find("ButtonMenu"), 1f / 3f);
            PlaceAcross(VictoryObj.transform.Find("ButtonNext"), 2f / 3f);
            HideDividers(VictoryObj.transform.Find("CommandStrip"));
            return;
        }
        var caption = TreadShredUi.CreateText(OfferLabels.RetryCaptionFor(TreadShredScores.Run.Resumable), retry,
            new Vector2(0f, 104f), new Vector2(460f, 36f), 26, rewardFont);
        caption.color = TreadShredUi.TitleColor;
        caption.raycastTarget = false;
    }

    private static void PlaceAcross(Transform button, float x)
    {
        if (!(button is RectTransform rect))
            return;
        rect.anchorMin = new Vector2(x, rect.anchorMin.y);
        rect.anchorMax = new Vector2(x, rect.anchorMax.y);
    }

    private static void HideDividers(Transform strip)
    {
        if (strip == null)
            return;
        foreach (RectTransform part in strip)
        {
            if (part.rect.width <= 12f && part.rect.height > part.rect.width * 4f)
                part.gameObject.SetActive(false);
        }
    }

    private void OnBalanceChanged(int balance) => RefreshOfferControls(null);

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            PlayerPrefs.Save();
    }

    private void OnDestroy()
    {
        if (TreadShredStore.Instance != null)
            TreadShredStore.Instance.Wallet.BalanceChanged -= OnBalanceChanged;
        if (cardShop == null)
            return;
        foreach (var receipt in cardShop.Kept)
            TreadShredUpgradePanel.LogPurchase(receipt);
        cardShop.Release();
        if (TreadShredProgress.Instance != null)
            TreadShredProgress.Instance.Progression.Changed -= RefreshCardOnProgress;
    }

    private void OpenSalesScreen(UnityEngine.Events.UnityAction onTap)
    {
        TreadShredSalesScreen.Show(SalesPitches.ForOffer(activeOffer), rewardFont,
            rewardButton.GetComponentInChildren<Text>().text, rewardBalanceText.text,
            rewardButton.interactable && !rewardUsedThisScreen, onTap);
    }

    internal Button OfferButton => rewardButton;

    private void RefreshOfferControls(string status)
    {
        if (upgradeCardTrack.HasValue)
        {
            RefreshUpgradeCard(status);
            return;
        }
        if (rewardButton == null || rewardUsedThisScreen)
            return;

        var store = TreadShredStore.Ensure();
        var plan = store.PlanFor(activeOffer);
        var price = plan.CanSpendNow ? null : store.PriceFor(plan.PackToBuy);
        TreadShredUi.SetLabel(rewardButton, OfferLabels.ActionButton(activeOfferAction, plan, price));
        rewardBalanceText.text = status ?? OfferLabels.BalanceLine(store.Wallet.Balance, plan);
        rewardButton.interactable = !store.PurchaseInProgress;
    }

    private void RedeemArmoredRedeploy()
    {
        if (rewardUsedThisScreen)
            return;

        var packBought = !TreadShredStore.Ensure().PlanFor(GemOffer.ArmoredRedeploy).CanSpendNow;
        TreadShredStore.Ensure().RedeemOffer(GemOffer.ArmoredRedeploy, () =>
        {
            rewardUsedThisScreen = true;
            TreadShredAnalytics.Log(GameEvents.OfferAccepted(OfferName(GemOffer.ArmoredRedeploy), GemCatalog.Cost(GemOffer.ArmoredRedeploy), packBought));
            TreadShredBoosts.Current.ArmRedeploy();
            TreadShredScores.Run.ResumeAfterRedeploy();
            ReloadCurrentMission();
        }, RefreshOfferControls);
    }

    private void RedeemOverdrive()
    {
        if (rewardUsedThisScreen)
            return;

        var packBought = !TreadShredStore.Ensure().PlanFor(GemOffer.Overdrive).CanSpendNow;
        TreadShredStore.Ensure().RedeemOffer(GemOffer.Overdrive, () =>
        {
            rewardUsedThisScreen = true;
            TreadShredAnalytics.Log(GameEvents.OfferAccepted(OfferName(GemOffer.Overdrive), GemCatalog.Cost(GemOffer.Overdrive), packBought));
            TreadShredProgress.Ensure().Progression.AddSupply(TreadShred.Progression.SupplyTrack.Overdrive);
            ShowOverdriveActive(GemCatalog.Cost(GemOffer.Overdrive));
        }, RefreshOfferControls);
    }

    private void ShowOverdriveActive(int gemsSpent)
    {
        rewardButton.interactable = false;
        rewardButton.gameObject.SetActive(false);
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        var line = rewardBalanceText.rectTransform;
        line.anchoredPosition = new Vector2(150f, -46f);
        line.sizeDelta = new Vector2(430f, 60f);
        rewardBalanceText.fontSize = 24;
        rewardBalanceText.text = OfferLabels.OverdriveStatus(gemsSpent);
        rewardBalanceText.color = TreadShredUi.TitleColor;
    }

    private static string OfferName(GemOffer offer)
    {
        return offer == GemOffer.ArmoredRedeploy ? "armored_redeploy" : "overdrive";
    }

    private static void LogMissionStart()
    {
        var mission = TreadShredProgress.CurrentMission();
        if (mission > 0)
            TreadShredAnalytics.Log(GameEvents.MissionStart(mission, TreadShredProgress.Ensure().SelectedTier.ToString().ToLowerInvariant()));
    }

    private static void LogMissionEnd(MissionReward? reward, bool won)
    {
        var mission = TreadShredProgress.CurrentMission();
        if (mission > 0)
            TreadShredAnalytics.Log(GameEvents.MissionEnd(mission, TreadShredProgress.Ensure().SelectedTier.ToString().ToLowerInvariant(),
                won, Time.timeSinceLevelLoad, reward.HasValue ? reward.Value.Coins : 0));
    }

    private void ReloadCurrentMission()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public bool isrung;

    public void Rung(HapticPulse pulse = HapticPulse.Kill)
    {
        TreadShredHaptics.Pulse(pulse, !isrung);
    }



}
