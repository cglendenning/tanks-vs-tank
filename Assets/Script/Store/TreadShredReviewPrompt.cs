using System;
using System.Collections;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class TreadShredReviewPrompt : MonoBehaviour
{
    internal const string StateKey = "TreadShredReviewPrompt";

    private sealed class PlayerPrefsStore : IReviewPromptStore
    {
        public ReviewPromptState Load()
        {
            var json = PlayerPrefs.GetString(StateKey, string.Empty);
            return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<ReviewPromptState>(json);
        }

        public void Save(ReviewPromptState state)
        {
            PlayerPrefs.SetString(StateKey, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }
    }

    private static TreadShredReviewPrompt instance;
    private ReviewPrompt prompt;
    private bool missionRunning;

    private static TreadShredReviewPrompt Ensure()
    {
        if (instance != null)
            return instance;
        var host = new GameObject("Tread Shred Review Prompt");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<TreadShredReviewPrompt>();
        instance.prompt = new ReviewPrompt(new PlayerPrefsStore());
        return instance;
    }

    public static void MissionStarted()
    {
        var self = Ensure();
        self.prompt.MissionPlayed(DateTime.Now);
        self.missionRunning = true;
    }

    public static void MissionEnded(bool won)
    {
        var self = Ensure();
        if (!self.missionRunning)
            return;
        self.missionRunning = false;
        self.prompt.MissionEnded(won);
    }

    public static void VictoryScreenOpened()
    {
        var self = Ensure();
        self.StartCoroutine(self.AskAfterDelay(SceneManager.GetActiveScene().handle));
    }

    public static void OpenWriteReviewPage()
    {
#if UNITY_ANDROID
        Application.OpenURL(ReviewRules.AndroidStoreUrl);
#else
        Application.OpenURL(ReviewRules.IosWriteReviewUrl);
#endif
    }

    private void Update()
    {
        if (missionRunning)
            prompt.AddActiveTime(Time.deltaTime);
    }

    private IEnumerator AskAfterDelay(int scene)
    {
        yield return new WaitForSecondsRealtime(ReviewRules.ResultScreenDelaySeconds);
        if (SceneManager.GetActiveScene().handle != scene)
            yield break;
        if (!prompt.MayRequest(DateTime.UtcNow, Application.version, TreadShredStore.Ensure().PurchaseInProgress))
            yield break;
        prompt.RequestSent(DateTime.UtcNow, Application.version);
        RequestNativePrompt();
    }

    private static void RequestNativePrompt()
    {
#if UNITY_IOS && !UNITY_EDITOR
        if (!UnityEngine.iOS.Device.RequestStoreReview())
            Debug.LogWarning("[Review] StoreKit review request is not available on this device.");
#elif UNITY_ANDROID && !UNITY_EDITOR
        PlayReview.Request();
#else
        Debug.Log("[Review] Native review prompt requested (no store in the editor).");
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static class PlayReview
    {
        private sealed class Completed : AndroidJavaProxy
        {
            private readonly Action<AndroidJavaObject> handler;

            public Completed(Action<AndroidJavaObject> handler) : base("com.google.android.gms.tasks.OnCompleteListener")
            {
                this.handler = handler;
            }

            public void onComplete(AndroidJavaObject task) => handler(task);
        }

        public static void Request()
        {
            try
            {
                var activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");
                var manager = new AndroidJavaClass("com.google.android.play.core.review.ReviewManagerFactory")
                    .CallStatic<AndroidJavaObject>("create", activity);
                manager.Call<AndroidJavaObject>("requestReviewFlow").Call<AndroidJavaObject>("addOnCompleteListener",
                    new Completed(request =>
                    {
                        if (!request.Call<bool>("isSuccessful"))
                        {
                            Debug.LogWarning("[Review] Play In-App Review flow is not available.");
                            return;
                        }
                        manager.Call<AndroidJavaObject>("launchReviewFlow", activity, request.Call<AndroidJavaObject>("getResult"));
                    }));
            }
            catch (AndroidJavaException error)
            {
                Debug.LogError("[Review] Play In-App Review failed: " + error.Message);
            }
        }
    }
#endif
}
