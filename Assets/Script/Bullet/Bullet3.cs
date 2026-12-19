using UnityEngine;

public class Bullet3 : MonoBehaviour
{
    Rigidbody rb;

    public GameObject PrefabExplosionBullet;
    public GameObject PrefabExplosionTank;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.linearVelocity = transform.up * 10f;
    }

    void OnCollisionEnter(Collision collision)
    {
        if ((CompareTag("bullet3") || CompareTag("bulletorgane")) && collision.gameObject.CompareTag("thanh"))
            ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
    }

    void OnTriggerEnter(Collider other)
    {
        if (CompareTag("bullet3"))
        {
            if (ProjectileImpact.TryDamageEnemy(gameObject, other, PrefabExplosionBullet))
                return;

            if (!other.CompareTag("targetMask"))
                return;

            // D-046-AC-06: on Veteran and Elite a target takes the tier's health; a hit it survives only bursts the shell.
            // D-032-AC-01: ClaimKill stops a second collider or Overdrive round counting one enemy twice.
            if (TreadShredTargetHealth.Survives(other.gameObject) || !ManagerScore.instance.ClaimKill(other.gameObject))
            {
                ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
                return;
            }

            ManagerScore.instance.CurDieEmnemy += 1;
            TreadShredImpact.Kill(other.transform.position, other.gameObject, PrefabExplosionTank);
            ProjectileImpact.CompleteKill(gameObject, other.gameObject, PrefabExplosionTank, PrefabExplosionBullet);
        }
        else if (CompareTag("bulletorgane") && other.CompareTag("player"))
        {
            PlayerMoverment.instance.DeadPlayer(1);
            ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
        }
    }
}
