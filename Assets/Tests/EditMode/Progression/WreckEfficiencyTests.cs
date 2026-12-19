using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace TreadShred.Progression.Tests
{
    public sealed class WreckEfficiencyTests
    {
        private static string Script(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "Script", relative));

        [Test(Description = "D-027-AC-02: wreck sparks, embers and decals reuse cached meshes and shared materials without CreatePrimitive, DestroyImmediate or leaked clones")]
        public void WreckAndDecalsAvoidPrimitiveSpikesAndMaterialLeaks()
        {
            var wreck = Script("Game/TreadShredWreck.cs");
            var look = Script("Game/TreadShredTankLook.cs");

            StringAssert.DoesNotContain("CreatePrimitive", wreck);
            StringAssert.DoesNotContain("DestroyImmediate", wreck);
            StringAssert.DoesNotContain("CreatePrimitive", look);
            StringAssert.DoesNotContain("DestroyImmediate", look);
            StringAssert.Contains("OnDestroy()", wreck);
            StringAssert.Contains("SetPropertyBlock", wreck);
            StringAssert.Contains("SetPropertyBlock", look);
        }
    }
}
