using TreadShred.Progression;
using UnityEngine;

public static class TreadShredFirstMinute
{
    public const string InstantStartUsedKey = "TreadShredInstantStartUsed";
    public const string PreviewMissionOneClearedKey = "TreadShredPreviewMissionOneCleared";

#if TREADSHRED_FIRST_MINUTE_PREVIEW
    private static readonly bool Preview = true;
#else
    private static readonly bool Preview = false;
#endif

    internal static bool editorPreview;
    private static bool launchChecked;
    private static bool firstPlay;

    public static bool FirstPlay => firstPlay;

    public static void MissionWon(int mission)
    {
        if (Preview && firstPlay && mission == FirstMinute.Mission)
        {
            PlayerPrefs.SetInt(PreviewMissionOneClearedKey, 1);
            PlayerPrefs.Save();
        }
    }

    private static bool Applies => !TreadShredStoreCaptureMode.IsInstalled && (!Application.isEditor || editorPreview);

    private static bool MissionOneCleared => Preview
        ? PlayerPrefs.GetInt(PreviewMissionOneClearedKey, 0) == 1
        : TreadShredProgress.Ensure().Progression.IsCleared(DifficultyTier.Recruit, FirstMinute.Mission);

    public static void ForgetLaunch()
    {
        launchChecked = false;
        firstPlay = false;
    }

    public static bool TakeInstantStart()
    {
        if (launchChecked || !Applies)
            return false;
        launchChecked = true;
        if (!FirstMinute.InstantStart(MissionOneCleared, PlayerPrefs.GetInt(InstantStartUsedKey, 0) == 1))
            return false;
        PlayerPrefs.SetInt(InstantStartUsedKey, 1);
        PlayerPrefs.Save();
        TreadShredProgress.Ensure().SelectTier(DifficultyTier.Recruit);
        return true;
    }

    public static bool BeginMission(int mission)
    {
        firstPlay = Applies && FirstMinute.IsFirstPlay(mission, TreadShredProgress.Ensure().SelectedTier, MissionOneCleared);
        return firstPlay;
    }
}
