using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TreadShredFrameRate
{
    private static bool registered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Configure()
    {
        if (!Application.isBatchMode)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 60f;
            Time.maximumDeltaTime = 0.05f;
        }
        if (registered)
            return;
        registered = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "Start")
        {
            ReplaceScrollMask();
            return;
        }
        IsolateCombatHud();
    }

    private static void ReplaceScrollMask()
    {
        var scrollRects = Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (var i = 0; i < scrollRects.Length; i++)
        {
            var mask = scrollRects[i].GetComponent<Mask>();
            if (mask == null)
                continue;
            var target = mask.gameObject;
            mask.enabled = false;
            Object.Destroy(mask);
            if (target.GetComponent<RectMask2D>() == null)
                target.AddComponent<RectMask2D>();
        }
    }

    private static void IsolateCombatHud()
    {
        var joystick = Object.FindFirstObjectByType<Joystick>(FindObjectsInactive.Include);
        if (joystick != null)
        {
            if (joystick.GetComponent<Canvas>() == null)
                joystick.gameObject.AddComponent<Canvas>();
            if (joystick.GetComponent<GraphicRaycaster>() == null)
                joystick.gameObject.AddComponent<GraphicRaycaster>();
        }

        var hud = GameObject.Find("Canvas");
        if (hud != null && hud.transform.childCount > 5)
        {
            var scoreRoot = hud.transform.GetChild(5).gameObject;
            if (scoreRoot.GetComponent<Canvas>() == null)
                scoreRoot.AddComponent<Canvas>();
        }
    }
}
