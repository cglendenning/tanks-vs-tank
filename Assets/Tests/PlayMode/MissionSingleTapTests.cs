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
    public sealed class MissionSingleTapTests
    {
        private const int Cleared = 5;
        private const int Tapped = 3;
        private const int Locked = 30;

        private string savedProgression;
        private Dictionary<int, float?> savedMedals;

        [SetUp]
        public void ClearFiveMissions()
        {
            var progression = TreadShredProgress.Ensure().Progression;
            savedProgression = JsonUtility.ToJson(progression.state);
            savedMedals = Enumerable.Range(1, Campaign.MissionTotal)
                .ToDictionary(m => m, m => PlayerPrefs.HasKey("Lv" + m) ? PlayerPrefs.GetFloat("Lv" + m) : (float?)null);
            foreach (var mission in savedMedals.Keys)
                PlayerPrefs.SetFloat("Lv" + mission, mission <= Cleared ? 1f : 0f);
            progression.Replace(new ProgressionState { clearedMissions = new[] { (1L << Cleared) - 1, 0L, 0L } });
        }

        [TearDown]
        public void RestoreProgress()
        {
            foreach (var medal in savedMedals)
            {
                if (medal.Value.HasValue)
                    PlayerPrefs.SetFloat("Lv" + medal.Key, medal.Value.Value);
                else
                    PlayerPrefs.DeleteKey("Lv" + medal.Key);
            }
            TreadShredProgress.Ensure().Progression.Replace(JsonUtility.FromJson<ProgressionState>(savedProgression));
            Time.timeScale = 1f;
        }

        private static Button Row(int mission) =>
            GameObject.Find("Canvas/PanelMenu/Scroll/Panel").GetComponentsInChildren<Button>()
                .Single(b => b.transform.parent.name == "Panel" && b.transform.Find("Text").GetComponent<Text>().text == "MISSION " + mission);

        [UnityTest(Description = "D-041-AC-02: a locked mission does nothing when tapped, and a single tap on an unlocked mission that was not selected opens that mission, even when another row is tapped while it opens")]
        public IEnumerator OneTapOpensAnUnlockedMission()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Start");
            yield return null;
            yield return new WaitForSecondsRealtime(2f);
            UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => (b.GetComponentInChildren<Text>()?.text ?? string.Empty).StartsWith("START MISSION", StringComparison.Ordinal))
                .onClick.Invoke();
            yield return new WaitForSecondsRealtime(3.5f);

            Row(Locked).onClick.Invoke();
            yield return new WaitForSecondsRealtime(2f);
            Assert.AreEqual("Start", SceneManager.GetActiveScene().name, "a locked mission does not open");

            Row(Tapped).onClick.Invoke();
            Row(Tapped - 1).onClick.Invoke();
            yield return new WaitForSecondsRealtime(2f);
            Assert.AreEqual("Lv" + Tapped, SceneManager.GetActiveScene().name, "one tap opens the tapped mission");
        }
    }
}
