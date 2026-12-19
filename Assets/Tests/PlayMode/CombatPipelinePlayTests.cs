using System.Collections;
using System.Linq;
using NUnit.Framework;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TreadShred.Screens.Tests
{
    public sealed class CombatPipelinePlayTests
    {
        private static IEnumerator LoadPlayableMission(string scene)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
            yield return null;
            yield return new WaitForSecondsRealtime(2f);
            for (var waited = 0f; Time.timeScale == 0f && waited < 10f; waited += 0.25f)
                yield return new WaitForSecondsRealtime(0.25f);
        }

        [UnityTest(Description = "D-038-AC-02: FireAt aims the turret and fires every weapon type (Cannon, ArcShot, TripleShot, Seeker), and fires a paired second round when Overdrive is active")]
        public IEnumerator FireAtWorksForEveryWeaponAndOverdrive()
        {
            var progress = TreadShredProgress.Ensure();
            var savedProgression = JsonUtility.ToJson(progress.Progression.state);
            try
            {
                // Start without Overdrive supply on Lv2 (outside FirstMinute on Lv1) so single-round firing is measured first.
                progress.Progression.Replace(new ProgressionState { warChestChecked = true });
                yield return LoadPlayableMission("Lv2");
                var player = Object.FindFirstObjectByType<PlayerMoverment>();
                Assert.IsNotNull(player);
                var turret = player.transform.GetChild(0);
                var target = player.transform.position + new Vector3(12f, 0f, 6f);

                // Cannon (banthang)
                player.typeplayer = PlayerMoverment.PlayerType.banthang;
                var bulletsBefore = Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None).Length;
                player.FireAt(target);
                var newBullets = Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None);
                Assert.AreEqual(bulletsBefore + 1, newBullets.Length, "Cannon spawns one Bullet without Overdrive");
                var aimFlat = new Vector3(target.x - turret.position.x, 0f, target.z - turret.position.z).normalized;
                var turretFlat = new Vector3(turret.forward.x, 0f, turret.forward.z).normalized;
                Assert.Greater(Vector3.Dot(aimFlat, turretFlat), 0.98f, "turret aims at target");

                // TripleShot (bandan3)
                player.typeplayer = PlayerMoverment.PlayerType.bandan3;
                var tripleBefore = Object.FindObjectsByType<Bullet3>(FindObjectsSortMode.None).Length;
                player.FireAt(target);
                Assert.Greater(Object.FindObjectsByType<Bullet3>(FindObjectsSortMode.None).Length, tripleBefore, "TripleShot spawns Bullet3 shells");

                // Seeker (bandanduoi)
                player.typeplayer = PlayerMoverment.PlayerType.bandanduoi;
                var seekerBefore = Object.FindObjectsByType<BulletFind>(FindObjectsSortMode.None).Length;
                player.FireAt(target);
                Assert.Greater(Object.FindObjectsByType<BulletFind>(FindObjectsSortMode.None).Length, seekerBefore, "Seeker spawns a BulletFind shell");

                // ArcShot (banvong)
                player.typeplayer = PlayerMoverment.PlayerType.banvong;
                var arcBefore = Object.FindObjectsByType<BulletVong>(FindObjectsSortMode.None).Length;
                player.FireAt(target);
                Assert.Greater(Object.FindObjectsByType<BulletVong>(FindObjectsSortMode.None).Length, arcBefore, "ArcShot spawns a BulletVong shell");

                // Overdrive active: Cannon fires 2 rounds per tap.
                progress.Progression.AddSupply(SupplyTrack.Overdrive);
                yield return LoadPlayableMission("Lv2");
                player = Object.FindFirstObjectByType<PlayerMoverment>();
                player.typeplayer = PlayerMoverment.PlayerType.banthang;
                var beforeOverdrive = Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None).Length;
                player.FireAt(player.transform.position + new Vector3(10f, 0f, 0f));
                Assert.AreEqual(beforeOverdrive + 2, Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None).Length,
                    "Overdrive fires two Cannon rounds per tap");
            }
            finally
            {
                Time.timeScale = 1f;
                progress.Progression.Replace(JsonUtility.FromJson<ProgressionState>(savedProgression));
            }
        }

        [UnityTest(Description = "D-032-AC-01: player shells damage enemies and count each target kill once in CurDieEmnemy and CountKill, and enemy shells take one armor hit from the player")]
        public IEnumerator ShellsDamageEnemiesCountKillsOnceAndHitPlayerOnce()
        {
            var progress = TreadShredProgress.Ensure();
            var savedProgression = JsonUtility.ToJson(progress.Progression.state);
            var savedTier = progress.SelectedTier;
            var savedKills = PlayerPrefs.GetFloat("CountKill", 0f);
            try
            {
                progress.Progression.Replace(new ProgressionState { warChestChecked = true, highestUnlockedTier = (int)DifficultyTier.Veteran });
                progress.SelectTier(DifficultyTier.Recruit);
                yield return LoadPlayableMission("Lv1");

                var manager = Object.FindFirstObjectByType<ManagerScore>();
                var player = Object.FindFirstObjectByType<PlayerMoverment>();
                Assert.IsNotNull(manager);
                Assert.IsNotNull(player);
                // Keep mission from ending while we exercise individual shell hits.
                manager.CountEmnemy += 20;

                // 1. Player Bullet damages an EmnemyRed.
                var enemy = Object.FindFirstObjectByType<EnemyRed>();
                GameObject syntheticEnemy = null;
                if (enemy == null)
                {
                    syntheticEnemy = new GameObject("TestEnemy") { tag = "emnemyorange" };
                    syntheticEnemy.AddComponent<BoxCollider>();
                    enemy = syntheticEnemy.AddComponent<EnemyRed>();
                    enemy.countdie = 40;
                    enemy.ExTank = player.ExTank;
                }
                var enemyCollider = enemy.GetComponent<Collider>();
                var enemyHpBefore = enemy.countdie;
                var bulletGo = Object.Instantiate(player.Bullet, enemy.transform.position, Quaternion.identity);
                bulletGo.SendMessage("OnTriggerEnter", enemyCollider);
                Assert.Less(enemy.countdie, enemyHpBefore, "player Bullet reduces EnemyRed health");
                if (syntheticEnemy != null)
                    Object.Destroy(syntheticEnemy);

                // 2. Each player shell type kills a Recruit targetMask once (no double count on repeat trigger).
                void TestTargetKill(GameObject shellPrefab, string expectedTag)
                {
                    var targetGo = new GameObject("TestTarget") { tag = "targetMask" };
                    var targetCollider = targetGo.AddComponent<BoxCollider>();
                    var dieBefore = manager.CurDieEmnemy;
                    var countKillBefore = PlayerPrefs.GetFloat("CountKill", 0f);

                    var shellA = Object.Instantiate(shellPrefab, Vector3.zero, Quaternion.identity);
                    if (!string.IsNullOrEmpty(expectedTag))
                        shellA.tag = expectedTag;
                    var shellB = Object.Instantiate(shellPrefab, Vector3.zero, Quaternion.identity);
                    if (!string.IsNullOrEmpty(expectedTag))
                        shellB.tag = expectedTag;

                    shellA.SendMessage("OnTriggerEnter", targetCollider);
                    shellB.SendMessage("OnTriggerEnter", targetCollider);

                    Assert.AreEqual(dieBefore + 1, manager.CurDieEmnemy, shellPrefab.name + " counts target kill exactly once");
                    Assert.AreEqual(countKillBefore + 1f, PlayerPrefs.GetFloat("CountKill", 0f), shellPrefab.name + " increments CountKill once");
                }

                TestTargetKill(player.Bullet, "bulletplayer");
                TestTargetKill(player.Bullet3.GetComponentInChildren<Bullet3>().gameObject, "bullet3");
                TestTargetKill(player.GetComponent<ThrowSimulation>().Bullet, null);
                TestTargetKill(player.BulletFind, "findemnemy");

                // 2b. Veteran targetMask takes 2 cannon hits (D-046-AC-06 fixed in Bullet.cs).
                progress.SelectTier(DifficultyTier.Veteran);
                var vetTarget = new GameObject("VeteranTarget") { tag = "targetMask" };
                var vetCollider = vetTarget.AddComponent<BoxCollider>();
                var vetDieBefore = manager.CurDieEmnemy;
                var hit1 = Object.Instantiate(player.Bullet, Vector3.zero, Quaternion.identity);
                hit1.tag = "bulletplayer";
                hit1.SendMessage("OnTriggerEnter", vetCollider);
                Assert.AreEqual(vetDieBefore, manager.CurDieEmnemy, "Veteran target survives first cannon shell");
                var hit2 = Object.Instantiate(player.Bullet, Vector3.zero, Quaternion.identity);
                hit2.tag = "bulletplayer";
                hit2.SendMessage("OnTriggerEnter", vetCollider);
                Assert.AreEqual(vetDieBefore + 1, manager.CurDieEmnemy, "Veteran target falls on second cannon shell");
                progress.SelectTier(DifficultyTier.Recruit);

                // 3. Enemy shell takes exactly 1 hit from the player.
                player.countdie = 5;
                var playerCollider = player.GetComponent<Collider>();
                var enemyShell = Object.Instantiate(player.Bullet, player.transform.position, Quaternion.identity);
                enemyShell.tag = "bulletemnemy";
                enemyShell.SendMessage("OnTriggerEnter", playerCollider);
                Assert.AreEqual(4, player.countdie, "enemy Bullet takes exactly 1 armor hit");

                var enemyBullet3 = Object.Instantiate(player.Bullet3.GetComponentInChildren<Bullet3>().gameObject, player.transform.position, Quaternion.identity);
                enemyBullet3.tag = "bulletorgane";
                enemyBullet3.SendMessage("OnTriggerEnter", playerCollider);
                Assert.AreEqual(3, player.countdie, "enemy Bullet3 takes exactly 1 armor hit");

                var enemySeeker = Object.Instantiate(player.BulletFind, player.transform.position, Quaternion.identity);
                enemySeeker.tag = "findplayer";
                enemySeeker.SendMessage("OnTriggerEnter", playerCollider);
                Assert.AreEqual(2, player.countdie, "enemy BulletFind takes exactly 1 armor hit");

                yield return null;
            }
            finally
            {
                Time.timeScale = 1f;
                progress.Progression.Replace(JsonUtility.FromJson<ProgressionState>(savedProgression));
                progress.SelectTier(savedTier);
                PlayerPrefs.SetFloat("CountKill", savedKills);
                PlayerPrefs.Save();
            }
        }
    }
}
