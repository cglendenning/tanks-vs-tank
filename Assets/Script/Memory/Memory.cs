using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using TreadShred.Progression;

public class Memory : MonoBehaviour
{
    public static Memory instance;

    public GameObject GetButtonLev;
    public Text HightScoreTextButton;
    public Text LevelTextButton;
    public Text RankingTextButton;

    public List<GameObject> ListButton = new List<GameObject>();
    public List<GameObject> ListImageWhite = new List<GameObject>();
    public List<GameObject> ListImageBlack = new List<GameObject>();

    public int LevelChoosed;

    private const float LabelInset = 40f;
    private const float IconGap = 20f;
    private const float RowPlaySize = 144f;
    private const float RowPlayMargin = 8f;

    private static float RowPlayExtent(Transform button)
    {
        var height = ((RectTransform)button).rect.height;
        return height > 0f ? Mathf.Min(RowPlaySize, height - 8f) : RowPlaySize;
    }

    private static float RowPlayCentre(Transform button) =>
        ((RectTransform)button).rect.width / 2f - RowPlayMargin - RowPlayExtent(button) / 2f;

    private static void CenterRowIcons(Transform button)
    {
        var medal = button.Find("Medel") as RectTransform;
        if (medal == null)
            return;
        medal.anchorMin = medal.anchorMax = medal.pivot = new Vector2(0.5f, 0.5f);
        medal.anchoredPosition = Vector2.zero;
        var iconX = RowPlayCentre(button);
        foreach (RectTransform icon in medal)
        {
            icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = new Vector2(iconX, 0f);
        }
    }

    private static void KeepLabelClearOfMedal(Transform button)
    {
        var label = button.Find("Text") as RectTransform;
        var medal = button.Find("Medel");
        if (label == null || medal == null)
            return;
        var playLeft = RowPlayCentre(button) - RowPlayExtent(button) / 2f;
        var iconLeft = playLeft;
        foreach (RectTransform icon in medal)
            iconLeft = Mathf.Min(iconLeft, icon.anchoredPosition.x - icon.rect.width * icon.pivot.x);
        var halfWidth = ((RectTransform)button).rect.width / 2f;
        label.anchorMin = Vector2.zero;
        label.anchorMax = Vector2.one;
        label.offsetMin = new Vector2(LabelInset, 0f);
        label.offsetMax = new Vector2(iconLeft - halfWidth - IconGap, 0f);
    }

    private void FitRowLabels()
    {
        var labels = new List<Text>();
        foreach (var row in ListButton)
        {
            var label = row.transform.Find("Text");
            if (label != null)
                labels.Add(label.GetComponent<Text>());
        }
        var size = int.MaxValue;
        foreach (var label in labels)
        {
            label.resizeTextForBestFit = false;
            var width = label.preferredWidth;
            var fits = width <= label.rectTransform.rect.width ? label.fontSize
                : Mathf.FloorToInt(label.fontSize * label.rectTransform.rect.width / width * 0.98f);
            size = Mathf.Min(size, fits);
        }
        foreach (var label in labels)
        {
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.fontSize = size;
        }
    }

    void Start()
    {
        instance = this;
        BuildCampaignRows();

        HightScoreTextButton.text = ScoreRules.HighScoreLine(TreadShredScores.HighScore, false);
        LevelTextButton.text = "MISSION: 1";
        RankingTextButton.text = MissionCleared(1) ? "MEDAL: GOLD" : "MEDAL: UNRANKED";

        var prefsChanged = false;
        for (int i = 0; i < ListButton.Count; i++)
        {
            var missionNumber = i + 1;
            ListButton[i].transform.GetChild(2).GetComponent<Text>().text = "MISSION " + missionNumber;
            ListImageWhite.Add(ListButton[i].transform.GetChild(0).gameObject);
            ListImageBlack.Add(ListButton[i].transform.GetChild(1).gameObject);

            var levelKey = "Lv" + missionNumber;
            if (!PlayerPrefs.HasKey(levelKey))
            {
                PlayerPrefs.SetFloat(levelKey, 0);
                prefsChanged = true;
            }
            var scoreKey = "Lvs" + missionNumber;
            if (!PlayerPrefs.HasKey(scoreKey))
            {
                PlayerPrefs.SetFloat(scoreKey, 0);
                prefsChanged = true;
            }

            var cleared = MissionCleared(missionNumber);
            var icons = ListButton[i].transform.GetChild(3);
            icons.GetChild(3).gameObject.SetActive(cleared);
            icons.GetChild(2).gameObject.SetActive(false);
            icons.GetChild(1).gameObject.SetActive(false);
            icons.GetChild(0).gameObject.SetActive(!MissionUnlocked(missionNumber));
        }
        if (prefsChanged)
            PlayerPrefs.Save();

        var bottomPlay = LevelTextButton.transform.parent.Find("Play");
        rowPlay = Instantiate(bottomPlay.gameObject, ListButton[0].transform).GetComponent<RectTransform>();
        rowPlay.name = "Play";
        rowPlay.anchorMin = rowPlay.anchorMax = rowPlay.pivot = new Vector2(0.5f, 0.5f);
        var playExtent = RowPlayExtent(ListButton[0].transform);
        rowPlay.sizeDelta = new Vector2(playExtent, playExtent);
        rowPlay.anchoredPosition = new Vector2(RowPlayCentre(ListButton[0].transform), 0f);
        rowPlay.localScale = Vector3.one;
        var playImage = rowPlay.GetComponent<Image>();
        if (playImage != null)
            playImage.preserveAspect = true;
        bottomPlay.gameObject.SetActive(false);
        LevelTextButton.gameObject.SetActive(false);
        FitRowLabels();
        Select(NextMission());
    }

