using System.Collections.Generic;
using TreadShred.Analytics;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.UI;

public sealed class TreadShredSettingsPanel : MonoBehaviour
{
    private const float ColumnOffset = 400f;
    private const float ColumnWidth = 560f;
    private static readonly float[] RowY = { 250f, 130f, 10f, -110f };
    private static readonly float[] LeftRowY = { 265f, 170f, 75f, -20f, -115f };

    private LoadLv menu;
    private Font font;
    private Button soundButton;
    private Button musicButton;
    private Button vibrationButton;
    private Button cameraButton;
    private Button viewButton;
    private Text balanceText;
    private Text statusText;
    private System.Action<string> showStatus;
    private readonly List<Button> packButtons = new List<Button>();

    public static TreadShredSettingsPanel Show(LoadLv menu, Font font)
    {
        var root = TreadShredUi.CreateOverlay("TreadShredSettings", 100);
        var panel = root.gameObject.AddComponent<TreadShredSettingsPanel>();
        panel.menu = menu;
        panel.font = font;
        panel.Build(root);
        return panel;
    }

    private void Build(RectTransform root)
    {
        var backdrop = TreadShredUi.CreateBackdrop(root, 0.95f);

        TreadShredUi.CreateText("SETTINGS", backdrop, new Vector2(0f, 420f), new Vector2(900f, 90f), 72, font)
            .color = TreadShredUi.TitleColor;

        var armoryButton = TreadShredUi.CreateButton("ARMORY", backdrop, new Vector2(575f, 420f),
            new Vector2(230f, 70f), 26, font, () => TreadShredArmoryPanel.Show(font));
        TreadShredUi.StylePrimary(armoryButton);
        TreadShredUi.ShrinkToFit(armoryButton.GetComponentInChildren<Text>(), 18);

        soundButton = CreateToggleRow("SOUND", LeftRowY[0], backdrop, () => menu.SetSoundEnabled(!menu.SoundEnabled));
        musicButton = CreateToggleRow("MUSIC", LeftRowY[1], backdrop, () => menu.SetMusicEnabled(!menu.MusicEnabled));
        vibrationButton = CreateToggleRow("VIBRATION", LeftRowY[2], backdrop,
            () => menu.SetVibrationEnabled(!menu.VibrationEnabled));
        cameraButton = CreateToggleRow("CAMERA", LeftRowY[3], backdrop, () => menu.SetCameraFollows(!menu.CameraFollows));
        viewButton = CreateToggleRow("VIEW", LeftRowY[4], backdrop, Camerafllow.CycleSavedView);

        TreadShredUi.CreateText("GEMS", backdrop, new Vector2(ColumnOffset, RowY[0] + 30f),
            new Vector2(ColumnWidth, 56f), 48, font).color = TreadShredUi.TitleColor;
        balanceText = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(ColumnOffset, RowY[0] - 30f),
            new Vector2(ColumnWidth, 36f), 26, font);
        balanceText.color = TreadShredUi.DetailColor;

        for (var i = 0; i < GemCatalog.Packs.Count; i++)
        {
            var slot = i;
            packButtons.Add(TreadShredUi.CreateButton(string.Empty, backdrop, new Vector2(ColumnOffset, RowY[i + 1]),
                new Vector2(ColumnWidth, 96f), 32, font, () => BuyPack(SlotPack(slot))));
        }

        statusText = TreadShredUi.CreateText(string.Empty, backdrop, new Vector2(ColumnOffset, -182f),
            new Vector2(ColumnWidth + 200f, 36f), 24, font);
        statusText.color = TreadShredUi.DetailColor;

        TreadShredUi.CreateButton(TreadShred.Progression.ReviewRules.RateButton, backdrop, new Vector2(-ColumnOffset, -250f),
            new Vector2(ColumnWidth, 96f), 32, font, TreadShredReviewPrompt.OpenWriteReviewPage);

        TreadShredUi.CreateButton(TreadShred.Save.GameReset.Title, backdrop, new Vector2(ColumnOffset, -250f),
            new Vector2(ColumnWidth, 96f), 32, font, () => TreadShredResetPanel.Show(font));

        TreadShredUi.CreateButton("BACK", backdrop, new Vector2(0f, -390f), new Vector2(440f, 120f), 52, font, Close);

        var version = TreadShredUi.CreateText(VersionLabel(Application.version), backdrop, new Vector2(-ColumnOffset - 60f, -390f),
            new Vector2(400f, 36f), 24, font);
        version.color = TreadShredUi.DetailColor;

        var store = TreadShredStore.Ensure();
        store.Wallet.BalanceChanged += OnBalanceChanged;
        Refresh();
        if (store.StarterPackOnSale)
            TreadShredAnalytics.Log(GameEvents.OfferShown("starter_pack", store.Wallet.Balance));
    }

    public static string VersionLabel(string version) => "VERSION " + version;

    private Button CreateToggleRow(string label, float y, RectTransform parent, System.Action toggle)
    {
        var text = TreadShredUi.CreateText(label, parent, new Vector2(-ColumnOffset - 90f, y), new Vector2(360f, 82f),
            40, font);
        text.alignment = TextAnchor.MiddleLeft;
        return TreadShredUi.CreateButton(string.Empty, parent, new Vector2(-ColumnOffset + 170f, y),
            new Vector2(240f, 82f), 32, font, () =>
            {
                toggle();
                Refresh();
            });
    }

    private static GemPack SlotPack(int slot) => GemCatalog.StorePack(slot, TreadShredStore.Ensure().StarterPackOnSale);

    private void BuyPack(GemPack pack)
    {
        statusText.text = string.Empty;
        showStatus ??= status => statusText.text = status;
        TreadShredStore.Ensure().BuyPack(pack,
            () => statusText.text = OfferLabels.GemsAdded(pack),
            showStatus);
    }

    private void Refresh()
    {
        TreadShredUi.SetLabel(soundButton, menu.SoundEnabled ? "ON" : "OFF");
        TreadShredUi.SetLabel(musicButton, menu.MusicEnabled ? "ON" : "OFF");
        TreadShredUi.SetLabel(vibrationButton,
            HapticsRules.SettingLabel(menu.VibrationEnabled, TreadShredHaptics.DeviceCanVibrate));
        vibrationButton.interactable = TreadShredHaptics.DeviceCanVibrate;
        TreadShredUi.SetLabel(cameraButton, menu.CameraFollows ? "FOLLOW" : "FIXED");
        TreadShredUi.SetLabel(viewButton, Camerafllow.ViewLabel(Camerafllow.SavedView));

        var store = TreadShredStore.Ensure();
        balanceText.text = OfferLabels.Owned(store.Wallet.Balance);
        for (var slot = 0; slot < packButtons.Count; slot++)
        {
            var pack = SlotPack(slot);
            var price = store.PriceFor(pack);
            TreadShredUi.SetLabel(packButtons[slot], GemCatalog.IsStarterPack(pack)
                ? StarterPackPitch.StoreButton(TreadShredProgress.Ensure().ArmorHits, price)
                : OfferLabels.Pack(pack, price, "BUY "));
        }
    }

    private void OnBalanceChanged(int balance)
    {
        Refresh();
    }

    private void Start() => TreadShredBack.Opened(this, Close);

    private void Close()
    {
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        TreadShredBack.Closed(this);
        if (TreadShredStore.Instance != null)
        {
            TreadShredStore.Instance.Wallet.BalanceChanged -= OnBalanceChanged;
            TreadShredStore.Instance.Release(showStatus);
        }
    }
}
