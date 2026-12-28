using System.IO;
using System.Xml.Linq;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TreadShred.Economy.Tests
{
    public sealed class ChallengeOrientationTests
    {
        private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

        [Test(Description = "D-013: on Android the share menu opens over a private portrait screen while the game stays locked to landscape")]
        public void AndroidSharesInPortraitAndPlaysInLandscape()
        {
            var activities = XDocument.Load(Path.Combine(Application.dataPath, "Plugins/Android/AndroidManifest.xml"))
                .Descendants("activity").ToDictionary(a => a.Attribute(Android + "name").Value);
            var share = activities["com.tgts.treadshred.TreadShredShareActivity"];
            Assert.AreEqual("portrait", share.Attribute(Android + "screenOrientation").Value);
            Assert.AreEqual("false", share.Attribute(Android + "exported").Value);
            Assert.AreEqual("landscape", activities["com.unity3d.player.UnityPlayerActivity"].Attribute(Android + "screenOrientation").Value);
        }

        [Test(Description = "D-013: on iPhone and iPad the share menu asks for portrait, and closing it asks for landscape again")]
        public void AppleSharesInPortraitAndReturnsToLandscape()
        {
            var source = File.ReadAllText(Path.Combine(Application.dataPath, "Plugins/iOS/TreadShredShare.m"));
            StringAssert.Contains("TreadShredRotate(screen, UIInterfaceOrientationMaskPortrait)", source);
            StringAssert.Contains("TreadShredRotate(game, UIInterfaceOrientationMaskLandscape)", source);
        }
    }
}
