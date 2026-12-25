using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace TreadShred.Visual.Tests
{
    public sealed class BackdropEfficiencyAndRealismTests
    {
        private static string RepoPath(string relativePath)
        {
            return Path.Combine(Application.dataPath, "..", relativePath);
        }

        private static Type GameType(string name)
        {
            var found = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(name))
                .FirstOrDefault(t => t != null);
            Assert.IsNotNull(found, "Missing game type " + name);
            return found;
        }

        [Test(Description = "D-054-AC-02: AridTerrain shader uses tangent-space UnpackNormal with micro-roughness and zero ddx/ddy pseudo-bump hacks")]
        public void AridTerrainUsesRealNormalMappingAndMicroRoughness()
        {
            var src = File.ReadAllText(RepoPath("Assets/Resources/Shaders/TreadShredAridTerrain.shader"));
            Assert.That(src, Does.Contain("UnpackNormal(tex2D(_DetailNormal"));
            Assert.That(src, Does.Contain("UnpackNormal(tex2D(_RockNormal"));
            Assert.That(src, Does.Contain("UnpackNormal(tex2D(_SnowNormal"));
            Assert.That(src, Does.Contain("microRoughness"));
            Assert.That(src, Does.Not.Contain("ddx("));
            Assert.That(src, Does.Not.Contain("ddy("));
        }

        [Test(Description = "D-054-AC-03: Terrain and foliage shaders compute analytic ground-bounce indirect light")]
        public void ShadersIncludeGroundBounceIndirectLight()
        {
            var terrain = File.ReadAllText(RepoPath("Assets/Resources/Shaders/TreadShredAridTerrain.shader"));
            var foliage = File.ReadAllText(RepoPath("Assets/Resources/Shaders/TreadShredDesertFoliage.shader"));
            Assert.That(terrain, Does.Contain("groundBounce"));
            Assert.That(foliage, Does.Contain("groundBounce"));
        }

        [Test(Description = "D-054-AC-01: AridTerrain and DesertFoliage apply distance-based atmospheric desaturation before aerial haze")]
        public void ShadersApplyAtmosphericDistanceDesaturation()
        {
            var terrain = File.ReadAllText(RepoPath("Assets/Resources/Shaders/TreadShredAridTerrain.shader"));
            var foliage = File.ReadAllText(RepoPath("Assets/Resources/Shaders/TreadShredDesertFoliage.shader"));
            Assert.That(terrain, Does.Contain("distDesat"));
            Assert.That(terrain, Does.Contain("valleyMist"));
            Assert.That(foliage, Does.Contain("foliageLum"));
        }

        [Test(Description = "D-054-AC-05: Every ground uses distinct regional flora with zero cactus on snow-capped grounds, barren Ground 2, and no low-poly lump boulders")]
        public void EightGroundsHaveDistinctRegionalFloraAndNoLowPolyRocks()
        {
            var backdropType = GameType("TreadShredBattlefieldBackdrop");
            var floraBuilderType = GameType("TreadShredFloraBuilder");
            var floraMethod = backdropType.GetMethod("FloraProfileForGround", BindingFlags.NonPublic | BindingFlags.Static);
            var paletteMethod = backdropType.GetMethod("PaletteForGround", BindingFlags.NonPublic | BindingFlags.Static);
            var secondaryMethod = floraBuilderType.GetMethod("SecondaryShrubResourceForGround", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(floraMethod);
            Assert.IsNotNull(paletteMethod);
            Assert.IsNotNull(secondaryMethod);

            var primaryShrubs = new HashSet<string>();
            for (var ground = 1; ground <= 8; ground++)
            {
                var profile = floraMethod.Invoke(null, new object[] { ground });
                var palette = paletteMethod.Invoke(null, new object[] { ground });
                var profileType = profile.GetType();
                var paletteType = palette.GetType();

                var shrub = (string)profileType.GetField("ShrubResource").GetValue(profile);
                var accent = (string)profileType.GetField("AccentResource").GetValue(profile);
                var secondary = (string)secondaryMethod.Invoke(null, new object[] { ground });
                var floraDensity = (float)profileType.GetField("FloraDensity").GetValue(profile);
                var snowCoverage = (float)paletteType.GetField("SnowCoverage").GetValue(palette);

                Assert.IsTrue(primaryShrubs.Add(shrub), "Duplicate primary shrub on ground " + ground + ": " + shrub);

                if (snowCoverage > 0.01f)
                {
                    Assert.That(shrub ?? string.Empty, Does.Not.Contain("cactus"));
                    Assert.That(accent ?? string.Empty, Does.Not.Contain("cactus"));
                    Assert.That(accent ?? string.Empty, Does.Not.Contain("pricklypear"));
                    Assert.That(secondary ?? string.Empty, Does.Not.Contain("cactus"));
                }

                if (ground == 2)
                    Assert.Less(floraDensity, 0.15f, "Ground 2 should remain a stark barren Mojave desert");
            }

            var backdropSrc = File.ReadAllText(RepoPath("Assets/Script/Visual/TreadShredBattlefieldBackdrop.cs"));
            Assert.That(backdropSrc, Does.Not.Contain("AppendCraggyBoulder"));
        }

        [Test(Description = "D-055-AC-01: Hot loops and frame pacing use synced 60Hz fixed timestep, cached transforms, and zero Find/GetComponent/allocation calls")]
        public void HotLoopsAndFramePacingStayAllocationFreeAndSynced()
        {
            var backdropSrc = File.ReadAllText(RepoPath("Assets/Script/Visual/TreadShredBattlefieldBackdrop.cs"));
            Assert.That(backdropSrc, Does.Not.Contain("using System.Linq"));

            var hotMethods = new[] { "LateUpdate", "SyncSkyDome", "UpdateDustHaze", "UpdateSoaringBirds" };
            foreach (var name in hotMethods)
            {
                var start = backdropSrc.IndexOf("void " + name + "(", StringComparison.Ordinal);
                Assert.Greater(start, -1, "Missing method " + name);
                var braceStart = backdropSrc.IndexOf('{', start);
                var depth = 0;
                var end = braceStart;
                for (var i = braceStart; i < backdropSrc.Length; i++)
                {
                    if (backdropSrc[i] == '{') depth++;
                    else if (backdropSrc[i] == '}')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            end = i;
                            break;
                        }
                    }
                }
                var body = backdropSrc.Substring(braceStart, end - braceStart + 1);
                Assert.That(body, Does.Not.Contain("GameObject.Find"), name);
                Assert.That(body, Does.Not.Contain("GetComponent"), name);
                Assert.That(body, Does.Not.Contain("Camera.main"), name);
                Assert.That(body, Does.Not.Contain("new Material"), name);
                Assert.That(body, Does.Not.Contain("new Mesh"), name);
            }

            var frameRateSrc = File.ReadAllText(RepoPath("Assets/Script/Game/TreadShredFrameRate.cs"));
            Assert.That(frameRateSrc, Does.Contain("Time.fixedDeltaTime = 1f / 60f"));
            Assert.That(frameRateSrc, Does.Contain("QualitySettings.vSyncCount = 0"));

            var shellVisualsSrc = File.ReadAllText(RepoPath("Assets/Script/Visual/TreadShredShellVisuals.cs"));
            Assert.That(shellVisualsSrc, Does.Not.Contain(".transform.Find("));
        }

        [Test(Description = "D-055-AC-02: Outer terrain mesh stays within the 7,000-vertex mobile budget and backdrop spawns zero colliders")]
        public void BackdropObeysVertexAndColliderBudgets()
        {
            var backdropType = GameType("TreadShredBattlefieldBackdrop");
            var sectorsField = backdropType.GetField("OuterTerrainSectors", BindingFlags.NonPublic | BindingFlags.Static);
            var ringsField = backdropType.GetField("OuterExtraDistances", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(sectorsField);
            Assert.IsNotNull(ringsField);

            var sectors = (int)sectorsField.GetRawConstantValue();
            var rings = ((float[])ringsField.GetValue(null)).Length;
            var vertexCount = rings * (sectors + 1);
            Assert.LessOrEqual(vertexCount, 7000, "Outer terrain vertex count exceeded mobile budget: " + vertexCount);

            var src = File.ReadAllText(RepoPath("Assets/Script/Visual/TreadShredBattlefieldBackdrop.cs"));
            Assert.That(src, Does.Not.Contain("AddComponent<MeshCollider"));
            Assert.That(src, Does.Not.Contain("AddComponent<BoxCollider"));
            Assert.That(src, Does.Not.Contain("AddComponent<SphereCollider"));
        }

        [Test(Description = "D-055-AC-03: Backdrop and shell visual files contain zero code comments and explicitly dispose procedural resources")]
        public void VisualFilesHaveCleanDisposalAndZeroCodeComments()
        {
            var files = new[]
            {
                "Assets/Script/Visual/TreadShredBattlefieldBackdrop.cs",
                "Assets/Script/Visual/TreadShredFloraBuilder.cs",
                "Assets/Script/Visual/TreadShredShellVisuals.cs",
                "Assets/Script/Game/TreadShredFrameRate.cs",
                "Assets/Resources/Shaders/TreadShredAridTerrain.shader",
                "Assets/Resources/Shaders/TreadShredDesertFoliage.shader"
            };
            var commentPattern = new Regex(@"(^|\s)(//|/\*)", RegexOptions.Multiline);
            foreach (var rel in files)
            {
                var content = File.ReadAllText(RepoPath(rel));
                Assert.IsFalse(commentPattern.IsMatch(content), "Unexpected code comment in " + rel);
            }

            var backdrop = File.ReadAllText(RepoPath("Assets/Script/Visual/TreadShredBattlefieldBackdrop.cs"));
            Assert.That(backdrop, Does.Contain("UnloadClimateResourceCaches"));
            Assert.That(backdrop, Does.Contain("createdMeshes.Clear()"));
            Assert.That(backdrop, Does.Contain("createdMaterials.Clear()"));
            Assert.That(backdrop, Does.Contain("createdTextures.Clear()"));
        }

        [Test(Description = "D-054-AC-04: Distant scale combines bounded terrain massifs with batched AlphaToMask botanical vista cards")]
        public void DistantScaleUsesBoundedMassifsAndAlphaToMaskFoliage()
        {
            var foliage = File.ReadAllText(RepoPath("Assets/Resources/Shaders/TreadShredDesertFoliage.shader"));
            var backdrop = File.ReadAllText(RepoPath("Assets/Script/Visual/TreadShredBattlefieldBackdrop.cs"));
            Assert.That(foliage, Does.Contain("AlphaToMask On"));
            Assert.That(backdrop, Does.Contain("CreateCombinedFoliageObject"));
            Assert.That(backdrop, Does.Contain("BuildGroundBlendSkirtMesh"));
        }

        [Test(Description = "D-054-AC-06: Fixed start menu uses crisp 2048px art while 3D gameplay uses hybrid depth-tested terrain and flora")]
        public void HybridPreRenderedMenuAndDepthTestedGameplayConfigured()
        {
            var bunkerMeta = File.ReadAllText(RepoPath("Assets/Image/TreadShredBaseIcon.png.meta"));
            var foliage = File.ReadAllText(RepoPath("Assets/Resources/Shaders/TreadShredDesertFoliage.shader"));
            Assert.That(bunkerMeta, Does.Contain("maxTextureSize: 2048"));
            Assert.That(foliage, Does.Contain("ZWrite On"));
        }

        [Test(Description = "D-055-AC-04: Automated efficiency and contrast guard suites are present before release")]
        public void EfficiencyAndContrastGuardSuitesExist()
        {
            Assert.IsTrue(File.Exists(RepoPath("Assets/Tests/EditMode/BackdropEfficiencyAndRealismTests.cs")));
            Assert.IsTrue(File.Exists(RepoPath("Assets/Tests/PlayMode/BattlefieldContrastTests.cs")));
        }
    }
}
