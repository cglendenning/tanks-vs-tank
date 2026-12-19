using UnityEditor;
using UnityEngine;

// Keep headless/batchmode Unity runs (automated tests, builds) silent without muting macOS system audio.
[InitializeOnLoad]
internal static class BatchModeAudioMute
{
    static BatchModeAudioMute()
    {
        if (!Application.isBatchMode)
            return;

        var previous = EditorUtility.audioMasterMute;
        EditorUtility.audioMasterMute = true;
        AudioListener.volume = 0f;
        AudioListener.pause = true;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                EditorUtility.audioMasterMute = true;
                AudioListener.volume = 0f;
                AudioListener.pause = true;
            }
        };
        EditorApplication.quitting += () => EditorUtility.audioMasterMute = previous;
    }
}
