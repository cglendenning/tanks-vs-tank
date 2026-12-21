using UnityEngine;

public class BulletVong : MonoBehaviour
{
    public GameObject PrefabExplosionBullet;
    public GameObject PrefabExplosionTank;

    void OnTriggerEnter(Collider other)
    {
        if (ProjectileImpact.TryDamageEnemy(gameObject, other, includeRed: false))
            return;

        if (other.CompareTag("emnemyred"))
        {
            if (ManagerScore.instance.ClaimKill(other.gameObject))
            {
                ManagerScore.instance.CurDieEmnemy += 1;
                TreadShredImpact.Kill(other.transform.position, other.gameObject, PrefabExplosionTank);
                ProjectileImpact.CompleteKill(gameObject, other.gameObject);
            }
            return;
        }

        if (!other.CompareTag("targetMask"))
            return;

        if (TreadShredTargetHealth.Survives(other.gameObject))
        {
            ProjectileImpact.Burst(gameObject);
            return;
        }

        if (ManagerScore.instance.ClaimKill(other.gameObject))
        {
            ManagerScore.instance.CurDieEmnemy += 1;
            TreadShredImpact.Kill(other.transform.position, other.gameObject, PrefabExplosionTank);
            ProjectileImpact.CompleteKill(gameObject, other.gameObject);
        }
    }
}
