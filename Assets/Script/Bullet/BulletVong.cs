using UnityEngine;

public class BulletVong : MonoBehaviour
{
    public GameObject PrefabExplosionBullet;
    public GameObject PrefabExplosionTank;

    void OnTriggerEnter(Collider other)
    {
        if (ProjectileImpact.TryDamageEnemy(gameObject, other, PrefabExplosionBullet, includeRed: false))
            return;

        if (other.CompareTag("emnemyred"))
        {
            if (ManagerScore.instance.ClaimKill(other.gameObject))
            {
                ManagerScore.instance.CurDieEmnemy += 1;
                TreadShredImpact.Kill(other.transform.position, other.gameObject, PrefabExplosionTank);
                ProjectileImpact.CompleteKill(gameObject, other.gameObject, PrefabExplosionTank, PrefabExplosionBullet);
            }
            return;
        }

        if (!other.CompareTag("targetMask"))
            return;

        // D-046-AC-06: on Veteran and Elite a target takes the tier's health; a hit it survives only bursts the shell.
        if (TreadShredTargetHealth.Survives(other.gameObject))
        {
            ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
            return;
        }

        if (ManagerScore.instance.ClaimKill(other.gameObject))
        {
            ManagerScore.instance.CurDieEmnemy += 1;
            TreadShredImpact.Kill(other.transform.position, other.gameObject, PrefabExplosionTank);
            ProjectileImpact.CompleteKill(gameObject, other.gameObject, PrefabExplosionTank, PrefabExplosionBullet);
        }
    }
}
