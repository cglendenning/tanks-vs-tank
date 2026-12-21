using System.Collections.Generic;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TreadShredCampaign
{
    internal const string ClearedKey = "TreadShredCampaignClearedPending";

    public static void Launch(int number)
    {
        var progress = TreadShredProgress.Ensure();
        var tier = Campaign.TierOf(number);
        progress.SelectTier(tier);
        if (progress.PendingPromotion == tier && Campaign.MapOf(number) == 1)
        {
            TakePromotion();
            TreadShredPromotion.Show(tier, TreadShredUi.FindFont(GameObject.Find("Canvas")), () => Load(number));
            return;
        }
        Load(number);
    }

    public static DifficultyTier? TakePromotion()
    {
        var progress = TreadShredProgress.Ensure();
        var due = progress.PendingPromotion;
        if (due != null)
            progress.PromotionPlayed();
        return due;
    }

    public static void Next()
    {
        var number = TreadShredProgress.Ensure().CurrentNumber();
        var next = number == 0 ? null : Campaign.Next(number);
        if (next is int following)
        {
            Launch(following);
            return;
        }
        PlayerPrefs.SetInt(ClearedKey, 1);
        PlayerPrefs.Save();
        ManagerScore.EndRun();
        Time.timeScale = 1f;
        SceneManager.LoadScene("Start");
    }

    public static void ShowClearedIfDue(Font font)
    {
        if (PlayerPrefs.GetInt(ClearedKey, 0) == 0)
            return;
        PlayerPrefs.DeleteKey(ClearedKey);
        PlayerPrefs.Save();
        TreadShredNotePanel.Show(Campaign.Cleared, new List<string> { "REPLAY ANY MISSION TO RAISE YOUR HIGH SCORE" }, font);
    }

    private static void Load(int number)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("Lv" + Campaign.MapOf(number));
    }
}
