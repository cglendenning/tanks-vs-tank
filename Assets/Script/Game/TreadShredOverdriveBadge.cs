using System.Collections.Generic;
using TreadShred.Economy;
using UnityEngine;

public static class TreadShredOverdriveBadge
{
    private const float TopY = 430f;
    private const float CornerInset = 30f;
    private const float StackTop = 130f;
    private const float StackLine = 36f;

    private static GameObject badge;
    private static GameObject upgrades;

    public static void Show(Font font)
    {
        Clear(ref badge);
        var root = TreadShredUi.CreateOverlay("TreadShredOverdriveBadge", 5, receivesTaps: false);
        TreadShredUi.CreateText(OfferLabels.OverdriveActive, root, new Vector2(0f, TopY), new Vector2(520f, 56f), 32, font)
            .color = TreadShredUi.AccentColor;
        badge = root.gameObject;
    }

    public static void ShowUpgrades(Font font, IReadOnlyList<string> lines)
    {
        Clear(ref upgrades);
        if (lines.Count == 0)
            return;
        var root = TreadShredUi.CreateOverlay("TreadShredUpgradeBadge", 5, receivesTaps: false);
        for (var i = 0; i < lines.Count; i++)
        {
            var text = TreadShredUi.CreateText(lines[i], root, Vector2.zero, new Vector2(420f, 34f), 24, font);
            text.alignment = TextAnchor.MiddleRight;
            text.color = Color.white;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-CornerInset, -StackTop - i * StackLine);
        }
        upgrades = root.gameObject;
    }

    public static void SetVisible(bool visible)
    {
        if (badge != null)
            badge.SetActive(visible);
        if (upgrades != null)
            upgrades.SetActive(visible);
    }

    public static void Hide()
    {
        Clear(ref badge);
        Clear(ref upgrades);
    }

    private static void Clear(ref GameObject line)
    {
        if (line != null)
            Object.Destroy(line);
        line = null;
    }
}
