using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TreadShred.Screens.Tests
{
    public sealed class ArmoryScreenTests
    {
        private static IEnumerator Audit(string screen, List<Finding> findings)
        {
            foreach (var shape in ScreenAudit.Shapes)
            {
                yield return ScreenAudit.Present(shape);
                findings.AddRange(ScreenAudit.Inspect(shape, screen));
            }
        }

        [UnityTest(Description = "D-052-AC-04: the unified Armory and Supply showcase opens in one tap from Upgrades, renders weapons/boosts and bundles/gems cleanly on every screen shape, and dismisses immediately")]
        public IEnumerator ArmoryTabsFitAndDismissCleanly()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Start");
            yield return null;
            yield return new WaitForSecondsRealtime(1.5f);

            var font = (Font)TreadShredUi.FindFont(GameObject.Find("Canvas"));
            var progression = (PlayerProgression)TreadShredProgress.Ensure().Progression;
            var state = new ProgressionState { coins = 1200, usedWeapons = WeaponRental.Bit(Weapon.ArcShot) | WeaponRental.Bit(Weapon.TripleShot) | WeaponRental.Bit(Weapon.Seeker) };
            progression.Replace(state);
            var findings = new List<Finding>();

            var upgrades = TreadShredUpgradePanel.Show(font);
            yield return null;
            var armoryButton = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.GetComponentInChildren<Text>()?.text == "ARMORY");
            Assert.IsNotNull(armoryButton, "ARMORY button is reachable in one tap from Upgrades");

            armoryButton.onClick.Invoke();
            yield return null;
            var armory = UnityEngine.Object.FindFirstObjectByType<TreadShredArmoryPanel>();
            Assert.IsNotNull(armory, "TreadShredArmoryPanel opens on tap");
            yield return Audit("armory weapons and boosts", findings);

            armory.SelectTab(true);
            yield return null;
            yield return Audit("armory bundles and gems", findings);

            var done = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.transform.IsChildOf(armory.transform) && b.GetComponentInChildren<Text>()?.text == "DONE");
            Assert.IsNotNull(done, "DONE button is immediately available");
            done.onClick.Invoke();
            yield return null;
            Assert.IsNull(GameObject.Find(TreadShredArmoryPanel.PanelName), "Armory dismisses immediately");

            UnityEngine.Object.Destroy(upgrades.gameObject);
            yield return null;
            Assert.IsEmpty(findings, ScreenAudit.Report(findings));
        }
    }
}
