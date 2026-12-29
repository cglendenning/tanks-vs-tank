using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TreadShred.Screens.Tests
{
    public sealed class TankGroundingTests
    {
        private const string ShadowName = "Tread Shred Contact Shadow";
        private const string BurstName = "Tread Shred Ground Burst";
        private const int HorizonView = 0;
        private const int LightSamples = 5;
        private const int NearestShadowPixels = 10;
        private static readonly string[] ViewNames = { "horizon", "angled", "classic" };

        private int savedView;

        [SetUp]
        public void RememberView()
        {
            savedView = Camerafllow.SavedView;
        }

        [TearDown]
        public void RestoreView()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            Camerafllow.SetSavedView(savedView);
        }

        private static IEnumerator Load(int mission)
        {
            LogAssert.ignoreFailingMessages = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Lv" + mission);
            for (var frame = 0; frame < 4; frame++)
                yield return null;
        }

        private static List<GameObject> Tanks() =>
            UnityEngine.Object.FindObjectsByType<MoveEnemy>(FindObjectsSortMode.None).Select(m => m.gameObject)
                .Concat(UnityEngine.Object.FindObjectsByType<EnemyRed>(FindObjectsSortMode.None).Select(m => m.gameObject))
                .Append(PlayerMoverment.instance.gameObject).Distinct().ToList();

        private static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        [UnityTest(Description = "D-054-AC-03: the player and every enemy type rest their treads on the arena floor, pressed slightly into it, with a soft shadow cast by every model part and both treads, one occlusion patch and no colliders")]
        public IEnumerator EveryTankRestsOnTheFloorWithItsOwnContact()
        {
            foreach (var mission in new[] { 1, 7, 18, 40 })
            {
                yield return Load(mission);
                var floor = GameObject.Find(TreadShredGround.FloorPath).GetComponent<Renderer>().bounds.max.y;
                foreach (var tank in Tanks())
                {
                    var label = "mission " + mission + " " + tank.name;
                    var belts = tank.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.EndsWith("TrackBelt")).ToList();
                    Assert.AreEqual(2, belts.Count, label + " has two treads");
                    foreach (var belt in belts)
                        Assert.That(belt.bounds.min.y - floor, Is.InRange(-0.12f, -0.02f), label + " tread height above the floor");
                    var contact = tank.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == ShadowName).ToList();
                    Assert.AreEqual(TreadShredTankLook.ModelParts(tank).Count * LightSamples + 2 * LightSamples + 1, contact.Count, label + " contact renderers");
                    Assert.IsTrue(contact.All(r => r.GetComponent<Collider>() == null), label + " contact has no colliders");
                    Assert.IsTrue(contact.All(r => r.sharedMaterial != null && r.sharedMaterial.shader.isSupported), label + " contact shaders");
                }
            }
        }

        [UnityTest(Description = "D-054-AC-03: in the horizon, angled and classic views the player's contact shadow visibly darkens the ground beside the tank, by day and by night")]
        public IEnumerator ContactShadowIsVisibleInEveryView()
        {
            if (!BattlefieldCapture.Available)
                Assert.Ignore("measured on rendered frames: run with a graphics device (scripts/run-unity-tests.sh playmode --screenshots DIR)");
            foreach (var mission in new[] { 1, 31 })
            {
                yield return Load(mission);
                var camera = Camera.main;
                var contact = PlayerMoverment.instance.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == ShadowName).ToList();
                for (var view = 0; view < ViewNames.Length; view++)
                {
                    Camerafllow.SetSavedView(view);
                    var shown = BattlefieldCapture.Render(camera);
                    contact.ForEach(r => r.enabled = false);
                    var bare = BattlefieldCapture.Render(camera);
                    contact.ForEach(r => r.enabled = true);
                    var darkened = 0;
                    for (var i = 0; i < shown.Length; i++)
                    {
                        if (Luminance(shown[i]) < Luminance(bare[i]) * 0.75f)
                            darkened++;
                    }
                    Assert.Greater(darkened, 400, "mission " + mission + " " + ViewNames[view] + " view: pixels darkened by the shadow");
                }
            }
        }

        [UnityTest(Description = "D-054-AC-03: the shadow falls the way the tank's own light travels, away from the camera, so in the horizon view no shadow lies in front of the treads and the tank never looks like it hovers")]
        public IEnumerator ShadowFollowsTheTankLightAndNeverLiesInFront()
        {
            foreach (var mission in new[] { 1, 31 })
            {
                yield return Load(mission);
                var light = GameObject.Find(TreadShredTankLook.TankLightName).transform.forward;
                var cast = Shader.GetGlobalVector("_TreadShredShadowCast");
                Assert.Greater(Vector2.Dot(new Vector2(light.x, light.z).normalized, new Vector2(cast.x, cast.z).normalized), 0.999f, "shadow direction matches the light");
                Assert.Greater(cast.z, 0f, "the shadow falls away from the camera");
                if (!BattlefieldCapture.Available)
                    continue;
                Camerafllow.SetSavedView(HorizonView);
                var camera = Camera.main;
                var renderers = PlayerMoverment.instance.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToList();
                var contact = renderers.Where(r => r.name == ShadowName).ToList();
                var shown = BattlefieldCapture.Render(camera);
                contact.ForEach(r => r.enabled = false);
                var unshadowed = BattlefieldCapture.Render(camera);
                renderers.ForEach(r => r.enabled = false);
                var empty = BattlefieldCapture.Render(camera);
                renderers.ForEach(r => r.enabled = true);
                var gap = LowestRow(unshadowed, empty) - LowestRow(shown, unshadowed);
                Debug.Log("[Grounding] mission " + mission + " shadow in front of the treads: " + gap + " px");
                Assert.Less(gap, NearestShadowPixels, "mission " + mission + ": pixels of shadow in front of the treads");
            }
        }

        private static int LowestRow(Color[] shown, Color[] bare)
        {
            for (var i = 0; i < shown.Length; i++)
            {
                if (Math.Abs(Luminance(shown[i]) - Luminance(bare[i])) > 0.03f)
                    return i / BattlefieldCapture.Width;
            }
            return BattlefieldCapture.Height;
        }

        [UnityTest(Description = "D-051-AC-03: a landing arc shell bursts out of the ground as pooled fire, soil and smoke, reads as a volume in the horizon view, scorches the floor and clears within seven seconds")]
        public IEnumerator ArcShellBurstsOutOfTheGround()
        {
            yield return Load(12);
            foreach (var gun in UnityEngine.Object.FindObjectsByType<BulletEnemy>(FindObjectsSortMode.None))
                gun.enabled = false;
            foreach (var thrower in UnityEngine.Object.FindObjectsByType<EnemyRed>(FindObjectsSortMode.None))
                thrower.gameObject.SetActive(false);
            foreach (var countdown in UnityEngine.Object.FindObjectsByType<Count>(FindObjectsSortMode.None))
                countdown.Letstart();
            Time.timeScale = 1f;
            Time.captureDeltaTime = 1f / 30f;
            Camerafllow.SetSavedView(HorizonView);
            var player = PlayerMoverment.instance;
            var floor = GameObject.Find(TreadShredGround.FloorPath).GetComponent<Renderer>().bounds.max.y;
            player.typeplayer = PlayerMoverment.PlayerType.banvong;
            player.FireAt(player.transform.position + new Vector3(-6f, 0f, 1.5f));

            GameObject burst = null;
            for (var frame = 0; frame < 240 && burst == null; frame++)
            {
                yield return null;
                burst = GameObject.Find(BurstName);
            }
            Assert.IsNotNull(burst, "the shell's landing plays the ground burst");
            Assert.AreEqual(floor, burst.transform.position.y, 0.01f, "the burst starts at the floor");
            var scorch = GameObject.Find("Tread Shred Scorch");
            Assert.IsNotNull(scorch, "the landing scorches the ground");
            Assert.Greater(scorch.transform.position.y, floor, "the scorch lies above the floor, where it can be seen");

            for (var frame = 0; frame < 7; frame++)
                yield return null;
            if (BattlefieldCapture.Available)
            {
                Time.timeScale = 0f;
                var camera = Camera.main;
                var shown = BattlefieldCapture.Render(camera, "arc-burst-horizon");
                var parts = burst.GetComponentsInChildren<ParticleSystemRenderer>();
                foreach (var part in parts)
                    part.enabled = false;
                var bare = BattlefieldCapture.Render(camera);
                foreach (var part in parts)
                    part.enabled = true;
                Time.timeScale = 1f;
                var size = ChangedSize(shown, bare);
                Assert.Greater(size.x, 20, "the burst is on screen");
                Assert.Greater(size.y, size.x * 0.6f, "the burst stands up from the ground instead of lying flat: " + size);
            }

            for (var frame = 0; frame < 210; frame++)
                yield return null;
            Assert.IsNull(GameObject.Find(BurstName), "the burst is back in its pool within seven seconds");
        }

        [UnityTest(Description = "D-027-AC-02: a destroyed enemy leaves its scorch on top of the arena floor, not hidden under it")]
        public IEnumerator KilledTankScorchesTheVisibleGround()
        {
            yield return Load(1);
            var floor = GameObject.Find(TreadShredGround.FloorPath).GetComponent<Renderer>().bounds.max.y;
            TreadShredWreck.Spawn(UnityEngine.Object.FindFirstObjectByType<MoveEnemy>().gameObject, null);
            var scorchHeight = GameObject.Find("Tread Shred Scorch").transform.position.y;
            TreadShredWreck.ClearWreckage();
            TreadShredExplosions.ReleaseActive();
            Assert.Greater(scorchHeight, floor);
        }

        private static Vector2Int ChangedSize(Color[] shown, Color[] bare)
        {
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            for (var i = 0; i < shown.Length; i++)
            {
                if (Math.Abs(Luminance(shown[i]) - Luminance(bare[i])) < 0.08f)
                    continue;
                var at = new Vector2Int(i % BattlefieldCapture.Width, i / BattlefieldCapture.Width);
                min = Vector2Int.Min(min, at);
                max = Vector2Int.Max(max, at);
            }
            return max.x < min.x ? Vector2Int.zero : max - min;
        }
    }
}
