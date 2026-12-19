using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TreadShred.Screens.Tests
{
    public sealed class MissionRowPolishTests
    {
        private static Button ButtonStarting(string label) =>
            UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.gameObject.activeInHierarchy && (b.GetComponentInChildren<Text>()?.text ?? string.Empty).StartsWith(label, StringComparison.Ordinal));

        private static Dictionary<int, Button> Rows() =>
            GameObject.Find("Canvas/PanelMenu/Scroll/Panel").GetComponentsInChildren<Button>()
                .Where(b => b.transform.parent.name == "Panel")
                .ToDictionary(b => int.Parse(b.transform.Find("Text").GetComponent<Text>().text.Substring(8)));

        [UnityTest(Description = "D-041-AC-02: completed missions show only a vertically centered gold star, selecting a completed mission hides its star so only the larger play arrow shows, and switching selection restores it")]
        public IEnumerator GoldStarCenteredAndSelectedRowShowsOnlyArrow()
        {
            var progress = TreadShredProgress.Ensure();
            var savedProgression = JsonUtility.ToJson(progress.Progression.state);
            var savedMedals = Enumerable.Range(1, 5)
                .Select(m => PlayerPrefs.HasKey("Lv" + m) ? PlayerPrefs.GetFloat("Lv" + m) : (float?)null).ToArray();
            var findings = new List<Finding>();
            try
            {
                PlayerPrefs.SetFloat("Lv1", 1f);
                PlayerPrefs.SetFloat("Lv2", 2f);
                PlayerPrefs.SetFloat("Lv3", 3f);
                PlayerPrefs.SetFloat("Lv4", 0f);
                PlayerPrefs.SetFloat("Lv5", 0f);
                progress.Progression.Replace(new ProgressionState { clearedMissions = new[] { 7L, 0L, 0L } });

                Time.timeScale = 1f;
                SceneManager.LoadScene("Start");
                yield return null;
                yield return new WaitForSecondsRealtime(2f);
                ButtonStarting("START MISSION").onClick.Invoke();
                yield return new WaitForSecondsRealtime(3.5f);

                var rows = Rows();
                foreach (var mission in new[] { 1, 2, 3 })
                {
                    var medal = (RectTransform)rows[mission].transform.Find("Medel");
                    Assert.IsTrue(medal.gameObject.activeSelf, "unselected cleared mission shows medal");
                    Assert.AreEqual(0f, medal.anchoredPosition.y, 0.5f, "medal container vertically centered");
                    Assert.IsTrue(medal.GetChild(3).gameObject.activeSelf, "mission " + mission + " shows gold star");
                    Assert.IsFalse(medal.GetChild(2).gameObject.activeSelf, "no silver star");
                    Assert.IsFalse(medal.GetChild(1).gameObject.activeSelf, "no bronze star");
                    Assert.AreEqual(0f, ((RectTransform)medal.GetChild(3)).anchoredPosition.y, 0.5f, "gold star vertically centered");
                }

                rows[2].onClick.Invoke();
                yield return null;
                Assert.IsFalse(rows[2].transform.Find("Medel").gameObject.activeSelf, "selected row hides star so only the arrow shows");
                var arrow = (RectTransform)rows[2].transform.Find("Play");
                Assert.IsNotNull(arrow, "selected row carries the play arrow");
                Assert.Greater(arrow.sizeDelta.x, 110f, "play arrow is larger than before");

                rows[3].onClick.Invoke();
                yield return null;
                Assert.IsTrue(rows[2].transform.Find("Medel").gameObject.activeSelf, "deselected row restores its gold star");
                Assert.IsFalse(rows[3].transform.Find("Medel").gameObject.activeSelf, "newly selected row shows only the arrow");

                foreach (var shape in ScreenAudit.Shapes)
                {
                    yield return ScreenAudit.Present(shape);
                    findings.AddRange(ScreenAudit.Inspect(shape, "MISSIONS SELECTED GOLD ROW"));
                }
            }
            finally
            {
                for (var i = 0; i < savedMedals.Length; i++)
                {
                    if (savedMedals[i].HasValue)
                        PlayerPrefs.SetFloat("Lv" + (i + 1), savedMedals[i].Value);
                    else
                        PlayerPrefs.DeleteKey("Lv" + (i + 1));
                }
                progress.Progression.Replace(JsonUtility.FromJson<ProgressionState>(savedProgression));
                Time.timeScale = 1f;
            }
            Assert.IsEmpty(findings, ScreenAudit.Report(findings));
        }
    }
}
