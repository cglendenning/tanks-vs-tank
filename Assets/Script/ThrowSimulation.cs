using System.Collections;
using UnityEngine;

public class ThrowSimulation : MonoBehaviour
{
    private static readonly Quaternion ExplosionRotation = Quaternion.Euler(-90f, 0f, 0f);

    public Transform Target;
    public float firingAngle = 45.0f;
    public float gravity = 9.8f;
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
                StartCoroutine(SimulateProjectile2());
            }
        }
    }

    public void CallFromPlayer(Vector3 target)
    {
        Target.position = target;
        StartCoroutine(SimulateProjectile2());
    }

    IEnumerator SimulateProjectile2()
    {
        if (Bullet == null || myTransform == null || Target == null)
            yield break;

        var pooledShell = ProjectileImpact.AcquireShell(Bullet, myTransform.position, Quaternion.identity, out var generation);
        if (pooledShell == null)
            yield break;
        var shell = pooledShell.gameObject;

        var targetDistance = Vector3.Distance(shell.transform.position, Target.position);
        var angleRad = firingAngle * Mathf.Deg2Rad;
        var projectileVelocity = targetDistance / (Mathf.Sin(2f * angleRad) / gravity);
        var speed = Mathf.Sqrt(projectileVelocity);
        var vx = speed * Mathf.Cos(angleRad);
        var vy = speed * Mathf.Sin(angleRad);
        var flightDuration = targetDistance / vx;

        shell.transform.rotation = Quaternion.LookRotation(Target.position - shell.transform.position);
        TreadShredShellVisuals.AlignArcTrail(shell, new Vector3(0f, vy, vx));

        var elapsed = 0f;
        while (elapsed < flightDuration && pooledShell.IsAlive(generation))
        {
            var dt = Time.deltaTime;
            var currentVy = vy - gravity * elapsed;
            shell.transform.Translate(0f, currentVy * dt, vx * dt);
            TreadShredShellVisuals.AlignArcTrail(shell, new Vector3(0f, currentVy, vx));
            elapsed += dt;
            yield return null;
        }

        if (!pooledShell.IsAlive(generation))
            yield break;

        var explosionPosition = shell.transform.position + new Vector3(0f, 2f, 0f);
        pooledShell.Release();
        if (MusicManager.instance != null)
            MusicManager.instance.ExplosionTank();
        if (PrefabExplosionBullet != null)
            ProjectileImpact.SpawnEffect(PrefabExplosionBullet, explosionPosition, ExplosionRotation);
    }
}
