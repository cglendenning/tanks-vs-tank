using System;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.UI;

public static class TreadShredCopyFixer
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => Apply();
        Apply();
    }

    public static void Apply()
    {
        foreach (var text in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var current = text.text;
            var replaced = CommandCopy.Replace(current);
            if (!string.Equals(replaced, current, StringComparison.Ordinal))
                text.text = replaced;
        }
    }
}
