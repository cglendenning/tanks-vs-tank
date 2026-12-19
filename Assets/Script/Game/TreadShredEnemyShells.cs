using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TreadShredEnemyShells
{
    private static readonly List<GameObject> fired = new List<GameObject>();
    private static bool sceneHookRegistered;

    public static int InFlight
    {
        get
        {
            Compact();
            return fired.Count;
        }
    }

    public static void Fired(GameObject shell)
    {
        EnsureSceneHook();
        Compact();
        fired.Add(shell);
    }

    public static int Clear()
    {
        var cleared = 0;
        for (var i = 0; i < fired.Count; i++)
        {
            var shell = fired[i];
            if (shell == null)
                continue;
            Object.Destroy(shell);
            cleared++;
        }
        fired.Clear();
        return cleared;
    }

    private static void Compact()
    {
        var write = 0;
        for (var read = 0; read < fired.Count; read++)
        {
            var shell = fired[read];
            if (shell != null)
                fired[write++] = shell;
        }
        if (write < fired.Count)
            fired.RemoveRange(write, fired.Count - write);
    }

    private static void EnsureSceneHook()
    {
        if (sceneHookRegistered)
            return;
        sceneHookRegistered = true;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private static void OnSceneUnloaded(Scene _)
    {
        fired.Clear();
    }
}
