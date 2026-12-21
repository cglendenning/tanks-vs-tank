using System;
using TreadShred.Analytics;
using TreadShred.Economy;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

public sealed class TreadShredAttribution : MonoBehaviour
{
    private const string ReceiverName = "TreadShredAttribution";

    private bool paused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var receiver = new GameObject(ReceiverName);
        DontDestroyOnLoad(receiver);
        receiver.AddComponent<TreadShredAttribution>();
    }

    private void Start()
    {
        Run("start", Platform.Start);
#if UNITY_IOS && !UNITY_EDITOR
        StartCoroutine(AppleAds());
#endif
    }

    public const string AppleAdsCheckedKey = "attribution_apple_ads_checked";

#if UNITY_IOS && !UNITY_EDITOR
    private System.Collections.IEnumerator AppleAds()
    {
        if (PlayerPrefs.GetInt(AppleAdsCheckedKey, 0) == 1)
            yield break;
        string token = null;
        Run("apple ads token", () => token = Platform.AppleAdsToken());
        if (string.IsNullOrEmpty(token))
            yield break;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            using (var request = new UnityEngine.Networking.UnityWebRequest(Attribution.AppleAdsEndpoint, "POST"))
            {
                request.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(token));
                request.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "text/plain");
                request.timeout = 20;
                yield return request.SendWebRequest();
                if (request.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    var acquisition = Attribution.FromAppleAds(request.downloadHandler.text);
                    if (acquisition != null)
                    {
                        Debug.Log("[Attribution] " + acquisition.Value.Source + " / " + acquisition.Value.Campaign);
                        TreadShredAnalytics.SetUserProperty(GameEvents.AcquisitionSource, acquisition.Value.Source);
                        TreadShredAnalytics.SetUserProperty(GameEvents.AcquisitionCampaign, acquisition.Value.Campaign);
                    }
                    else
                    {
                        Debug.Log("[Attribution] Apple Ads did not bring this install");
                    }
                    PlayerPrefs.SetInt(AppleAdsCheckedKey, 1);
                    PlayerPrefs.Save();
                    yield break;
                }
                Debug.LogWarning("[Attribution] Apple Ads attribution attempt " + attempt + " failed: " + request.responseCode + " " + request.error);
                if (request.responseCode != 404)
                    yield break;
            }
            yield return new WaitForSecondsRealtime(5f);
        }
    }
#endif

    private void OnApplicationPause(bool pausing)
    {
        if (pausing)
        {
            paused = true;
            return;
        }
        if (!paused)
            return;
        paused = false;
        Run("resume", Platform.Resume);
    }

    private void OnAttribution(string answer)
    {
        var parts = (answer ?? string.Empty).Split('\t');
        var acquisition = Attribution.FromTenjin(Part(parts, 0), Part(parts, 1), Part(parts, 2));
        if (acquisition == null)
        {
            Debug.Log("[Attribution] Tenjin has not attributed this install yet");
            return;
        }
        Debug.Log("[Attribution] " + acquisition.Value.Source + " / " + acquisition.Value.Campaign);
        TreadShredAnalytics.SetUserProperty(GameEvents.AcquisitionSource, acquisition.Value.Source);
        TreadShredAnalytics.SetUserProperty(GameEvents.AcquisitionCampaign, acquisition.Value.Campaign);
    }

    public static void PurchaseConfirmed(string productId, double price, string currency, string receipt)
    {
        Run("purchase " + productId, () => Platform.Purchase(productId, price, currency, receipt));
    }

    private static string Part(string[] parts, int index) => index < parts.Length ? parts[index] : string.Empty;

    private static void Run(string step, Action action)
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            Debug.LogWarning("[Attribution] " + step + " failed: " + error.Message);
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static class Platform
    {
        private static AndroidJavaClass plugin;

        private static AndroidJavaClass Plugin =>
            plugin ?? (plugin = new AndroidJavaClass("com.tgts.treadshred.TreadShredTenjin"));

        public static void Start()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                Plugin.CallStatic("start", player.GetStatic<AndroidJavaObject>("currentActivity"));
            Plugin.CallStatic("requestAttribution");
        }

        public static void Resume() => Plugin.CallStatic("connect");

        public static void Purchase(string productId, double price, string currency, string receipt)
        {
            var purchase = PurchaseReceipt.GooglePlay(receipt);
            if (purchase == null)
            {
                Debug.LogWarning("[Attribution] " + productId + " has no Google Play purchase data; Tenjin cannot verify it");
                return;
            }
            Plugin.CallStatic("transaction", productId, currency, price, purchase.Value.PurchaseData, purchase.Value.Signature);
        }
    }
#elif UNITY_IOS && !UNITY_EDITOR
    private static class Platform
    {
        private const string PurchasesKey = "attribution_purchases_usd_cents";
        private const string RegisteredKey = "attribution_skan_registered";

        [DllImport("__Internal")]
        private static extern void TreadShredUpdateConversionValue(int fineValue, string coarseValue);

        [DllImport("__Internal")]
        private static extern string TreadShredAppleAdsToken();

        public static string AppleAdsToken() => TreadShredAppleAdsToken();

        public static void Start()
        {
            if (PlayerPrefs.GetInt(RegisteredKey, 0) == 1)
                return;
            TreadShredUpdateConversionValue(0, SkanConversion.Low);
            PlayerPrefs.SetInt(RegisteredKey, 1);
            PlayerPrefs.Save();
        }

        public static void Resume()
        {
        }

        public static void Purchase(string productId, double price, string currency, string receipt)
        {
            var pack = GemCatalog.FindPack(productId);
            if (pack == null)
            {
                Debug.LogWarning("[Attribution] unknown product " + productId + "; conversion value unchanged");
                return;
            }
            var total = PlayerPrefs.GetInt(PurchasesKey, 0) + pack.UsdCents;
            PlayerPrefs.SetInt(PurchasesKey, total);
            PlayerPrefs.Save();
            TreadShredUpdateConversionValue(SkanConversion.FineValue(total), SkanConversion.CoarseValue(total));
        }
    }
#else
    private static class Platform
    {
        public static void Start()
        {
        }

        public static void Resume()
        {
        }

        public static void Purchase(string productId, double price, string currency, string receipt)
        {
        }
    }
#endif
}
