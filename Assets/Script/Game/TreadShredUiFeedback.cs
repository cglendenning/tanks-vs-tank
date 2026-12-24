using TreadShred.Progression;
using UnityEngine;

public static class TreadShredUiFeedback
{
    private const int SampleRate = 44100;
    private const float ClipDurationSeconds = 0.168f;
    private const float TapVolume = 0.78f;

    private static AudioClip gunCockClip;
    private static AudioSource uiAudioSource;

    public static void PlayButtonTap()
    {
        if (!Application.isPlaying || Application.isBatchMode)
            return;

        var vibrationEnabled = PlayerPrefs.GetFloat("Vibrate", 0f) == 0f;
        TreadShredHaptics.Pulse(HapticPulse.Tap, vibrationEnabled);

        if (PlayerPrefs.GetFloat("Sound", 0f) != 0f)
            return;

        var source = EnsureAudioSource();
        if (source == null)
            return;

        source.pitch = Random.Range(0.97f, 1.03f);
        source.PlayOneShot(EnsureGunCockClip(), TapVolume);
    }

    private static AudioSource EnsureAudioSource()
    {
        if (uiAudioSource != null)
            return uiAudioSource;

        var host = new GameObject("TreadShredUiAudio");
        Object.DontDestroyOnLoad(host);
        host.hideFlags = HideFlags.HideAndDontSave;
        uiAudioSource = host.AddComponent<AudioSource>();
        uiAudioSource.playOnAwake = false;
        uiAudioSource.loop = false;
        uiAudioSource.spatialBlend = 0f;
        uiAudioSource.ignoreListenerPause = true;
        return uiAudioSource;
    }

    public static AudioClip EnsureGunCockClip()
    {
        if (gunCockClip != null)
            return gunCockClip;

        var sampleCount = Mathf.CeilToInt(SampleRate * ClipDurationSeconds);
        var samples = new float[sampleCount];
        uint state = 0x5EED1987u;
        float lp1 = 0f;
        float lp2 = 0f;

        for (var i = 0; i < sampleCount; i++)
        {
            var t = i / (float)SampleRate;
            state = state * 1664525u + 1013904223u;
            var white = ((state >> 8) * (1f / 8388608f)) - 1f;
            lp1 += 0.36f * (white - lp1);
            lp2 += 0.11f * (lp1 - lp2);
            var steelNoise = lp1 - lp2;

            var value = 0f;

            if (t < 0.056f)
            {
                var env = Mathf.Exp(-t * 58f) * Mathf.Clamp01(t / 0.0018f);
                var ratchet = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 195f * t);
                var metallic = Mathf.Sin(2f * Mathf.PI * 2650f * t) * 0.34f
                    + Mathf.Sin(2f * Mathf.PI * 4180f * t) * 0.24f
                    + Mathf.Sin(2f * Mathf.PI * 6350f * t) * 0.16f;
                var transient = Mathf.Exp(-t * 280f) * Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.45f;
                value += (steelNoise * 1.15f * ratchet + metallic + transient) * env * 0.78f;
            }

            if (t >= 0.076f)
            {
                var dt = t - 0.076f;
                var env = Mathf.Exp(-dt * 42f) * Mathf.Clamp01(dt / 0.0012f);
                var breechThud = Mathf.Exp(-dt * 95f) * Mathf.Sin(2f * Mathf.PI * (210f - dt * 1100f) * dt) * 0.62f;
                var lockRing = Mathf.Sin(2f * Mathf.PI * 1540f * dt) * 0.32f
                    + Mathf.Sin(2f * Mathf.PI * 3260f * dt) * 0.28f
                    + Mathf.Sin(2f * Mathf.PI * 5420f * dt) * 0.18f;
                var latchSnap = Mathf.Exp(-dt * 240f) * white * 0.55f;
                value += (steelNoise * 0.95f + lockRing + breechThud + latchSnap) * env * 0.96f;
            }

            samples[i] = Mathf.Clamp((float)System.Math.Tanh(value * 1.45f), -0.98f, 0.98f);
        }

        gunCockClip = AudioClip.Create("TreadShredGunCockTap", sampleCount, 1, SampleRate, false);
        gunCockClip.SetData(samples, 0);
        return gunCockClip;
    }
}
