using UnityEngine;
using System.Collections;

public class ThrowSimulation : MonoBehaviour
{
    private static readonly Quaternion ExplosionRotation = Quaternion.Euler(-90f, 0f, 0f);

    public Transform Target;
    public float firingAngle = 45.0f;
    public float gravity = 9.8f;
    public Transform Projectile;
    public Transform myTransform;
    public float timecount;
    public float timedelay;
    public GameObject PrefabExplosionBullet;
    public GameObject Bullet;

    private BoxCollider selfCollider;
    private BoxCollider targetCollider;
    private bool isPlayer;

    void Start()
    {
        isPlayer = CompareTag("player");
        selfCollider = GetComponent<BoxCollider>();
        if (Target != null)
            targetCollider = Target.GetComponent<BoxCollider>();
    }

    void Update()
    {
        if (isPlayer || Target == null)
            return;

        if (selfCollider == null)
            selfCollider = GetComponent<BoxCollider>();
        if (targetCollider == null)
            targetCollider = Target.GetComponent<BoxCollider>();

        if (selfCollider != null && selfCollider.enabled && targetCollider != null && targetCollider.enabled)
        {
            timecount += Time.deltaTime;
            if (timecount > timedelay)
            {
                timecount = 0f;
                StartCoroutine(SimulateProjectile2(pooled: false));
            }
        }
    }

    public void CallFromPlayer(Vector3 target)
    {
        Target.position = target;
        StartCoroutine(SimulateProjectile2(pooled: true));
    }

    IEnumerator SimulateProjectile2(bool pooled)
    {
        GameObject shell;
        ProjectileImpact.PooledArcShell pooledShell = null;
        var generation = 0;
        if (pooled)
        {
            pooledShell = ProjectileImpact.AcquireArcShell(Bullet, myTransform.position, out generation);
            shell = pooledShell.gameObject;
        }
        else
        {
            shell = Instantiate(Bullet, myTransform.position, Quaternion.identity);
            shell.SetActive(true);
        }

        var targetDistance = Vector3.Distance(shell.transform.position, Target.position);
        var angleRad = firingAngle * Mathf.Deg2Rad;
        var projectileVelocity = targetDistance / (Mathf.Sin(2f * angleRad) / gravity);
        var speed = Mathf.Sqrt(projectileVelocity);
        var vx = speed * Mathf.Cos(angleRad);
        var vy = speed * Mathf.Sin(angleRad);
        var flightDuration = targetDistance / vx;

        shell.transform.rotation = Quaternion.LookRotation(Target.position - shell.transform.position);

        var elapsed = 0f;
        while (elapsed < flightDuration && (pooled ? pooledShell != null && pooledShell.IsAlive(generation) : shell != null))
        {
            var dt = Time.deltaTime;
            shell.transform.Translate(0f, (vy - gravity * elapsed) * dt, vx * dt);
            elapsed += dt;
            yield return null;
        }

        if (pooled ? pooledShell == null || !pooledShell.IsAlive(generation) : shell == null)
            yield break;

        var explosionPosition = shell.transform.position + new Vector3(0f, 2f, 0f);
        if (pooled)
            pooledShell.Release();
        else
            Destroy(shell);
        if (MusicManager.instance != null)
            MusicManager.instance.ExplosionTank();
        if (PrefabExplosionBullet != null)
            ProjectileImpact.SpawnEffect(PrefabExplosionBullet, explosionPosition, ExplosionRotation);
    }
}
