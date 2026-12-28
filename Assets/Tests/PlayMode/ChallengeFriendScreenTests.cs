using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TreadShred.Screens.Tests
{
    public sealed class ChallengeFriendScreenTests
    {
        private static Button Challenge() =>
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.gameObject.activeInHierarchy && b.GetComponentInChildren<Text>()?.text == ChallengeRules.Title);

        private static IEnumerator EndMission(bool won)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Lv1");
            yield return null;
            yield return new WaitForSecondsRealtime(2f);
            for (var waited = 0f; Time.timeScale == 0f && waited < 10f; waited += 0.25f)
                yield return new WaitForSecondsRealtime(0.25f);
            var manager = Object.FindFirstObjectByType<ManagerScore>();
            if (won)
            {
                manager.CountEmnemy = 1;
                manager.Victory();
            }
            else
                manager.Failure();
            yield return new WaitForSecondsRealtime(3.5f);
        }

        [UnityTest(Description = "D-013-AC-04: CHALLENGE A FRIEND is on the victory screen, fits every screen shape and opens the share menu with the run's score")]
        public IEnumerator VictoryOffersTheChallenge()
        {
            var findings = new List<Finding>();
            yield return EndMission(true);
            foreach (var shape in ScreenAudit.Shapes)
            {
                yield return ScreenAudit.Present(shape);
                findings.AddRange(ScreenAudit.Inspect(shape, "victory with CHALLENGE A FRIEND"));
            }
            var button = Challenge();
            Assert.IsNotNull(button, "the victory screen carries the challenge");
            LogAssert.Expect(LogType.Log, new Regex("Share sheet: I scored [\\d,]+ in Tread Shred"));
            button.onClick.Invoke();
            Assert.IsEmpty(findings, ScreenAudit.Report(findings));
        }

        [UnityTest(Description = "D-013-AC-04: the failure screen carries no challenge, so nothing crowds its retry")]
        public IEnumerator FailureHasNoChallenge()
        {
            yield return EndMission(false);
            Assert.IsNull(Challenge());
        }
    }
}
