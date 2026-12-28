using System.Collections;
using System.Linq;
using NUnit.Framework;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TreadShred.Screens.Tests
{
    public sealed class ChallengeFriendStyleTests
    {
        private static Button Labelled(string label) =>
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.gameObject.activeInHierarchy && b.GetComponentInChildren<Text>()?.text == label);

        [UnityTest(Description = "D-013-AC-03: CHALLENGE A FRIEND stands out in the palette's title gold, not NEXT MISSION's accent, and keeps clear of the row LEADERBOARD shares with UPGRADES")]
        public IEnumerator TheChallengeStandsOutAndApart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Lv1");
            yield return null;
            yield return new WaitForSecondsRealtime(2f);
            for (var waited = 0f; Time.timeScale == 0f && waited < 10f; waited += 0.25f)
                yield return new WaitForSecondsRealtime(0.25f);
            var manager = Object.FindFirstObjectByType<ManagerScore>();
            manager.CountEmnemy = 1;
            manager.Victory();
            yield return new WaitForSecondsRealtime(3.5f);

            var challenge = Labelled(ChallengeRules.Title);
            Assert.AreEqual(TreadShredUi.TitleColor, challenge.targetGraphic.color);
            Assert.AreEqual(Color.white, challenge.colors.normalColor);
            var button = (RectTransform)challenge.transform;
            var row = (RectTransform)Labelled(ProgressionLabels.UpgradesButton).transform;
            var gap = button.anchoredPosition.y - button.sizeDelta.y / 2f - (row.anchoredPosition.y + row.sizeDelta.y / 2f);
            Assert.GreaterOrEqual(gap, 24f);
        }
    }
}
