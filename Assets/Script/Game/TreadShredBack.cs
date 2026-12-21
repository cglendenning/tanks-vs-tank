using System;
using TreadShred.Progression;
using UnityEngine;

public sealed class TreadShredBack : MonoBehaviour
{
    private static readonly BackStack stack = new BackStack();

    public static void Opened(object panel, Action close) => stack.Opened(panel, close);

    public static void Closed(object panel) => stack.Closed(panel);

    public static bool Press() => stack.Back();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Listen()
    {
        var host = new GameObject("TreadShredBack");
        DontDestroyOnLoad(host);
        host.AddComponent<TreadShredBack>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            Press();
    }
}
