using TreadShred.Progression;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class TreadShredSalesScreen : MonoBehaviour
{
    private const int SortingOrder = 130;

    public static TreadShredSalesScreen Show(SaleItem item, Font font, string buttonLabel, string detail, bool canBuy,
        UnityAction buy) => ShowWithDecline(item, font, buttonLabel, detail, canBuy, buy, "BACK", null);

    public static TreadShredSalesScreen ShowWithDecline(SaleItem item, Font font, string buttonLabel, string detail, bool canBuy,
        UnityAction buy, string closeLabel, UnityAction closed)
    {
        var root = TreadShredUi.CreateOverlay("TreadShredSales", SortingOrder);
        var screen = root.gameObject.AddComponent<TreadShredSalesScreen>();
        screen.closed = closed;
        screen.Build(root, item, font, buttonLabel, detail, canBuy, buy, closeLabel);
        return screen;
    }

    private UnityAction closed;

    private void Build(RectTransform root, SaleItem item, Font font, string buttonLabel, string detail, bool canBuy,
        UnityAction buy, string closeLabel)
    {
        var backdrop = TreadShredUi.CreateBackdrop(root, 0.96f);
        var pitch = SalesPitches.For(item);

        TreadShredUi.CreateText(pitch.Title, backdrop, new Vector2(0f, 420f), new Vector2(1200f, 90f), 72, font)
            .color = TreadShredUi.TitleColor;
        TreadShredSalesClip.PushModalRoot(transform);
        TreadShredSalesClip.Create(backdrop, new Vector2(-300f, 60f), new Vector2(720f, 405f), item, font, null);

        const float column = 390f;
        var outcome = TreadShredUi.CreateText(pitch.Outcome, backdrop, new Vector2(column, 210f), new Vector2(560f, 100f), 40, font);
        outcome.color = Color.white;
        TreadShredUi.ShrinkToFit(outcome, 28);
        for (var i = 0; i < pitch.Points.Count; i++)
        {
            var point = TreadShredUi.CreateText(pitch.Points[i], backdrop, new Vector2(column, 120f - i * 64f),
                new Vector2(560f, 56f), 26, font);
            point.color = TreadShredUi.DetailColor;
            TreadShredUi.ShrinkToFit(point, 18);
        }
        var detailText = TreadShredUi.CreateText(detail, backdrop, new Vector2(column, -60f), new Vector2(560f, 40f), 24, font);
        detailText.color = TreadShredUi.TitleColor;
        TreadShredUi.ShrinkToFit(detailText, 16);

        var buyButton = TreadShredUi.CreateButton(buttonLabel, backdrop, new Vector2(column, -160f), new Vector2(560f, 110f), 30,
            font, () =>
            {
                closed = null;
                Destroy(gameObject);
                buy();
            });
        TreadShredUi.ShrinkToFit(buyButton.GetComponentInChildren<Text>(), 16);
        buyButton.interactable = canBuy;
        TreadShredUi.CreateButton(closeLabel, backdrop, new Vector2(0f, -390f), new Vector2(440f, 120f), 52, font, Close);
    }

    private void Close()
    {
        Destroy(gameObject);
        var then = closed;
        closed = null;
        then?.Invoke();
    }

    private void Start() => TreadShredBack.Opened(this, Close);

    private void OnDestroy()
    {
        TreadShredBack.Closed(this);
        TreadShredSalesClip.PopModalRoot(transform);
    }
}
