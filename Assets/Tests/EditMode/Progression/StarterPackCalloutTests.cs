using System;
using System.IO;
using NUnit.Framework;
using TreadShred.Economy;
using UnityEngine;

namespace TreadShred.Progression.Tests
{
    // The Starter Pack's interstitial opens by itself once; after that the result screen's pulsing callout sells it (D-037-AC-04).
    public sealed class StarterPackCalloutTests
    {
        // Round-trips through JsonUtility, as PlayerPrefs and the cloud snapshot do, so a reload sees only saved fields.
        private sealed class JsonWalletStore : IWalletStore
        {
            private string saved;
            public WalletState Load() => saved == null ? null : JsonUtility.FromJson<WalletState>(saved);
            public void Save(WalletState state) => saved = JsonUtility.ToJson(state);
        }

        private static string Script(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "Script", relative));

        [Test(Description = "D-037-AC-04: the interstitial opens by itself only once: the wallet records it shown, saved and restored, and a reset forgets it; after that only the result screen's callout opens it")]
        public void InterstitialOpensByItselfOnce()
        {
            var store = new JsonWalletStore();
            var wallet = new GemWallet(store);
            Assert.IsFalse(wallet.StarterPackShown);
            wallet.MarkStarterPackShown();
            Assert.IsTrue(new GemWallet(store).StarterPackShown, "saved with the wallet");
            var restored = new GemWallet(new JsonWalletStore());
            restored.Replace(JsonUtility.FromJson<WalletState>(JsonUtility.ToJson(new WalletState { starterPackShown = true })));
            Assert.IsTrue(restored.StarterPackShown, "restored from a cloud save (D-025)");
            wallet.Replace(new WalletState());
            Assert.IsFalse(wallet.StarterPackShown, "a reset (D-044) brings it back");

            // Once by itself, then the callout and a tap opening it, on real screens: PlayMode StarterPackCalloutScreenTests.
            Assert.IsTrue(StarterPackPitch.OpensByItself(shownBefore: false, onSale: true, alreadyOpen: false));
            Assert.IsFalse(StarterPackPitch.OpensByItself(shownBefore: true, onSale: true, alreadyOpen: false), "by itself only once");
            Assert.IsFalse(StarterPackPitch.OpensByItself(shownBefore: false, onSale: false, alreadyOpen: false), "only while on sale");
            Assert.IsFalse(StarterPackPitch.OpensByItself(shownBefore: false, onSale: true, alreadyOpen: true), "never twice at once");
            Assert.IsTrue(StarterPackPitch.Opens(onSale: true, alreadyOpen: false), "the callout opens it however often it was shown");
            Assert.IsFalse(StarterPackPitch.Opens(onSale: false, alreadyOpen: false), "only while on sale");
            Assert.IsFalse(StarterPackPitch.Opens(onSale: true, alreadyOpen: true), "never twice at once");
        }

        [Test(Description = "D-052-AC-01: the result screen's callout reads STARTER PACK and ENDS IN <m:ss> with a calm, non-accelerating highlight instead of a frantic countdown pulse")]
        public void CalloutPulsesHarderAsTimeRunsDown()
        {
            Assert.AreEqual("STARTER PACK\nENDS IN 14:32", StarterPackPitch.CalloutLabel(TimeSpan.FromSeconds(872)));
            Assert.AreEqual(0f, StarterPackPitch.Urgency(TimeSpan.FromMinutes(20)), "a clock set back is never calmer than the whole window");
            for (var minutes = 15; minutes >= 0; minutes--)
            {
                var left = TimeSpan.FromMinutes(minutes);
                Assert.AreEqual(0.35f, StarterPackPitch.PulseRate(left), 1e-5f, minutes + " minutes left: stays calm and steady");
                Assert.AreEqual(0.18f, StarterPackPitch.PulseStrength(left), 1e-5f, minutes + " minutes left: never strobes aggressively");
            }
        }
    }
}
