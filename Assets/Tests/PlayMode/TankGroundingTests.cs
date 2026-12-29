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

        [UnityTest(Description = "D-054-AC-03: at every time of day the tank light shines from the sun or moon drawn in the sky and the shadow falls directly away from it")]
        public IEnumerator LightAndShadowFollowTheSunOrMoonInTheSky()
        {
            foreach (var mission in new[] { 1, 2, 3, 4, 31 })
            {
                yield return Load(mission);
                var sky = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                    .Select(r => r.sharedMaterial).First(m => m != null && m.shader.name == "TreadShred/HorizonSky").GetVector("_SunDir");
                var away = new Vector2(-sky.x, -sky.z).normalized;
                var light = GameObject.Find(TreadShredTankLook.TankLightName).transform.forward;
                var cast = Shader.GetGlobalVector("_TreadShredShadowCast");
                Assert.Greater(Vector2.Dot(away, new Vector2(light.x, light.z).normalized), 0.999f, "mission " + mission + ": the tank light shines from the sun or moon");
                Assert.Greater(Vector2.Dot(away, new Vector2(cast.x, cast.z).normalized), 0.999f, "mission " + mission + ": the shadow falls away from the sun or moon");
                Assert.AreEqual(new Vector2(light.x, light.z).magnitude / -light.y, new Vector2(cast.x, cast.z).magnitude, 0.01f, "mission " + mission + ": the shadow is as long as the light is low");
            }
        }

        [UnityTest(Description = "D-054-AC-03: in the horizon view the shadow starts right at the treads with no lit ground between them, so the tank never looks like it hovers")]
        public IEnumerator ShadowStartsAtTheTreads()
        {
            if (!BattlefieldCapture.Available)
                Assert.Ignore("measured on rendered frames: run with a graphics device (scripts/run-unity-tests.sh playmode --screenshots DIR)");
            foreach (var mission in new[] { 1, 31 })
            {
                yield return Load(mission);
                Camerafllow.SetSavedView(HorizonView);
                var camera = Camera.main;
                var renderers = PlayerMoverment.instance.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToList();
                var fieldOfView = camera.fieldOfView;
                camera.transform.LookAt(PlayerMoverment.instance.transform.position);
                camera.fieldOfView = 9f;
                var shown = BattlefieldCapture.Render(camera);
                renderers.ForEach(r => r.enabled = r.name != ShadowName);
                var unshadowed = BattlefieldCapture.Render(camera);
                renderers.ForEach(r => r.enabled = r.name.EndsWith("TrackBelt"));
                var treads = BattlefieldCapture.Render(camera);
                renderers.ForEach(r => r.enabled = false);
                var empty = BattlefieldCapture.Render(camera);
                renderers.ForEach(r => r.enabled = true);
                camera.fieldOfView = fieldOfView;
                var columns = 0;
                var light = 0f;
                for (var x = 0; x < BattlefieldCapture.Width; x++)
                {
                    var below = LowestChangedPixel(treads, empty, x) - 2 * BattlefieldCapture.Width;
                    if (below < 0)
                        continue;
                    columns++;
                    light += Mathf.Min(1f, Luminance(shown[below]) / Mathf.Max(0.001f, Luminance(unshadowed[below])));
                }
                Debug.Log("[Grounding] mission " + mission + " light left at the treads: " + (light / columns).ToString("F3") + " over " + columns + " columns");
                Assert.Greater(columns, 30, "mission " + mission + ": the treads are in view");
                Assert.Less(light / columns, 0.6f, "mission " + mission + ": share of light left on the ground touching the treads");
            }
        }

        [UnityTest(Description = "D-054-AC-03: seen from above, the tank's shadow has the outline and depth of the shadow the engine itself computes for the same light, with no halo around it and the ground still visible through it")]
        public IEnumerator ShadowMatchesTheEnginesOwnShadow()
        {
            if (!BattlefieldCapture.Available)
                Assert.Ignore("measured on rendered frames: run with a graphics device (scripts/run-unity-tests.sh playmode --screenshots DIR)");
            var shadows = QualitySettings.shadows;
            var resolution = QualitySettings.shadowResolution;
            var distance = QualitySettings.shadowDistance;
            var cascades = QualitySettings.shadowCascades;
            foreach (var mission in new[] { 1, 2, 3, 4, 31 })
            {
                yield return Load(mission);
                Time.timeScale = 0f;
                var camera = Camera.main;
                camera.transform.position = PlayerMoverment.instance.transform.position + new Vector3(0f, 14f, -8f);
                camera.transform.LookAt(PlayerMoverment.instance.transform.position);
                camera.fieldOfView = 22f;
                var parts = PlayerMoverment.instance.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToList();
                var contact = parts.Where(r => r.name == ShadowName).ToList();
                var tank = parts.Except(contact).ToList();
                var floor = GameObject.Find(TreadShredGround.FloorPath).GetComponent<Renderer>();
                foreach (var other in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r != floor && !parts.Contains(r)))
                    other.enabled = false;
                var shown = BattlefieldCapture.Render(camera);
                contact.ForEach(r => r.enabled = false);
                var bare = BattlefieldCapture.Render(camera);
                tank.ForEach(r => r.enabled = false);
                var ground = BattlefieldCapture.Render(camera);
                tank.ForEach(r => r.enabled = true);

                foreach (var other in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    other.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var light = GameObject.Find(TreadShredTankLook.TankLightName).GetComponent<Light>();
                light.cullingMask = ~0;
                light.shadows = LightShadows.Hard;
                light.shadowBias = 0.01f;
                light.shadowNormalBias = 0f;
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
                QualitySettings.shadowDistance = 70f;
                QualitySettings.shadowCascades = 1;
                var unshaded = BattlefieldCapture.Render(camera);
                tank.ForEach(r => r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On);
                var shaded = BattlefieldCapture.Render(camera);
                QualitySettings.shadows = shadows;
                QualitySettings.shadowResolution = resolution;
                QualitySettings.shadowDistance = distance;
                QualitySettings.shadowCascades = cascades;

                var both = 0;
                var either = 0;
                var lightLeft = 0f;
                for (var i = 0; i < ground.Length; i++)
                {
                    if (Math.Abs(Luminance(ground[i]) - Luminance(bare[i])) > 0.01f)
                        continue;
                    var mine = Luminance(shown[i]) / Mathf.Max(0.004f, Luminance(bare[i]));
                    var engine = Luminance(shaded[i]) / Mathf.Max(0.004f, Luminance(unshaded[i]));
                    if (mine < 0.8f || engine < 0.8f)
                        either++;
                    if (mine >= 0.8f || engine >= 0.8f)
                        continue;
                    both++;
                    lightLeft += mine;
                }
                Debug.Log("[Grounding] mission " + mission + " shadow overlap " + (both / (float)either).ToString("F3") + " light left " + (lightLeft / both).ToString("F3") + " pixels " + both);
                Assert.Greater(both, 3000, "mission " + mission + ": the shadow is in view");
                Assert.Greater(both / (float)either, 0.8f, "mission " + mission + ": overlap of the shadow with the engine's own shadow");
                Assert.That(lightLeft / both, Is.InRange(0.4f, 0.7f), "mission " + mission + ": light left in the shadow, so the ground shows through");
            }
        }

        private static int LowestChangedPixel(Color[] shown, Color[] empty, int x)
        {
            for (var i = x; i < shown.Length; i += BattlefieldCapture.Width)
            {
                if (Math.Abs(Luminance(shown[i]) - Luminance(empty[i])) > 0.03f)
                    return i;
            }
            return -1;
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
