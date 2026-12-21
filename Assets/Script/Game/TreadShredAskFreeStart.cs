using TreadShred.Progression;
using UnityEngine;

public static class TreadShredAskFreeStart
{
    internal static bool editorPreview;
    private static bool missionAskFree;

    private static bool Applies => !TreadShredStoreCaptureMode.IsInstalled && (!Application.isEditor || editorPreview);

    public static bool InProgress
    {
        get
        {
            if (!Applies)
                return false;
            var progression = TreadShredProgress.Ensure().Progression;
            return progression == null || AskFreeStart.InProgress(progression);
        }
    }

    public static bool MissionAskFree => Applies && missionAskFree;

    public static void BeginMission() => missionAskFree = InProgress;
}