    public void ChooseLevel(Text levelplay)
    {
        if (AutuScroll.instance.ismove == false)
            AutuScroll.instance.ismove = true;

        var mission = int.Parse(levelplay.text.Substring(8));
        if (mission == indexsence)
        {
            PlayLevel();
            return;
        }
        Select(mission);
    }

    private void Select(int mission)
    {
        var row = ListButton[mission - 1].transform;
        if (row.Find("Medel/Lock").gameObject.activeSelf)
            return;
        LevelChoosed = indexsence = mission;
        for (int i = 0; i < ListButton.Count; i++)
        {
            var isSelected = i == mission - 1;
            ListImageWhite[i].SetActive(isSelected);
            ListImageBlack[i].SetActive(!isSelected);
            var medal = ListButton[i].transform.Find("Medel");
            if (medal != null)
                medal.gameObject.SetActive(!isSelected);
        }
        rowPlay.SetParent(row, false);
        rowPlay.anchoredPosition = new Vector2(RowPlayCentre(row), 0f);
        rowPlay.SetAsLastSibling();
    }

    private int NextMission()
    {
        var progression = TreadShredProgress.Ensure().Progression;
        return MissionList.NextToPlay(ListButton.Count,
            mission => !ListButton[mission - 1].transform.Find("Medel/Lock").gameObject.activeSelf,
            mission => progression.IsCleared(Campaign.TierOf(mission), Campaign.MapOf(mission)));
    }

    private static bool MissionCleared(int number)
    {
        var progression = TreadShredProgress.Ensure().Progression;
        return progression.IsCleared(Campaign.TierOf(number), Campaign.MapOf(number))
            || PlayerPrefs.GetFloat("Lv" + number) > 0f;
    }

    private static bool MissionUnlocked(int number)
    {
        var progression = TreadShredProgress.Ensure().Progression;
        return Campaign.IsUnlocked(number, MissionCleared, progression.IsUnlocked);
    }

    private void BuildCampaignRows()
    {
        var grid = GetButtonLev.GetComponent<GridLayoutGroup>();
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        var rows = new List<GameObject>();
        foreach (Transform item in GetButtonLev.transform)
            rows.Add(item.gameObject);
        var template = rows[0];
        while (rows.Count < Campaign.MissionTotal)
            rows.Add(Instantiate(template, GetButtonLev.transform));
        var font = template.transform.GetChild(2).GetComponent<Text>().font;
        var sibling = 0;
        for (var number = 1; number <= Campaign.MissionTotal; number++)
        {
            if (Campaign.MapOf(number) == 1)
            {
                AddHeader(Campaign.TierOf(number), font, grid, sibling);
                sibling += 2;
            }
            var row = rows[number - 1];
            row.transform.SetSiblingIndex(sibling++);
            ListButton.Add(row);
            CenterRowIcons(row.transform);
            KeepLabelClearOfMedal(row.transform);
        }
    }

    private void AddHeader(DifficultyTier tier, Font font, GridLayoutGroup grid, int sibling)
    {
        var parent = (RectTransform)GetButtonLev.transform;
        var cell = TreadShredUi.CreateRect("Header " + Campaign.TierName(tier), parent, Vector2.zero, grid.cellSize, typeof(RectTransform));
        cell.SetSiblingIndex(sibling);
        var text = TreadShredUi.CreateText(Campaign.Header(tier), cell, Vector2.zero,
            new Vector2(grid.cellSize.x * 2f + grid.spacing.x - LabelInset, grid.cellSize.y), 64, font);
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = new Vector2(0f, 0.5f);
        text.rectTransform.anchoredPosition = new Vector2(LabelInset, 0f);
        text.alignment = TextAnchor.MiddleLeft;
        text.color = TreadShredUi.AccentColor;
        text.raycastTarget = false;
        TreadShredUi.CreateRect("Header spacer", parent, Vector2.zero, grid.cellSize, typeof(RectTransform)).SetSiblingIndex(sibling + 1);
    }

    public float SelectedScrollPosition(ScrollRect scroll)
    {
        var grid = GetButtonLev.GetComponent<GridLayoutGroup>();
        var pitch = grid.cellSize.y + grid.spacing.y;
        var row = (RectTransform)ListButton[indexsence - 1].transform;
        var content = scroll.content;
        var rowTop = content.rect.yMax - content.InverseTransformPoint(row.TransformPoint(new Vector3(0f, row.rect.yMax))).y;
        var view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        return MissionList.ScrollPosition(Mathf.RoundToInt((rowTop - grid.padding.top) / pitch), pitch,
            content.rect.height, view.rect.height);
    }

    int indexsence = 1;
    private RectTransform rowPlay;
    private bool launching;
    public GameObject FadeIg;

    public void PlayLevel()
    {
        if (launching)
            return;
        launching = true;
        ManagerScore.BeginNewRun();
        LoadLv.instance.StopMS();
        FadeIg.SetActive(true);
        StartCoroutine(DelayPlayLevel());
    }

    IEnumerator DelayPlayLevel()
    {
        yield return new WaitForSeconds(1f);
        TreadShredCampaign.Launch(indexsence);
    }
}
