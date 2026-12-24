using System;
using System.Runtime.InteropServices;
using TreadShred.Progression;
using UnityEngine;

public static class TreadShredHaptics
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int TreadShredHapticsSupported();
    [DllImport("__Internal")] private static extern void TreadShredHapticsPulse(int pulse);
#elif UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject vibrator;
    private static int sdkInt;
    private static bool hasAmplitudeControl;
    private static AndroidJavaObject hitEffect;
    private static AndroidJavaObject killEffect;
    private static AndroidJavaObject tapEffect;
#endif

    private static bool? supported;

    public static bool DeviceCanVibrate
    {
        get
        {
            if (!supported.HasValue)
                supported = Detect();
            return supported.Value;
        }
    }

    public static void Pulse(HapticPulse pulse, bool vibrationOn)
    {
        if (!HapticsRules.ShouldPulse(vibrationOn, DeviceCanVibrate))
            return;
        try
        {
            Play(pulse);
        }
        catch (Exception error)
        {
            Debug.LogWarning("[Haptics] pulse failed: " + error.Message);
        }
    }

    private static bool Detect()
    {
        try
        {
#if UNITY_IOS && !UNITY_EDITOR
            return TreadShredHapticsSupported() != 0;
#elif UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (vibrator == null || !vibrator.Call<bool>("hasVibrator"))
                return false;
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                sdkInt = version.GetStatic<int>("SDK_INT");
            if (sdkInt >= 26)
            {
                hasAmplitudeControl = vibrator.Call<bool>("hasAmplitudeControl");
                using (var effects = new AndroidJavaClass("android.os.VibrationEffect"))
                {
                    hitEffect = CreateEffect(effects, HapticPulse.Hit);
                    killEffect = CreateEffect(effects, HapticPulse.Kill);
                    tapEffect = CreateEffect(effects, HapticPulse.Tap);
                }
            }
            return true;
#else
            return false;
#endif
        }
        catch (Exception error)
        {
            Debug.LogWarning("[Haptics] capability check failed: " + error.Message);
            return false;
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject CreateEffect(AndroidJavaClass effects, HapticPulse pulse)
    {
        var milliseconds = HapticsRules.AndroidMilliseconds(pulse);
        var amplitude = hasAmplitudeControl ? HapticsRules.AndroidAmplitude(pulse) : -1;
        return effects.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, amplitude);
    }
#endif

    private static void Play(HapticPulse pulse)
    {
#if UNITY_IOS && !UNITY_EDITOR
        TreadShredHapticsPulse((int)pulse);
#elif UNITY_ANDROID && !UNITY_EDITOR
        if (sdkInt < 26)
        {
            vibrator.Call("vibrate", HapticsRules.AndroidMilliseconds(pulse));
            return;
        }
        AndroidJavaObject effect;
        if (pulse == HapticPulse.Kill)
            effect = killEffect;
        else if (pulse == HapticPulse.Tap)
            effect = tapEffect;
        else
            effect = hitEffect;
        if (effect != null)
            vibrator.Call("vibrate", effect);
#endif
    }
}
