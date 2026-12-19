using TreadShred.Progression;
using UnityEngine;
using UnityEngine.UI;

public sealed class TreadShredFirstMinuteCues : MonoBehaviour
{
    private readonly Vector3[] corners = new Vector3[4];
    private GameObject card;
    private Text moveHint;
    private RectTransform root;
    private Joystick joystick;
    private RectTransform joystickRect;
    private Canvas joystickCanvas;

    public static void Show(Font font, Joystick joystick)
    {
        var hud = GameObject.Find("Canvas");
        var hudCanvas = hud != null ? hud.GetComponent<Canvas>() : null;
        var hudOrder = hudCanvas != null ? hudCanvas.sortingOrder : 0;
        var cardRoot = TreadShredUi.CreateOverlay("TreadShredGetReady", hudOrder - 1, receivesTaps: false);
        TreadShredUi.CreateBackdrop(cardRoot, 0.72f);
        TreadShredUi.CreateText(FirstMinute.GetReady, cardRoot, new Vector2(0f, -250f), new Vector2(1500f, 170f), 140, font)
            .color = TreadShredUi.TitleColor;

        var root = TreadShredUi.CreateOverlay("TreadShredFirstMinuteCues", hudOrder + 1, receivesTaps: false);
        var cues = root.gameObject.AddComponent<TreadShredFirstMinuteCues>();
        cues.root = root;
        cues.card = cardRoot.gameObject;
        cues.joystick = joystick;
        if (joystick != null)
        {
            cues.joystickRect = (RectTransform)joystick.transform;
            cues.joystickCanvas = cues.joystickRect.GetComponentInParent<Canvas>();
        }
        cues.moveHint = TreadShredUi.CreateText(FirstMinute.MoveHint, root, Vector2.zero, new Vector2(480f, 50f), 30, font);
        cues.moveHint.color = TreadShredUi.TitleColor;
        if (joystick == null)
            cues.moveHint.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (card != null && Time.timeScale > 0f)
        {
            Destroy(card);
            card = null;
        }
        if (moveHint != null)
        {
            if (joystick == null || Mathf.Abs(joystick.Horizontal()) + Mathf.Abs(joystick.Vertical()) > 0.1f)
            {
                Destroy(moveHint.gameObject);
                moveHint = null;
            }
            else
            {
                PlaceMoveHint();
            }
        }
        if (card == null && moveHint == null)
            Destroy(gameObject);
    }

    private void PlaceMoveHint()
    {
        if (joystickRect == null)
            joystickRect = (RectTransform)joystick.transform;
        if (joystickCanvas == null)
            joystickCanvas = joystickRect.GetComponentInParent<Canvas>();
        var view = joystickCanvas != null && joystickCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? joystickCanvas.worldCamera : null;
        joystickRect.GetWorldCorners(corners);
        var top = RectTransformUtility.WorldToScreenPoint(view, (corners[1] + corners[2]) / 2f);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, top, null, out var local);
        var half = moveHint.rectTransform.sizeDelta.x / 2f;
        moveHint.rectTransform.anchoredPosition = new Vector2(Mathf.Max(local.x, -root.rect.width / 2f + half + 16f), local.y + 36f);
    }
}
