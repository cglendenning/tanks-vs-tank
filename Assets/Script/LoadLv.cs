using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using TreadShred.Progression;

public class LoadLv : MonoBehaviour {

    public static LoadLv instance;
    public AudioSource Outgame;

    public GameObject PanelMenu;
    public GameObject PanelStart;
    Animator anim;
    Coroutine restoreStartLayoutRoutine;
    private readonly WaitForSecondsRealtime settingsLayoutWait = new WaitForSecondsRealtime(0.05f);
    private bool layoutRefsCached;
    private RectTransform cachedControlRect;
    private RectTransform cachedOptionRect;
    private RectTransform cachedStatsRect;
    private RectTransform cachedPlayRect;
    private GameObject cachedOptionBack;
    private GameObject cachedBackStatic;
    private GameObject cachedBackStaticAlt;
    private GameObject cachedPanelStatics;

    private void LateUpdate()
    {
        if (ShouldEnforceStartScreenLayout())
            RestoreStartScreenLayout();
    }

    void Start()
    {
        instance = this;
        if (TreadShredFirstMinute.TakeInstantStart())
        {
            ManagerScore.BeginNewRun();
            Application.LoadLevel("Lv" + TreadShred.Progression.FirstMinute.Mission);
            return;
        }
        anim = GetComponent<Animator>();

        var prefsChanged = false;
        if (PlayerPrefs.HasKey("Sound") == false)
        {
            PlayerPrefs.SetFloat("Sound", 0);
            prefsChanged = true;
        }

        if (PlayerPrefs.HasKey("Music") == false)
        {
            PlayerPrefs.SetFloat("Music", 0);
            prefsChanged = true;
        }

        if (PlayerPrefs.HasKey("Vibrate") == false)
        {
            PlayerPrefs.SetFloat("Vibrate", 0);
            prefsChanged = true;
        }

        if (PlayerPrefs.HasKey("Camera") == false)
        {
            PlayerPrefs.SetFloat("Camera", 0);
            prefsChanged = true;
        }

        if (prefsChanged)
            PlayerPrefs.Save();

        if (PlayerPrefs.GetFloat("Sound") == 0)
        {
            SoundOn.SetActive(true);
            SoundOff.SetActive(false);
        }
        else
        {
            SoundOn.SetActive(false);
            SoundOff.SetActive(true);
        }

        if (PlayerPrefs.GetFloat("Music") == 0)
        {
            MusicdOn.SetActive(true);
            MusicOff.SetActive(false);
        }
        else
        {
            MusicdOn.SetActive(false);
            MusicOff.SetActive(true);
        }

        if (PlayerPrefs.GetFloat("Camera") == 0)
        {
            CameraFllow.SetActive(true);
            CameraFixed.SetActive(false);
        }
        else
        {
            CameraFllow.SetActive(false);
            CameraFixed.SetActive(true);
        }

        AudioListener.pause = Application.isBatchMode;
        AudioListener.volume = Application.isBatchMode ? 0f : 1f;

        if (MusicEnabled && Outgame != null)
            Outgame.Play();

        CacheStartLayoutRefs();
        RestoreStartScreenLayout();
        RestoreSettingsInteractivity();
        if (PanelStart != null)
            TreadShredUi.KeepLabelsUpright(PanelStart.GetComponentInParent<Canvas>().rootCanvas.transform);

        var font = TreadShredUi.FindFont(PanelStart);
        if (PanelStart != null)
        {
            var upgrades = TreadShredUi.CreateButton("UPGRADES", (RectTransform)PanelStart.transform, Vector2.zero,
                new Vector2(320f, 96f), 34, font, Upgrades);
            commandButtons.Add(upgrades.gameObject);
            var rect = (RectTransform)upgrades.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.86f, 0.48f);

            if (TreadShredLeaderboard.Available)
            {
                var leaderboard = TreadShredUi.CreateButton("LEADERBOARD", (RectTransform)PanelStart.transform, Vector2.zero,
                    new Vector2(360f, 96f), 34, font, OpenLeaderboard);
                commandButtons.Add(leaderboard.gameObject);
                var boardRect = (RectTransform)leaderboard.transform;
                boardRect.anchorMin = boardRect.anchorMax = new Vector2(0.86f, 0.66f);
            }
        }
        TreadShredCampaign.ShowClearedIfDue(font);
        TreadShredStarterOffer.ShowIfOnSale(font);
    }

    private readonly List<GameObject> commandButtons = new List<GameObject>();

    private void ShowCommandButtons(bool visible)
    {
        foreach (var button in commandButtons)
        {
            if (button != null)
                button.SetActive(visible);
        }
    }

    public void OpenLeaderboard()
    {
        TreadShredUiFeedback.PlayButtonTap();
        TreadShredLeaderboardPanel.OpenFrom(TreadShredUi.FindFont(PanelStart));
    }

    public void Upgrades()
    {
        TreadShredUiFeedback.PlayButtonTap();
        TreadShredUpgradePanel.Show(TreadShredUi.FindFont(PanelStart));
    }

    public void StopMS()
    {
        if (Outgame != null && Outgame.isPlaying)
            Outgame.Stop();
    }

    public void Fade()
    {
        anim.SetTrigger("Fade");
    }

    public void Choose()
    {
        TreadShredUiFeedback.PlayButtonTap();
        if (PanelStart.activeInHierarchy)
        {
            PanelStart.SetActive(false);
            PanelMenu.SetActive(true);
        }
        else
        {
            PanelStart.SetActive(true);
            PanelMenu.SetActive(false);
            RestoreStartScreenLayout();
        }
    }

    public void PlayToMenu()
    {
        PanelStart.SetActive(false);
        PanelMenu.SetActive(true);
    }

    public void Option()
    {
        TreadShredUiFeedback.PlayButtonTap();
        if (settingsPanel == null)
            settingsPanel = TreadShredSettingsPanel.Show(this, TreadShredUi.FindFont(PanelStart));
    }

    TreadShredSettingsPanel settingsPanel;

    public void OptionBack()
    {
        if (anim != null)
            anim.SetTrigger("OptionBack");
        if (restoreStartLayoutRoutine != null)
            StopCoroutine(restoreStartLayoutRoutine);
        restoreStartLayoutRoutine = StartCoroutine(RestoreStartScreenLayoutAfterSettings());
    }

    private IEnumerator RestoreStartScreenLayoutAfterSettings()
    {
        for (var i = 0; i < 24; i++)
        {
            RestoreStartScreenLayout();
            settingsLayoutWait.Reset();
            yield return settingsLayoutWait;
        }

        RestoreStartScreenLayout();
        restoreStartLayoutRoutine = null;
    }

    private void CacheStartLayoutRefs()
    {
        if (layoutRefsCached || PanelStart == null)
            return;
        layoutRefsCached = true;
        var root = PanelStart.transform;
        var control = root.Find("Control");
        if (control != null)
        {
            cachedControlRect = control.GetComponent<RectTransform>();
            var option = control.Find("Option");
            var stats = control.Find("Stats");
            var play = control.Find("Play");
            cachedOptionRect = option != null ? option.GetComponent<RectTransform>() : null;
            cachedStatsRect = stats != null ? stats.GetComponent<RectTransform>() : null;
            cachedPlayRect = play != null ? play.GetComponent<RectTransform>() : null;
        }
        var optionBack = root.Find("BackOption");
        cachedOptionBack = optionBack != null ? optionBack.gameObject : null;
        var backStatic = root.Find("BackStatic");
        cachedBackStatic = backStatic != null ? backStatic.gameObject : null;
        var backStaticAlt = root.Find("BackStatic (1)");
        cachedBackStaticAlt = backStaticAlt != null ? backStaticAlt.gameObject : null;
        var panelStatics = root.Find("PanelStatics");
        cachedPanelStatics = panelStatics != null ? panelStatics.gameObject : null;
    }

    private void RestoreStartScreenLayout()
    {
        if (PanelStart == null)
            return;
        CacheStartLayoutRefs();
        if (cachedControlRect == null)
            return;

        if (cachedControlRect.anchorMin != Vector2.zero)
            cachedControlRect.anchorMin = Vector2.zero;
        if (cachedControlRect.anchorMax != Vector2.one)
            cachedControlRect.anchorMax = Vector2.one;
        if (cachedControlRect.offsetMin != Vector2.zero)
            cachedControlRect.offsetMin = Vector2.zero;
        if (cachedControlRect.offsetMax != Vector2.zero)
            cachedControlRect.offsetMax = Vector2.zero;
        if (cachedControlRect.anchoredPosition != Vector2.zero)
            cachedControlRect.anchoredPosition = Vector2.zero;
        if (cachedControlRect.sizeDelta != Vector2.zero)
            cachedControlRect.sizeDelta = Vector2.zero;
        if (cachedControlRect.localRotation != Quaternion.identity)
            cachedControlRect.localRotation = Quaternion.identity;
        if (cachedControlRect.localScale != Vector3.one)
            cachedControlRect.localScale = Vector3.one;

        RestoreStartControl(cachedOptionRect, new Vector2(0.20f, 0.21f), 164f);
        RestoreStartControl(cachedStatsRect, new Vector2(0.50f, 0.10f), 108f);
        RestoreStartControl(cachedPlayRect, new Vector2(0.80f, 0.22f), 186f);
    }

    private void RestoreSettingsInteractivity()
    {
        if (PanelStart == null)
            return;

        var optionPanel = PanelStart.transform.Find("OptionPanel");
        if (optionPanel == null)
            return;

        var panelImage = optionPanel.GetComponent<Image>();
        if (panelImage != null)
            panelImage.raycastTarget = false;

        foreach (Transform child in optionPanel)
        {
            var button = child.GetComponent<UnityEngine.UI.Button>();
            if (button == null)
                continue;

            button.interactable = true;
            var rowImage = child.GetComponent<Image>();
            if (rowImage != null)
                rowImage.raycastTarget = true;

            foreach (var image in child.GetComponentsInChildren<Image>(true))
            {
                if (image.transform != child)
                    image.raycastTarget = false;
            }
        }
    }

    private bool ShouldEnforceStartScreenLayout()
    {
        if (PanelStart == null || !PanelStart.activeInHierarchy)
            return false;
        if (PanelMenu != null && PanelMenu.activeInHierarchy)
            return false;

        CacheStartLayoutRefs();
        if (cachedOptionBack != null && cachedOptionBack.activeInHierarchy)
            return false;
        if (cachedBackStatic != null && cachedBackStatic.activeInHierarchy)
            return false;
        if (cachedBackStaticAlt != null && cachedBackStaticAlt.activeInHierarchy)
            return false;
        return cachedPanelStatics == null || !cachedPanelStatics.activeInHierarchy;
    }

    private static void RestoreStartControl(RectTransform rect, Vector2 anchor, float size)
    {
        if (rect == null)
            return;

        var center = new Vector2(0.5f, 0.5f);
        var targetSize = new Vector2(size, size);
        if (rect.anchorMin != anchor)
            rect.anchorMin = anchor;
        if (rect.anchorMax != anchor)
            rect.anchorMax = anchor;
        if (rect.pivot != center)
            rect.pivot = center;
        if (rect.anchoredPosition != Vector2.zero)
            rect.anchoredPosition = Vector2.zero;
        if (rect.sizeDelta != targetSize)
            rect.sizeDelta = targetSize;
        if (rect.localRotation != Quaternion.identity)
            rect.localRotation = Quaternion.identity;
        if (rect.localScale != Vector3.one)
            rect.localScale = Vector3.one;
    }

    public Text ScoreStatic;
    public Text KillStatic;
    public Text RankStatic;

    public void Static()
    {
        ShowCommandButtons(false);
        anim.SetTrigger("Static");

        int TotalHighScore = TreadShredScores.HighScore;

        ScoreStatic.text = ScoreRules.HighScoreLine(TotalHighScore, false);
        KillStatic.text = "CONFIRMED KILLS: " + TreadShred.Economy.CountText.Format((long)PlayerPrefs.GetFloat("CountKill"));

        if (TotalHighScore > 10000 && TotalHighScore < 23000)
        {
            RankStatic.text = "RANK: CORPORAL";
        }
        else if (TotalHighScore >= 23000 && TotalHighScore < 47000)
        {
            RankStatic.text = "RANK: SERGEANT";
        }
        else if (TotalHighScore >= 47000)
        {
            RankStatic.text = "RANK: STAFF SERGEANT";
        }
        else
        {
            RankStatic.text = "RANK: PRIVATE";
        }
    }

    public void StaticBack()
    {
        ShowCommandButtons(true);
        anim.SetTrigger("StaticBack");
    }

    public bool SoundEnabled { get { return PlayerPrefs.GetFloat("Sound") == 0; } }
    public bool MusicEnabled { get { return PlayerPrefs.GetFloat("Music") == 0; } }
    public bool VibrationEnabled { get { return PlayerPrefs.GetFloat("Vibrate") == 0; } }
    public bool CameraFollows { get { return PlayerPrefs.GetFloat("Camera") == 0; } }

    public GameObject SoundOn;
    public GameObject SoundOff;
    public void SoundGame()
    {
        SetSoundEnabled(!SoundEnabled);
    }

    public void SetSoundEnabled(bool enabled)
    {
        SetLegacyIcons(SoundOn, SoundOff, enabled);
        SavePreference("Sound", enabled);
    }

    public GameObject MusicdOn;
    public GameObject MusicOff;
    public void MusicGame()
    {
        SetMusicEnabled(!MusicEnabled);
    }

    public void SetMusicEnabled(bool enabled)
    {
        if (Outgame != null)
        {
            if (enabled)
                Outgame.Play();
            else
                Outgame.Stop();
        }
        SetLegacyIcons(MusicdOn, MusicOff, enabled);
        SavePreference("Music", enabled);
    }

    public GameObject ViBrateOn;
    public GameObject ViBrateOff;
    public void ViBrateGame()
    {
        SetVibrationEnabled(!VibrationEnabled);
    }

    public void SetVibrationEnabled(bool enabled)
    {
        SetLegacyIcons(ViBrateOn, ViBrateOff, enabled);
        SavePreference("Vibrate", enabled);
    }

    public GameObject CameraFllow;
    public GameObject CameraFixed;
    public void CameraGame()
    {
        SetCameraFollows(!CameraFollows);
    }

    public void SetCameraFollows(bool follows)
    {
        SetLegacyIcons(CameraFllow, CameraFixed, follows);
        SavePreference("Camera", follows);
    }

    private static void SetLegacyIcons(GameObject onIcon, GameObject offIcon, bool on)
    {
        if (onIcon != null)
            onIcon.SetActive(on);
        if (offIcon != null)
            offIcon.SetActive(!on);
    }

    private static void SavePreference(string key, bool on)
    {
        PlayerPrefs.SetFloat(key, on ? 0 : 1);
        PlayerPrefs.Save();
    }

    public void ExitGame()
    {
        Application.Quit();
    }
}
