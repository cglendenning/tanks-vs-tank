using TreadShred.Progression;
using UnityEngine;

public static class TreadShredUiFeedback
{
    public static void PlayButtonTap()
    {
        if (!Application.isPlaying || Application.isBatchMode)
            return;

        var vibrationEnabled = PlayerPrefs.GetFloat("Vibrate", 0f) == 0f;
        TreadShredHaptics.Pulse(HapticPulse.Tap, vibrationEnabled);
    }
}
