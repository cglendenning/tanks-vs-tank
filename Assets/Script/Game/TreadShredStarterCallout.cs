using System;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.UI;

public sealed class TreadShredStarterCallout : MonoBehaviour
{
    private const float Swell = 0.015f;

    private Button button;
    private Text label;
    private Outline outline;
    private float phase;
    private int lastCountdownSeconds = int.MinValue;

    public static void ResultScreen(RectTransform screen, Font font, bool won)
    {
        if (!TreadShredStore.Ensure().StarterPackOnSale)
            return;
        var button = TreadShredUi.CreateButton(string.Empty, screen, new Vector2(-530f, -92f), new Vector2(280f, 64f), 22, font,
            () => TreadShredStarterOffer.OpenFromCallout(font, won));
        TreadShredUi.StylePrimary(button);
        var callout = button.gameObject.AddComponent<TreadShredStarterCallout>();
        callout.button = button;
        callout.label = button.GetComponentInChildren<Text>();
        callout.outline = button.GetComponent<Outline>();
        callout.Pulse();
    }

    private void Update() => Pulse();

    private void Pulse()
    {
        var left = TreadShredStore.Ensure().StarterPackTimeLeft;
        if (left <= TimeSpan.Zero)
        {
            Destroy(gameObject);
            return;
        }
        var seconds = Math.Max(0, (int)Math.Ceiling(left.TotalSeconds));
        if (seconds != lastCountdownSeconds)
        {
            lastCountdownSeconds = seconds;
            label.text = StarterPackPitch.CalloutLabel(left);
        }
        phase += Time.unscaledDeltaTime * StarterPackPitch.PulseRate(left);
        var swing = StarterPackPitch.PulseStrength(left) * (0.5f + 0.5f * Mathf.Sin(phase * 2f * Mathf.PI));
        button.targetGraphic.color = Color.Lerp(TreadShredUi.PrimaryFill, Color.white, swing);
        outline.effectColor = Color.Lerp(TreadShredUi.TitleColor, Color.white, swing);
        transform.localScale = Vector3.one * (1f + Swell * swing);
    }
}
