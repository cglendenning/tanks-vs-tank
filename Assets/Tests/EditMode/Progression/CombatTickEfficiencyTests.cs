using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace TreadShred.Progression.Tests
{
    public sealed class CombatTickEfficiencyTests
    {
        private static string Script(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "Script", relative));

        [Test(Description = "D-046-AC-04: enemy firing avoids per-shot FindObjectsByType scene scans and caches enemy and player colliders")]
        public void EnemyFiringUsesActiveEnemyRegistryInsteadOfSceneScans()
        {
            var code = Script("Enemy/BulletEnemy.cs");
            StringAssert.DoesNotContain("FindObjectsByType", code);
            StringAssert.Contains("ActiveEnemies", code);
            StringAssert.Contains("OnEnable()", code);
            StringAssert.Contains("OnDisable()", code);
            StringAssert.Contains("cachedPlayerTrigger", code);
        }

        [Test(Description = "D-027-AC-01: enemy movement, seekers, FOV scans, score HUD and audio avoid unnecessary per-frame allocations and lookups")]
        public void CombatTickLoopThrottlesNavMeshAndCachesHotReferences()
        {
            StringAssert.Contains("RepathInterval", Script("Enemy/MoveEnemy.cs"));
            StringAssert.Contains("RepathInterval", Script("Bullet/BulletFind.cs"));
            StringAssert.Contains("OverlapSphereNonAlloc", Script("Player/FieldOfView.cs"));
            StringAssert.DoesNotContain("Physics.OverlapSphere(", Script("Player/FieldOfView.cs"));
            StringAssert.Contains("lastDisplayedScore", Script("ManagerScore/ManagerScore.cs"));
            StringAssert.Contains("private AudioSource[] sources;", Script("Music/MusicManager.cs"));
        }
    }
}
