using System.Runtime.InteropServices;
using TreadShred.Progression;
using UnityEngine;

public static class TreadShredChallenge
{
    public static void ResultScreen(RectTransform screen, Font font, int score) =>
        TreadShredUi.StyleGold(TreadShredUi.CreateButton(ChallengeRules.Title, screen, new Vector2(530f, 82f), new Vector2(280f, 64f), 22, font,
            () => OpenShareSheet(ChallengeRules.Message(score))));

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void TreadShredOpenShareSheet(string message);

    private static void OpenShareSheet(string message) => TreadShredOpenShareSheet(message);
#elif UNITY_ANDROID && !UNITY_EDITOR
    private static void OpenShareSheet(string message)
    {
        try
        {
            using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
            using (var intents = new AndroidJavaClass("android.content.Intent"))
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", message).Dispose();
                using (var chooser = intents.CallStatic<AndroidJavaObject>("createChooser", intent, null))
                using (var portrait = new AndroidJavaClass("com.tgts.treadshred.TreadShredShareActivity"))
                    portrait.CallStatic("open", activity, chooser);
            }
        }
        catch (AndroidJavaException error)
        {
            Debug.LogError("[Challenge] The share sheet did not open: " + error.Message);
        }
    }
#else
    private static void OpenShareSheet(string message) => Debug.Log("[Challenge] Share sheet: " + message);
#endif
}
