using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TreadShred.Economy;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TreadShred.Screens.Tests
{
    // D-047-AC-08 on real result screens: once the player has seen the War Chest, WAR CHEST: <price> stays one tap away.
    public sealed class WarChestResultButtonTests
    {
        private const string WalletKey = "TreadShredGemWallet";

        private static GemWallet Wallet => TreadShredStore.Ensure().Wallet;

        private static GameObject Interstitial() => GameObject.Find("TreadShredWarChestOffer");

        private static Button ResultButton() =>
            UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.gameObject.activeInHierarchy && b.name == TreadShredWarChestOffer.ResultButtonName);

        private static List<string> Texts() =>
            UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();

        private static Button ButtonLabelled(string label) =>
            UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.gameObject.activeInHierarchy && b.GetComponentInChildren<Text>()?.text == label);

        private static IEnumerator Audit(string screen, List<Finding> findings)
        {
            foreach (var shape in ScreenAudit.Shapes)
            {
                yield return ScreenAudit.Present(shape);
                findings.AddRange(ScreenAudit.Inspect(shape, screen));
            }
        }

        private static IEnumerator EndMission(bool won)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Lv1");
            yield return null;
            yield return new WaitForSecondsRealtime(2f);
            for (var waited = 0f; Time.timeScale == 0f && waited < 10f; waited += 0.25f)
                yield return new WaitForSecondsRealtime(0.25f);
            var manager = UnityEngine.Object.FindFirstObjectByType<ManagerScore>();
            if (won)
            {
                manager.CountEmnemy = 1;
                manager.Victory();
                yield return new WaitForSecondsRealtime(3.5f);
            }
            else
            {
                manager.Failure();
                yield return new WaitForSecondsRealtime(2.6f);
            }
        }

        [UnityTest(Description = "D-047-AC-08: once seen, WAR CHEST: <price> is on every result screen, opens the reveal with the purchase alone and closes back to the result screen, on every screen shape")]
        public IEnumerator SeenWarChestStaysOnEveryResultScreen()
        {
            var findings = new List<Finding>();
            var saved = PlayerPrefs.GetString(WalletKey, JsonUtility.ToJson(new WalletState()));
            try
            {
                // After the Starter Pack's window, already bought once: still on sale, never yet seen.
                Wallet.Replace(new WalletState
                {
                    balance = 0,
                    starterGranted = true,
                    starterPackBought = true,
                    starterPackWindowStartTicks = DateTime.UtcNow.AddHours(-1).Ticks,
                    warChestBought = true
                });
                Assert.IsTrue(TreadShredStore.Ensure().WarChestOnSale, "on sale though bought (D-047-AC-02)");

                yield return EndMission(false);
                Assert.IsNull(Interstitial(), "the session's War Chest offer has been made (WarChestSessionSetup)");
                Assert.IsNull(ResultButton(), "not before the player has seen it");

                // The player sees the War Chest: its reveal opened (here from the upgrades screen's button) and closed.
                TreadShredWarChestOffer.ShowToBuy(TreadShredUi.FindFont(GameObject.Find("Canvas")));
                yield return new WaitForSecondsRealtime(WarChest.RevealSeconds * (WarChest.Items.Count + 6));
                ButtonLabelled("NOT NOW").onClick.Invoke();
                yield return null;
                Assert.IsTrue(Wallet.WarChestSeen, "every reveal marks it seen");
                foreach (var won in new[] { false, true })
                {
                    yield return EndMission(won);
                    var button = ResultButton();
                    Assert.IsNotNull(button, won ? "on a victory" : "on a failure");
                    StringAssert.StartsWith("WAR CHEST: ", button.GetComponentInChildren<Text>().text);
                    yield return Audit(won ? "War Chest button after a victory" : "War Chest button after a loss", findings);
                }

                ResultButton().onClick.Invoke();
                yield return new WaitForSecondsRealtime(WarChest.RevealSeconds * (WarChest.Items.Count + 6));
                Assert.IsNotNull(Interstitial(), "the reveal opens");
                var texts = Texts();
                Assert.Contains(WarChest.Subtitle, texts);
                Assert.IsTrue(texts.Any(t => t.StartsWith("GET THE WAR CHEST", StringComparison.Ordinal)), "the purchase");
                Assert.IsNull(ButtonLabelled(WarChest.TestDriveButton), "the purchase alone, no test drive");
                ButtonLabelled("NOT NOW").onClick.Invoke();
                yield return null;
                Assert.IsNull(Interstitial(), "NOT NOW closes it");
                Assert.IsNotNull(ResultButton(), "back on the result screen");
            }
            finally
            {
                if (Interstitial() != null)
                    UnityEngine.Object.Destroy(Interstitial());
                Time.timeScale = 1f;
                Wallet.Replace(JsonUtility.FromJson<WalletState>(saved));
            }
            Assert.IsEmpty(findings, ScreenAudit.Report(findings));
        }

        [UnityTest(Description = "D-047-AC-08: when FREE WAR CHEST arrives on a result screen after the player has seen the War Chest, WAR CHEST: <price> stays off that screen and returns on the next; buying the War Chest removes the button from the open result screen")]
        public IEnumerator FreeWarChestReplacesPaidResultButton()
        {
            var findings = new List<Finding>();
            var progression = TreadShredProgress.Ensure().Progression;
            var savedWallet = PlayerPrefs.GetString(WalletKey, JsonUtility.ToJson(new WalletState()));
            var savedProgression = JsonUtility.ToJson(progression.state);
            try
            {
                Wallet.Replace(new WalletState
                {
                    balance = 0,
                    starterGranted = true,
                    starterPackBought = true,
                    starterPackWindowStartTicks = DateTime.UtcNow.AddHours(-1).Ticks,
                    warChestSeen = true
                });
                progression.Replace(new ProgressionState { warChestChecked = true });
                Assert.IsTrue(TreadShredStore.Ensure().WarChestOnSale, "on sale before it is bought");

                WarChestArrivalSetup.Arrivals(true);
                TreadShredFreeWarChest.arrivals.target = 1;
                TreadShredFreeWarChest.arrivals.seen = 0;

                yield return EndMission(true);
                Assert.IsNotNull(ButtonLabelled(WarChest.FreeButton), "FREE WAR CHEST arrives on its schedule");
                Assert.IsNull(ResultButton(), "WAR CHEST: <price> never shares a result screen with FREE WAR CHEST");
                yield return Audit("free War Chest when already seen", findings);

                // The next result screen has no arrival (schedule resets to 2-4), so WAR CHEST: <price> is back alone.
                yield return EndMission(true);
                Assert.IsNull(ButtonLabelled(WarChest.FreeButton), "no arrival on the next screen");
                Assert.IsNotNull(ResultButton(), "WAR CHEST: <price> returns when FREE WAR CHEST does not arrive");

                // Buying the War Chest while the result screen is open removes its button at once (D-047-AC-02).
                Wallet.CreditPurchase(GemCatalog.WarChest.ProductId, "test-order-open-result");
                progression.EquipWarChest();
                yield return null;
                yield return null;
                Assert.IsNull(ResultButton(), "buying the War Chest removes WAR CHEST: <price> from the open result screen");
            }
            finally
            {
                if (Interstitial() != null)
                    UnityEngine.Object.Destroy(Interstitial());
                if (TreadShredFreeWarChest.Active || TreadShredFreeWarChest.Armed)
                    TreadShredFreeWarChest.End();
                WarChestArrivalSetup.Arrivals(false);
                Time.timeScale = 1f;
                progression.Replace(JsonUtility.FromJson<ProgressionState>(savedProgression));
                Wallet.Replace(JsonUtility.FromJson<WalletState>(savedWallet));
            }
            Assert.IsEmpty(findings, ScreenAudit.Report(findings));
        }
    }
}
