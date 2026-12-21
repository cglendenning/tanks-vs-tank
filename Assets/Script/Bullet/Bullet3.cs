using UnityEngine;

public class Bullet3 : MonoBehaviour
{
    Rigidbody rb;

    public GameObject PrefabExplosionBullet;
    public GameObject PrefabExplosionTank;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Start()
    {
        Launch();
    }

    internal void Launch()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            if (!rb.isKinematic)
                rb.angularVelocity = Vector3.zero;
            rb.linearVelocity = transform.up * 10f;
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if ((CompareTag("bullet3") || CompareTag("bulletorgane")) && collision.gameObject.CompareTag("thanh"))
            ProjectileImpact.Burst(gameObject);
    }

    void OnTriggerEnter(Collider other)
    {
        if (CompareTag("bullet3"))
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
        else if (CompareTag("bulletorgane") && other.CompareTag("player"))
        {
            PlayerMoverment.instance.DeadPlayer(1);
            ProjectileImpact.Burst(gameObject);
        }
    }
}
