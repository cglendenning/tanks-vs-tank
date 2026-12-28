using System.IO;
using NUnit.Framework;
using TreadShred.Progression;
using UnityEngine;

namespace TreadShred.Economy.Tests
{
    public sealed class ChallengeRulesTests
    {
        [Test(Description = "D-028-AC-04: the challenge names the score with comma separators and ends with the friends' counted download page")]
        public void MessageNamesTheScoreAndTheCountedPage()
        {
            Assert.AreEqual("I scored 2,400 in Tread Shred. Can you beat it?\nhttps://tgtsgames.web.app/tread-shred/friend", ChallengeRules.Message(2400));
        }

        [Test(Description = "D-028-AC-01: the button is short, all caps and imperative")]
        public void TitleIsACommand()
        {
            Assert.AreEqual("CHALLENGE A FRIEND", ChallengeRules.Title);
        }

        [Test(Description = "D-016-AC-01: the player picks who gets the challenge in the phone's own share menu, and no contacts are read or messages sent for them")]
        public void ThePlayerPicksWhoGetsIt()
        {
            var android = File.ReadAllText(Path.Combine(Application.dataPath, "Script/Game/TreadShredChallenge.cs"));
            var ios = File.ReadAllText(Path.Combine(Application.dataPath, "Plugins/iOS/TreadShredShare.m"));
            StringAssert.Contains("\"createChooser\"", android);
            StringAssert.Contains("UIActivityViewController", ios);
            StringAssert.Contains("popover.sourceView", ios);
            foreach (var forbidden in new[] { "CNContact", "MFMessageCompose", "SmsManager", "READ_CONTACTS", "SEND_SMS" })
                StringAssert.DoesNotContain(forbidden, android + ios);
        }
    }
}
