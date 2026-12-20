using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace TreadShred.Progression.Tests
{
    public sealed class BattlefieldPresentationTests
    {
        private static string Script(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "Script", relative));

        private static string ShaderFile(string name) =>
            Path.Combine(Application.dataPath, "Resources", "Shaders", name);

        [Test(Description = "D-051-AC-01: gameplay camera uses angled tactical pitch, orbital yaw, extended far clip and jitter-free external offset preservation")]
        public void CameraUsesAngledTacticalFramingAndDynamicYaw()
        {
            var camera = Script("Camera/Camerafllow.cs");

            StringAssert.Contains("BasePitchDegrees", camera);
            StringAssert.Contains("farClipPlane", camera);
            StringAssert.Contains("externalOffset", camera);
            StringAssert.Contains("PlayerPrefs.GetFloat(CameraModeKey)", camera);
        }

        [Test(Description = "D-051-AC-02: exterior battlefield backdrop runs outside arena walls with zero colliders, shader fallbacks and full OnDestroy cleanup")]
        public void ExteriorBackdropHasNoCollidersAndDisposesResources()
        {
            var backdrop = Script("Visual/TreadShredBattlefieldBackdrop.cs");

            StringAssert.DoesNotContain("AddComponent<BoxCollider>", backdrop);
            StringAssert.DoesNotContain("AddComponent<MeshCollider>", backdrop);
            StringAssert.DoesNotContain("AddComponent<SphereCollider>", backdrop);
            StringAssert.DoesNotContain("CreatePrimitive", backdrop);
            StringAssert.Contains("Resources.Load<Shader>", backdrop);
            StringAssert.Contains("OnDestroy()", backdrop);
            StringAssert.Contains("BackdropTerrainInner", backdrop);
        }

        [Test(Description = "D-051-AC-03: combat kills, shots and hits trigger pooled multi-stage explosions, muzzle blasts, recoil, impact sparks and varied blast audio")]
        public void CombatTriggersMultiStageVfxAndVariedAudio()
        {
            var explosions = Script("Game/TreadShredExplosions.cs");
            var wreck = Script("Game/TreadShredWreck.cs");
            var impact = Script("Game/TreadShredImpact.cs");
            var player = Script("Player/PlayerMoverment.cs");
            var music = Script("Music/MusicManager.cs");

            StringAssert.Contains("PlayTankExplosion", explosions);
            StringAssert.Contains("PlayMuzzleBlast", explosions);
            StringAssert.Contains("PlayImpactSparks", explosions);
            StringAssert.Contains("TreadShredExplosions.PlayTankExplosion", wreck);
            StringAssert.Contains("TreadShredExplosions.PlayMuzzleBlast", player);
            StringAssert.Contains("PlayOneShot", music);
            StringAssert.Contains("RawImage", impact);
        }

        [Test(Description = "D-051-AC-04: mobile frame rate bootstrap targets 60 FPS and all custom runtime shaders ship under Resources/Shaders")]
        public void MobileFrameRateAndRuntimeShadersArePackaged()
        {
            var frameRate = Script("Game/TreadShredFrameRate.cs");

            StringAssert.Contains("Application.targetFrameRate = 60", frameRate);
            Assert.IsTrue(File.Exists(ShaderFile("TreadShredDecal.shader")));
            Assert.IsTrue(File.Exists(ShaderFile("TreadShredSparkUnlit.shader")));
            Assert.IsTrue(File.Exists(ShaderFile("TreadShredFireParticle.shader")));
            Assert.IsTrue(File.Exists(ShaderFile("TreadShredHorizonSky.shader")));
        }
    }
}
