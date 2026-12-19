using System;
using TreadShred.Analytics;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class TreadShredTestDrive : MonoBehaviour
{
    private static TreadShredTestDrive instance;

    private string scene;
    private Font font;
    private SupplyStack stack;
    private Action<Font, Action> openReveal;
    private Action next;
    internal float left;
    private RectTransform hud;
    private Text clock;
    private int lastClockSeconds = int.MinValue;

    public static bool Active => instance != null;

    public static void Begin(Font font) => Begin(font, WarChest.Stack, TreadShredWarChestOffer.ShowAfterTestDrive, null);

    public static void Begin(Font font, SupplyStack stack, Action<Font, Action> reveal, Action next)
    {
        if (instance != null)
            return;
        var host = new GameObject("TreadShredTestDrive");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<TreadShredTestDrive>();
        instance.font = font;
        instance.stack = stack;
        instance.openReveal = reveal;
        instance.next = next;
        instance.scene = SceneManager.GetActiveScene().name;
        instance.left = WarChest.TestDriveSeconds;
        TreadShredProgress.Ensure().Progression.StartTestDrive(stack);
        SceneManager.sceneLoaded += instance.OnSceneLoaded;
        TreadShredAnalytics.Log(GameEvents.OfferAccepted(stack.Offer + "_test_drive", 0, false));
        Time.timeScale = 1f;
        SceneManager.LoadScene(instance.scene);
    }

    public static void Finish()
    {
        if (instance != null)
            instance.End(true);
    }

    private void OnSceneLoaded(Scene loaded, LoadSceneMode mode)
    {
        if (loaded.name != scene || hud != null)
        {
            End(false);
            return;
        }
        hud = TreadShredUi.CreateOverlay("TreadShredTestDriveHud", 60, false);
        lastClockSeconds = Math.Max(0, (int)Math.Ceiling(left));
        clock = TreadShredUi.CreateText(WarChest.TestDriveClock(left), hud, new Vector2(0f, 360f), new Vector2(620f, 52f), 40, font);
        clock.color = TreadShredUi.AccentColor;
        TreadShredUi.CreateText(stack.TestDriveNote, hud, new Vector2(0f, 318f), new Vector2(620f, 30f), 24, font).color =
            TreadShredUi.TitleColor;
    }

    private void Update()
    {
        if (hud == null)
            return;
        left -= Time.deltaTime;
        var seconds = Math.Max(0, (int)Math.Ceiling(left));
        if (seconds != lastClockSeconds)
        {
            lastClockSeconds = seconds;
            clock.text = WarChest.TestDriveClock(left);
        }
        if (left <= 0f)
            End(true);
    }

    private void End(bool reveal)
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        TreadShredProgress.Ensure().Progression.EndTestDrive();
        if (instance == this)
            instance = null;
        if (hud != null)
            Destroy(hud.gameObject);
        if (reveal)
        {
            Time.timeScale = 0f;
            var mission = scene;
            var then = next;
            openReveal(font, () =>
            {
                Time.timeScale = 1f;
                if (then != null)
                    then();
                else
                    SceneManager.LoadScene(mission);
            });
        }
        Destroy(gameObject);
    }
}
