using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace TreadShred.Progression.Tests
{
    public sealed class CombatPipelineTests
    {
        private static string Script(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "Script", relative));

        private static string ActiveCode(string relative)
        {
            var lines = File.ReadAllLines(Path.Combine(Application.dataPath, "Script", relative))
                .Where(l => !l.TrimStart().StartsWith("//"));
            return string.Join("\n", lines);
        }

        [Test(Description = "D-027-AC-01: no bullet script flushes PlayerPrefs synchronously to disk mid-combat, and ManagerScore persists progress when a mission ends or pauses")]
        public void NoMidCombatPlayerPrefsSave()
        {
            foreach (var shell in new[] { "Bullet/Bullet.cs", "Bullet/Bullet3.cs", "Bullet/BulletVong.cs", "Bullet/BulletFind.cs", "Bullet/ProjectileImpact.cs" })
            {
                var path = Path.Combine(Application.dataPath, "Script", shell);
                if (!File.Exists(path))
                    continue;
                StringAssert.DoesNotContain("PlayerPrefs.Save()", ActiveCode(shell), shell + " must not flush disk mid-combat");
            }
            var manager = ActiveCode("ManagerScore/ManagerScore.cs");
            StringAssert.Contains("OnApplicationPause", manager, "flushes CountKill if backgrounded mid-mission");
        }

        [Test(Description = "D-046-AC-06: every player bullet script including the default cannon checks target tier health and reports kills through EnemyKilled rather than Victory")]
        public void EveryPlayerShellUsesConsistentKillRules()
        {
            foreach (var shell in new[] { "Bullet/Bullet.cs", "Bullet/Bullet3.cs", "Bullet/BulletVong.cs", "Bullet/BulletFind.cs" })
            {
                var code = ActiveCode(shell);
                StringAssert.Contains("TreadShredTargetHealth.Survives(other.gameObject)", code, shell);
                StringAssert.DoesNotContain("ManagerScore.instance.Victory()", code, shell + " must report kills through EnemyKilled");
            }
        }

        [Test(Description = "D-027-AC-04: BulletVong plays explosion feedback once per kill rather than duplicating sound and vibration")]
        public void ArcShotPlaysExplosionOncePerKill()
        {
            var code = ActiveCode("Bullet/BulletVong.cs");
            Assert.LessOrEqual(Regex.Matches(code, @"ExplosionTank\(").Count, 1, "no duplicate explosion audio");
            Assert.LessOrEqual(Regex.Matches(code, @"\.Rung\(").Count, 1, "no duplicate vibration");
        }

        [Test(Description = "D-038-AC-02: PlayerMoverment routes mobile touch, desktop mouse, FireAt and Overdrive through one weapon switch")]
        public void SingleWeaponSwitchInPlayerMovement()
        {
            var code = ActiveCode("Player/PlayerMoverment.cs");
            Assert.AreEqual(1, Regex.Matches(code, @"switch\s*\(\s*typeplayer\s*\)").Count,
                "one shared weapon switch prevents mobile/desktop/Overdrive drift");
        }
    }
}
