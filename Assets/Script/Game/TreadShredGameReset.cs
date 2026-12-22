using System.Collections.Generic;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;

public static class TreadShredGameReset
{
    private static readonly string[] LegacyKeys = { "OpenLv", "CountKill", "intro", "Sound", "Music", "Vibrate", "Camera", "CameraView" };

    public static IEnumerable<string> ErasedKeys()
    {
        yield return PlayerPrefsProgressionStore.Key;
        yield return PlayerPrefsWalletStore.Key;
        yield return TreadShredProgress.TierKey;
        yield return TreadShredProgress.PromotionKey;
        yield return TreadShredCampaign.ClearedKey;
        yield return CombatBoosts.RedeployKey;
        yield return CombatBoosts.OverdriveKey;
        yield return CombatBoosts.OverdriveLostKey;
        yield return TreadShredFirstMinute.InstantStartUsedKey;
        yield return TreadShredFirstMinute.PreviewMissionOneClearedKey;
        yield return TreadShredReviewPrompt.StateKey;
        yield return TreadShredAttribution.AppleAdsCheckedKey;
        foreach (var key in LegacyKeys)
            yield return key;
        for (var mission = 1; mission <= Campaign.MissionTotal; mission++)
        {
            yield return "Lv" + mission;
            yield return "Lvs" + mission;
        }
    }

    public static void EraseEverything()
    {
        foreach (var key in ErasedKeys())
            PlayerPrefs.DeleteKey(key);
        PlayerPrefs.Save();
        TreadShredCloudSave.ResetSave();
        var progress = TreadShredProgress.Ensure();
        progress.Progression.Replace(new ProgressionState());
        progress.SelectTier(DifficultyTier.Recruit);
        var wallet = TreadShredStore.Ensure().Wallet;
        wallet.Replace(new WalletState());
        wallet.GrantStarterIfNeeded();
        TreadShredFirstMinute.ForgetLaunch();
        Debug.Log("[Reset] the game was reset to a fresh install");
    }
}
