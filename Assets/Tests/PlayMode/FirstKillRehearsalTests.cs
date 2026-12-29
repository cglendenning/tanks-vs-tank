using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TreadShred.Screens.Tests
{
    public sealed class FirstKillRehearsalTests
    {
        private static readonly string[] WreckageNames =
        {
            "Tread Shred Fire Flash", "Tread Shred Spark", "Tread Shred Scorch", "Tread Shred Blast Ring",
            "Tread Shred Tank Explosion", "Tread Shred Muzzle Blast", "Tread Shred Impact Sparks"
        };

        private static bool FlashIsLit() =>
            Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Any(l => l.name == "Tread Shred Fire Flash" && l.isActiveAndEnabled);

        private static bool BurningWreckIsDrawn() =>
            Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Any(r => r.name.EndsWith(" fragment") && r.sharedMaterials.All(m => m.IsKeywordEnabled("_EMISSION")));

        [UnityTest(Description = "D-055-AC-01: the mission camera draws one full tank kill during the countdown, so the first real kill compiles no new shaders mid-battle, and the rehearsal leaves no wreckage, light or lost tank behind")]
        public IEnumerator CountdownRehearsesTheFirstKillAndLeavesNoTrace()
        {
            LogAssert.ignoreFailingMessages = true;
            var rehearsedDuringCountdown = false;
            var tanksAtLoad = 0;
            void AfterRender(Camera camera)
            {
                if (Time.timeScale == 0f && camera.CompareTag("MainCamera") && FlashIsLit() && BurningWreckIsDrawn())
                    rehearsedDuringCountdown = true;
            }

            Camera.onPostRender += AfterRender;
            try
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene("Lv1");
                yield return null;
                tanksAtLoad = Object.FindObjectsByType<BulletEnemy>(FindObjectsSortMode.None).Length;
                yield return null;
                yield return null;
                yield return null;
            }
            finally
            {
                Camera.onPostRender -= AfterRender;
            }

            if (BattlefieldCapture.Available)
                Assert.IsTrue(rehearsedDuringCountdown, "the mission camera drew a burning wreck lit by the fire flash while the countdown held the battle");
            Assert.Greater(tanksAtLoad, 0, "the mission has enemy tanks");
            Assert.AreEqual(tanksAtLoad, Object.FindObjectsByType<BulletEnemy>(FindObjectsSortMode.None).Length, "every enemy tank is still there");
            Assert.AreEqual(0f, Time.timeScale, "the countdown is still running");
            var leftovers = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t => WreckageNames.Contains(t.name) || t.name.EndsWith(" fragment") || t.name.EndsWith(" wreck"))
                .Select(t => t.name).ToArray();
            Assert.IsEmpty(leftovers, "nothing from the rehearsal stays in the mission");
        }
    }
}
