using UnityEngine;

public class Bullet : MonoBehaviour
{
    Rigidbody rb;
    bool bulletexplosion;

    public GameObject PrefabExplosionTank;
    public GameObject PrefabExplosionBullet;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (rb != null && rb.linearVelocity.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(rb.linearVelocity);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!collision.gameObject.CompareTag("thanh"))
            return;

        if (bulletexplosion)
            ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
        else
            bulletexplosion = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (CompareTag("bulletplayer"))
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
        else if (CompareTag("bulletemnemy") && other.CompareTag("player"))
        {
            PlayerMoverment.instance.DeadPlayer(1);
            ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
        }
    }
}
