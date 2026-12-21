using UnityEngine;

public class Bullet : MonoBehaviour
{
    Rigidbody rb;
    bool bulletexplosion;

    public GameObject PrefabExplosionTank;
    public GameObject PrefabExplosionBullet;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Start()
    {
        OrientToVelocity();
    }

    internal void ResetForPool()
    {
        bulletexplosion = false;
    }

    internal void OrientToVelocity()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        if (rb != null && rb.linearVelocity.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(rb.linearVelocity);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!collision.gameObject.CompareTag("thanh"))
            return;

        if (bulletexplosion)
        {
            ProjectileImpact.Burst(gameObject);
        }
        else
        {
            bulletexplosion = true;
            OrientToVelocity();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (CompareTag("bulletplayer"))
        {
            if (ProjectileImpact.TryDamageEnemy(gameObject, other))
                return;

            if (!other.CompareTag("targetMask"))
                return;

            if (TreadShredTargetHealth.Survives(other.gameObject) || !ManagerScore.instance.ClaimKill(other.gameObject))
            {
                ProjectileImpact.Burst(gameObject);
                return;
            }

            ManagerScore.instance.CurDieEmnemy += 1;
            TreadShredImpact.Kill(other.transform.position, other.gameObject, PrefabExplosionTank);
            ProjectileImpact.CompleteKill(gameObject, other.gameObject);
        }
        else if (CompareTag("bulletemnemy") && other.CompareTag("player"))
        {
            PlayerMoverment.instance.DeadPlayer(1);
            ProjectileImpact.Burst(gameObject);
        }
    }
}
