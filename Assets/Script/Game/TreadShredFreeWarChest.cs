using System;
using TreadShred.Analytics;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TreadShredFreeWarChest
{
    private const string HudName = "TreadShredFreeWarChestHud";

    internal static readonly WarChestArrivals arrivals = new WarChestArrivals((min, max) => UnityEngine.Random.Range(min, max + 1));
    private static Font hudFont;

    public static bool ArrivalsEnabled { get; set; } = true;

    public static bool Armed { get; private set; }

    public static bool Active { get; private set; }

    public static bool ResultScreen(RectTransform screen, Font font)
    {
        if (TreadShredAskFreeStart.MissionAskFree)
            return false;
        var store = TreadShredStore.Ensure();
        if (!ArrivalsEnabled || Armed || Active || !store.WarChestOnSale ||
            UnityEngine.Object.FindFirstObjectByType<TreadShredWarChestOffer>() != null || !arrivals.ScreenShown())
            return false;
        Button button = null;
        button = TreadShredUi.CreateButton(WarChest.FreeButton, screen, new Vector2(-530f, -92f), new Vector2(280f, 64f), 22, font, () =>
        {
            Arm(font);
            TreadShredUi.SetLabel(button, WarChest.ArmedLabel);
            button.interactable = false;
        });
        TreadShredUi.StylePrimary(button);
        TreadShredUi.ShrinkToFit(button.GetComponentInChildren<Text>(), 16);
        button.gameObject.AddComponent<TreadShredWarChestButtonWatcher>();
        TreadShredAnalytics.Log(GameEvents.OfferShown("war_chest_free_mission", store.Wallet.Balance));
        return true;
    }

    public static void Arm(Font font)
    {
        if (Armed || Active)
            return;
        Armed = true;
        hudFont = font;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TreadShredAnalytics.Log(GameEvents.OfferAccepted("war_chest_free_mission", 0, false));
    }

    public static bool MissionOver(Font font)
    {
        if (!Active)
            return false;
        End();
        TreadShredWarChestOffer.ShowAfterTestDrive(font, () => { });
        return true;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Active)
        {
            End();
            return;
        }
        if (!scene.name.StartsWith("Lv", StringComparison.Ordinal) || TreadShredTestDrive.Active)
            return;
        if (!TreadShredStore.Ensure().WarChestOnSale)
        {
            End();
            return;
        }
        Armed = false;
        Active = true;
        TreadShredProgress.Ensure().Progression.StartTestDrive();
        var hud = TreadShredUi.CreateOverlay(HudName, 60, false);
        TreadShredUi.CreateText(WarChest.FreeNote, hud, new Vector2(0f, 360f), new Vector2(760f, 52f), 36, hudFont).color =
            TreadShredUi.AccentColor;
    }

    internal static void End()
    {
        Armed = false;
        Active = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        TreadShredProgress.Ensure().Progression.EndTestDrive();
        var hud = GameObject.Find(HudName);
        if (hud != null)
            UnityEngine.Object.Destroy(hud);
    }
}
